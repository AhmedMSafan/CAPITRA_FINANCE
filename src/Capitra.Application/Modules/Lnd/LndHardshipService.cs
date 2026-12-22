using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using P = Capitra.Application.Modules.Lnd.LndParameterCatalog.Codes;

namespace Capitra.Application.Modules.Lnd;

/// <summary>A hardship case as the finance's page shows it.</summary>
public sealed record LndHardshipCaseDto(long CaseId, string StatusCode, string ReasonCode, DateOnly FromDate, DateOnly ToDate, string? Notes, long? DocumentId,
    bool IsLateFeeStopped, string RequestedBy, DateTime RequestedAt, string? DecidedBy, DateTime? DecidedAt, string? RejectReason, DateOnly? EndedDate,
    string? EndedBy, string? EndReason, string? ChangeCode, string? ChangeReason, string? ChangeRequestedBy, string? Waiting);

/// <summary>A finance's hardship: the case waiting or open, the ones before it, and whether a case can be asked for.</summary>
public sealed record LndHardshipDto(LndHardshipCaseDto? Current, IReadOnlyList<LndHardshipCaseDto> Past, bool CanOpen, string? CannotOpenReason,
    bool DefaultStopLateFees, int MaxDays, DateOnly Today);

/// <summary>Ask for a hardship case.</summary>
public sealed record LndHardshipOpenDto(string? ReasonCode, DateOnly? FromDate, DateOnly? ToDate, string? Notes, long? DocumentId, bool StopLateFees,
    string? PickedApprover = null);

/// <summary>Ask for a change of the open case: STOP_ON, STOP_OFF or END, with its reason.</summary>
public sealed record LndHardshipChangeDto(string? ChangeCode, string? Reason, string? PickedApprover = null);

/// <summary>
/// Hardship cases (Ahmed, 22 Dec 2026). Asked for on an active finance's page and opened once approved in the Inbox (LND_HARDSHIP_OPEN); a change
/// of the open case (Stop late fees on or off, or ending it early) is approved too (LND_HARDSHIP_CHANGE). Each approval has its switch in Consumer
/// finance settings › Approvals. While a case is open, its Stop late fees switch keeps End of Day from charging new late fees up to and including
/// its end date, and (CF parameter LND.HARDSHIP_STOP_COLLECTION) Collections sends no reminders and starts no new legal step. End of Day ends a
/// case after its end date; nothing is charged back for the days it stopped. Every step is written to the finance's status history.
/// </summary>
public sealed class LndHardshipService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, ILndParameters parameters, IServiceProvider services)
{
    public const string OpenApproval = "LND_HARDSHIP_OPEN";
    public const string ChangeApproval = "LND_HARDSHIP_CHANGE";
    public const string Pending = "PENDING";
    public const string Open = "OPEN";
    public const string Ended = "ENDED";
    public const string Rejected = "REJECTED";
    public const string StopOn = "STOP_ON";
    public const string StopOff = "STOP_OFF";
    public const string End = "END";

    public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["JOB_LOSS"] = "Job loss", ["ILLNESS"] = "Illness", ["DEATH_IN_FAMILY"] = "Death in the family", ["DISASTER"] = "Disaster", ["OTHER"] = "Other",
    };

    private static readonly IReadOnlyDictionary<string, string> Changes = new Dictionary<string, string>
    {
        [StopOn] = "Stop late fees: on", [StopOff] = "Stop late fees: off", [End] = "End the case early",
    };

    private const string Cf = LndParameterCatalog.ConsumerFinance;

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private DateOnly Today => LndLoanService.CairoToday(clock);

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    private static string D(DateOnly d) => d.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    private async Task<bool> OnAsync(string code, CancellationToken ct) => await parameters.ValueAsync(code, Cf, Today, ct) == "true";

    private async Task<int> MaxDaysAsync(CancellationToken ct) => (int)(await parameters.NumberAsync(P.HardshipMaxDays, Cf, Today, ct) ?? 90);

    // ================================================================ reading

    public async Task<LndHardshipDto> GetAsync(long loanId, CancellationToken ct)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var cases = await db.Set<LndHardshipCase>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.HardshipCaseId).ToListAsync(ct);
        var currentId = cases.FirstOrDefault(x => x.StatusCode is Pending or Open)?.HardshipCaseId;
        var list = new List<LndHardshipCaseDto>();
        foreach (var c in cases) list.Add(await ToDtoAsync(c, ct));
        var blocked = currentId is not null ? null : await BlockedAsync(loan, ct);
        return new(list.FirstOrDefault(x => x.CaseId == currentId), [.. list.Where(x => x.CaseId != currentId)],
            currentId is null && blocked is null, blocked, await OnAsync(P.HardshipStopLateFees, ct), await MaxDaysAsync(ct), Today);
    }

    private async Task<LndHardshipCaseDto> ToDtoAsync(LndHardshipCase c, CancellationToken ct)
    {
        string? waiting = null;
        if (c.StatusCode == Pending || c.ChangeCode is not null)
        {
            var open = await Approvals.OpenOfAsync(c.StatusCode == Pending ? OpenApproval : ChangeApproval, c.HardshipCaseId, ct);
            waiting = open is { } o ? $"In the Inbox · with {o.With}" : "Waiting for approval";
        }
        return new(c.HardshipCaseId, c.StatusCode, c.ReasonCode, c.FromDate, c.ToDate, c.Notes, c.DocumentId, c.IsLateFeeStopped, c.CreatedBy, c.CreatedAt,
            c.DecidedBy, c.DecidedAt, c.RejectReason, c.EndedDate, c.EndedBy, c.EndReason, c.ChangeCode, c.ChangeReason, c.ChangeRequestedBy, waiting);
    }

    /// <summary>Why a case cannot be asked for now, or null.</summary>
    private async Task<string?> BlockedAsync(LndLoan loan, CancellationToken ct)
    {
        if (!await OnAsync(P.HardshipAllowed, ct)) return "Hardship cases are switched off (Consumer Finance Parameters › Hardship).";
        if (loan.StatusCode != LndLoanService.Statuses.Active) return "A hardship case is opened only on an active finance.";
        if (await db.Set<ColRepossession>().AsNoTracking().AnyAsync(r => r.LoanId == loan.LoanId && (r.StatusCode == "APPROVED" || r.StatusCode == "TAKEN"), ct))
            return "The goods of this finance are being repossessed.";
        return null;
    }

    // ================================================================ opening

    public async Task<LndHardshipDto> OpenAsync(long loanId, LndHardshipOpenDto dto, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        if (await BlockedAsync(loan, ct) is { } blocked) throw new BusinessRuleException(blocked);
        if (await db.Set<LndHardshipCase>().AnyAsync(x => x.LoanId == loanId && (x.StatusCode == Pending || x.StatusCode == Open), ct))
            throw new BusinessRuleException("This finance already has a hardship case.");
        var reason = (dto.ReasonCode ?? "").Trim().ToUpperInvariant();
        if (!Reasons.TryGetValue(reason, out var reasonName)) throw BusinessValidationException.For("reasonCode", "Choose the reason.");
        if (dto.FromDate is not { } from) throw BusinessValidationException.For("fromDate", "Enter the start date.");
        if (dto.ToDate is not { } to) throw BusinessValidationException.For("toDate", "Enter the end date.");
        if (from < Today) throw BusinessValidationException.For("fromDate", "The start date cannot be before today.");
        if (to < from) throw BusinessValidationException.For("toDate", "The end date cannot be before the start date.");
        var max = await MaxDaysAsync(ct);
        if (to.DayNumber - from.DayNumber + 1 > max) throw BusinessValidationException.For("toDate", $"A hardship case is at most {max} days.");
        var notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : Cut(dto.Notes.Trim(), 1000);
        if (reason == "OTHER" && notes is null) throw BusinessValidationException.For("notes", "Write the reason.");
        if (dto.DocumentId is { } doc && !await db.Set<LndLoanDocument>().AnyAsync(x => x.DocumentId == doc && x.LoanId == loanId && x.IsActive, ct))
            throw BusinessValidationException.For("documentId", "The document was not found on this finance.");

        var c = new LndHardshipCase
        {
            LoanId = loanId, ReasonCode = reason, FromDate = from, ToDate = to, Notes = notes, DocumentId = dto.DocumentId,
            IsLateFeeStopped = dto.StopLateFees, StatusCode = Pending,
        };
        db.Add(c);
        History(loan, $"Hardship asked for by {User}: {reasonName}, {D(from)} to {D(to)}, late fees {(c.IsLateFeeStopped ? "stopped" : "not stopped")}"
            + (notes is null ? "." : $". {notes}"));
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(OpenApproval, ct))
        {
            var client = await ClientAsync(loan, ct);
            await Approvals.RequestAsync(new(OpenApproval, c.HardshipCaseId, loan.LoanNumber, $"Hardship of {loan.LoanNumber}, {D(from)} to {D(to)}", null, client,
                dto.PickedApprover), ct);
        }
        else await ApproveOpenAsync(c.HardshipCaseId, null, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(loanId, ct);
    }

    /// <summary>The approver opens the case (the Inbox), or it opens at once with no approval asked for.</summary>
    internal async Task ApproveOpenAsync(long caseId, string? comment, CancellationToken ct)
    {
        var c = await db.Set<LndHardshipCase>().FirstAsync(x => x.HardshipCaseId == caseId, ct);
        if (c.StatusCode != Pending) throw new BusinessRuleException("No hardship case of this finance waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == c.LoanId, ct);
        // checked again: something may have changed while it waited
        if (await BlockedAsync(loan, ct) is { } blocked) throw new BusinessRuleException(blocked);
        if (c.ToDate < Today) throw new BusinessRuleException($"The case's end date {D(c.ToDate)} has passed; reject it and ask again.");
        c.StatusCode = Open;
        c.DecidedBy = User;
        c.DecidedAt = clock.UtcNow;
        History(loan, $"Hardship opened, approved by {User}: {D(c.FromDate)} to {D(c.ToDate)}, late fees {(c.IsLateFeeStopped ? "stopped" : "not stopped")}"
            + (string.IsNullOrWhiteSpace(comment) ? "." : $". {comment.Trim()}"));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The approver rejects the case (the Inbox): the reason is kept.</summary>
    internal async Task RejectOpenAsync(long caseId, string? reason, CancellationToken ct)
    {
        var c = await db.Set<LndHardshipCase>().FirstAsync(x => x.HardshipCaseId == caseId, ct);
        if (c.StatusCode != Pending) throw new BusinessRuleException("No hardship case of this finance waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == c.LoanId, ct);
        c.StatusCode = Rejected;
        c.DecidedBy = User;
        c.DecidedAt = clock.UtcNow;
        c.RejectReason = Cut(string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim(), 500);
        History(loan, $"Hardship rejected by {User}: {c.RejectReason}");
        await db.SaveChangesAsync(ct);
    }

    // ================================================================ changing the open case

    public async Task<LndHardshipDto> ChangeAsync(long loanId, LndHardshipChangeDto dto, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var loan = await db.Set<LndLoan>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct) ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var c = await db.Set<LndHardshipCase>().FirstOrDefaultAsync(x => x.LoanId == loanId && x.StatusCode == Open, ct)
            ?? throw new BusinessRuleException("This finance has no open hardship case.");
        if (c.ChangeCode is not null) throw new BusinessRuleException("A change of this case already waits for approval.");
        var code = (dto.ChangeCode ?? "").Trim().ToUpperInvariant();
        if (!Changes.TryGetValue(code, out var changeName)) throw BusinessValidationException.For("changeCode", "Choose the change.");
        if (code == StopOn && c.IsLateFeeStopped) throw new BusinessRuleException("Late fees are already stopped.");
        if (code == StopOff && !c.IsLateFeeStopped) throw new BusinessRuleException("Late fees are not stopped.");
        var reason = (dto.Reason ?? "").Trim();
        if (reason.Length == 0) throw BusinessValidationException.For("reason", "Write why.");
        c.ChangeCode = code;
        c.ChangeReason = Cut(reason, 500);
        c.ChangeRequestedBy = User;
        c.ChangeRequestedAt = clock.UtcNow;
        History(loan, $"Hardship change asked for by {User}: {changeName}. {c.ChangeReason}");
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(ChangeApproval, ct))
        {
            var client = await ClientAsync(loan, ct);
            await Approvals.RequestAsync(new(ChangeApproval, c.HardshipCaseId, loan.LoanNumber, $"Hardship of {loan.LoanNumber}: {changeName}", null, client,
                dto.PickedApprover), ct);
        }
        else await ApproveChangeAsync(c.HardshipCaseId, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return await GetAsync(loanId, ct);
    }

    /// <summary>The approver approves the change (the Inbox), or it is done at once with no approval asked for.</summary>
    internal async Task ApproveChangeAsync(long caseId, CancellationToken ct)
    {
        var c = await db.Set<LndHardshipCase>().FirstAsync(x => x.HardshipCaseId == caseId, ct);
        if (c.StatusCode != Open || c.ChangeCode is null) throw new BusinessRuleException("No change of this hardship case waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == c.LoanId, ct);
        var code = c.ChangeCode;
        if (code == StopOn) c.IsLateFeeStopped = true;
        else if (code == StopOff) c.IsLateFeeStopped = false;
        else
        {
            c.StatusCode = Ended;
            c.EndedDate = Today;
            c.EndedBy = c.ChangeRequestedBy;
            c.EndReason = c.ChangeReason;
        }
        History(loan, code == End ? $"Hardship ended early, approved by {User}: late fees and collections resume from {D(Today)}. {c.ChangeReason}"
            : code == StopOn ? $"Hardship: late fees stopped from {D(Today)}, approved by {User}. {c.ChangeReason}"
            : $"Hardship: late fees resume from {D(Today)}, approved by {User}. {c.ChangeReason}");
        ClearChange(c);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The approver rejects the change (the Inbox): the case stays as it is.</summary>
    internal async Task RejectChangeAsync(long caseId, string? reason, CancellationToken ct)
    {
        var c = await db.Set<LndHardshipCase>().FirstAsync(x => x.HardshipCaseId == caseId, ct);
        if (c.ChangeCode is null) throw new BusinessRuleException("No change of this hardship case waits for approval.");
        var loan = await db.Set<LndLoan>().FirstAsync(x => x.LoanId == c.LoanId, ct);
        History(loan, $"Hardship change rejected by {User} ({Changes[c.ChangeCode]}): {(string.IsNullOrWhiteSpace(reason) ? "Rejected." : reason.Trim())}");
        ClearChange(c);
        await db.SaveChangesAsync(ct);
    }

    private static void ClearChange(LndHardshipCase c)
    {
        c.ChangeCode = null; c.ChangeReason = null; c.ChangeRequestedBy = null; c.ChangeRequestedAt = null;
    }

    // ================================================================ End of Day and Collections

    /// <summary>End of Day, before the day's late fees: the open cases whose end date is before the day end. Returns how many.</summary>
    public async Task<int> EndExpiredAsync(DateOnly day, CancellationToken ct)
    {
        var cases = await db.Set<LndHardshipCase>().Where(x => x.StatusCode == Open && x.ToDate < day).ToListAsync(ct);
        if (cases.Count == 0) return 0;
        var ids = cases.Select(x => x.LoanId).ToList();
        var loans = await db.Set<LndLoan>().Where(x => ids.Contains(x.LoanId)).ToDictionaryAsync(x => x.LoanId, ct);
        foreach (var c in cases)
        {
            c.StatusCode = Ended;
            c.EndedDate = day;
            c.EndedBy = "SYSTEM";
            c.EndReason = "Its end date passed.";
            ClearChange(c);
            if (loans.TryGetValue(c.LoanId, out var loan))
                db.Set<LndLoanStatusHist>().Add(new LndLoanStatusHist
                {
                    LoanId = loan.LoanId, FromStatusCode = loan.StatusCode, ToStatusCode = loan.StatusCode,
                    Reason = $"Hardship ended on its end date {D(c.ToDate)}: late fees and collections resume from {D(day)}.",
                });
        }
        await db.SaveChangesAsync(ct);
        return cases.Count;
    }

    /// <summary>The finances whose open case stops late fees on the day.</summary>
    public async Task<HashSet<long>> LateFeesStoppedAsync(DateOnly day, CancellationToken ct) =>
        (await db.Set<LndHardshipCase>().AsNoTracking()
            .Where(x => x.StatusCode == Open && x.IsLateFeeStopped && x.FromDate <= day && x.ToDate >= day).Select(x => x.LoanId).ToListAsync(ct)).ToHashSet();

    /// <summary>The finances whose open case pauses Collections today (reminders, legal steps), when LND.HARDSHIP_STOP_COLLECTION is on.</summary>
    public async Task<HashSet<long>> CollectionPausedAsync(IReadOnlyCollection<long> loanIds, DateOnly day, CancellationToken ct)
    {
        if (loanIds.Count == 0 || !await OnAsync(P.HardshipStopCollection, ct)) return [];
        return (await db.Set<LndHardshipCase>().AsNoTracking()
            .Where(x => loanIds.Contains(x.LoanId) && x.StatusCode == Open && x.FromDate <= day && x.ToDate >= day).Select(x => x.LoanId).ToListAsync(ct)).ToHashSet();
    }

    /// <summary>Stops a new legal step, legal fee or repossession while the finance's case pauses Collections.</summary>
    public async Task CheckCollectionAsync(long loanId, CancellationToken ct)
    {
        if (!await OnAsync(P.HardshipStopCollection, ct)) return;
        var day = Today;
        var c = await db.Set<LndHardshipCase>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.LoanId == loanId && x.StatusCode == Open && x.FromDate <= day && x.ToDate >= day, ct);
        if (c is not null)
            throw new BusinessRuleException($"The customer is in hardship until {D(c.ToDate)}: legal steps, legal fees and repossession wait until the case ends.");
    }

    // ================================================================ the approval screen

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long caseId, CancellationToken ct)
    {
        var c = await db.Set<LndHardshipCase>().AsNoTracking().FirstAsync(x => x.HardshipCaseId == caseId, ct);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstAsync(x => x.LoanId == c.LoanId, ct);
        var client = await ClientAsync(loan, ct);
        var lateFees = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loan.LoanId && x.StatusCode != LndEod.Rescheduled)
            .SumAsync(x => x.LateFeeDueAmount - x.LateFeePaidAmount, ct);
        var rows = new List<WfeApprovalFactDto>
        {
            new("Finance", loan.LoanNumber), new("Customer", client ?? "—"), new("Days late", loan.DaysLate.ToString(CultureInfo.InvariantCulture)),
            new("Late fees due", lateFees.ToString("#,0.00", CultureInfo.InvariantCulture)),
            new("Reason", Reasons.GetValueOrDefault(c.ReasonCode, c.ReasonCode)), new("From", D(c.FromDate)), new("To", D(c.ToDate)),
            new("Stop late fees", c.IsLateFeeStopped ? "Yes" : "No"), new("Notes", c.Notes ?? "—"),
            new("Document", c.DocumentId is null ? "None" : "On the finance's documents"),
        };
        string note;
        if (typeCode == ChangeApproval && c.ChangeCode is { } code)
        {
            rows.Add(new("Change", Changes[code]));
            rows.Add(new("Why", c.ChangeReason ?? "—"));
            rows.Add(new("Asked by", c.ChangeRequestedBy ?? "—"));
            note = code == End ? "On approval, the case ends today: late fees and collections resume from today; nothing is charged back."
                : code == StopOn ? "On approval, End of Day charges no new late fees on this finance while the case is open."
                : "On approval, late fees are charged again from today; nothing is charged back for the days they were stopped.";
        }
        else
        {
            rows.Add(new("Asked by", c.CreatedBy));
            note = "On approval, the case opens: with Stop late fees on, End of Day charges no new late fees until the end date, and Collections pauses "
                + "the reminders and the next legal steps. Late fees already charged are not waived here (Pay Customer Dues › Waive late fees).";
        }
        return new(rows, [note], "Open the finance", "lnd-loan", new Dictionary<string, string> { ["loanId"] = loan.LoanId.ToString(CultureInfo.InvariantCulture) });
    }

    private async Task<string?> ClientAsync(LndLoan loan, CancellationToken ct) =>
        await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);

    private void History(LndLoan loan, string reason) =>
        db.Set<LndLoanStatusHist>().Add(new LndLoanStatusHist
        {
            LoanId = loan.LoanId, FromStatusCode = loan.StatusCode, ToStatusCode = loan.StatusCode, Reason = Cut(reason, 1000),
        });
}
