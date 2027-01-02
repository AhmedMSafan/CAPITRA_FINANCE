using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

public sealed record LndWriteOffFiguresDto(
    int DaysLate, decimal PrincipalAmount, decimal InterestAmount, decimal InterestSuspenseAmount, decimal LateFeeAmount,
    decimal LateFeeSuspenseAmount, decimal ChargesAmount, decimal InsuranceAmount, decimal TotalAmount);

public sealed record LndWriteOffDto(
    long WriteOffId, string StatusCode, string Reason, LndWriteOffFiguresDto Figures, string RequestedBy, DateTime RequestedAt,
    string? DecidedBy, DateTime? DecidedAt, string? DecisionNotes, DateOnly? WriteOffDate, string? GlTranSetId,
    bool CanApprove, string? ApproveBlockedReason, bool CanWithdraw, string? BoardResolutionNo = null, DateOnly? BoardResolutionDate = null,
    long? BoardDocumentId = null, string? CreditMemo = null, decimal ProvisionAmount = 0);

public sealed record LndWriteOffsPageDto(
    long LoanId, string LoanStatusCode, bool IsWriteOffProposed, bool IsNonAccrual, DateOnly? LastEodDate, DateOnly Today,
    LndWriteOffFiguresDto Figures, bool CanRequest, string? RequestBlockedReason, IReadOnlyList<LndWriteOffDto> Requests,
    LndWriteOffConditionsDto? Conditions = null);

/// <summary>
/// What a write-off needs (FRA Decree 137/2025; Ahmed, 22 Dec 2026), each a CF parameter switch: a board resolution, the credit department's
/// memo (a draft is written from the finance) and a full provision (booked against needed).
/// </summary>
public sealed record LndWriteOffConditionsDto(bool BoardRequired, bool MemoRequired, bool FullProvisionRequired, decimal ProvisionBooked,
    decimal ProvisionNeeded, string MemoDraft);

public sealed record LndWriteOffRequestDto(string? Reason, string? PickedApprover = null, string? BoardResolutionNo = null, DateOnly? BoardResolutionDate = null,
    long? BoardDocumentId = null, string? CreditMemo = null);

public sealed record LndWriteOffDecisionDto(string? Notes);

/// <summary>
/// Writing off a retail loan (design deck: write-off after Y days late; Ahmed, 11 Nov 2026: in this phase). End of day proposes loans
/// at LND.WRITE_OFF_DAYS; a user asks for the write-off with a reason, and another user approves or rejects it (four eyes). On approval,
/// in one transaction: the amounts are worked out again for the day, GL posts the product's rule LND_WRITE_OFF, the unpaid instalments
/// and the loan become WRITTEN_OFF, and the suspense is cleared. Interest not accrued yet (future periods) is never on the books, so it
/// is not written off.
/// </summary>
public sealed class LndWriteOffService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, AdmProductEventRuleService rules,
    ProductActionPosting posting, LndLoanService loans, Capitra.Application.Modules.Adm.Calendar.BusinessDay businessDay, IServiceProvider services,
    ILndParameters parameters)
{
    public const string RuleCode = "LND_WRITE_OFF";

    /// <summary>A write-off is approved in the Inbox (Ahmed, 22 Dec 2026): Consumer finance settings › Approvals, default Yes.</summary>
    public const string WriteOffApproval = "LND_WRITE_OFF";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public static readonly IReadOnlyList<string> AmountCodes =
    [
        "PRINCIPAL_WRITTEN_OFF", "INTEREST_WRITTEN_OFF", "INTEREST_SUSPENSE_WRITTEN_OFF", "LATE_FEE_WRITTEN_OFF",
        "LATE_FEE_SUSPENSE_WRITTEN_OFF", "CHARGES_WRITTEN_OFF", "INSURANCE_WRITTEN_OFF",
    ];

    public static class Statuses
    {
        public const string Pending = "PENDING";
        public const string Approved = "APPROVED";
        public const string Rejected = "REJECTED";
        public const string Withdrawn = "WITHDRAWN";
    }

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private bool SameUser(string? by) => by is not null && string.Equals(by, User, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What a write-off on the day takes off the books: all principal still owed; the interest and late fees accrued and not paid, split
    /// between what is in suspense and what was taken to income; and the charges and insurance of instalments due by the day.
    /// </summary>
    public static LndWriteOffFiguresDto Figures(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day)
    {
        var principal = schedule.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount);
        var interest = LndEod.UnpaidAccrued(schedule);
        var interestSusp = Math.Min(loan.InterestSuspenseAmount, interest);
        var fee = LndEod.UnpaidLateFee(schedule);
        var feeSusp = Math.Min(loan.LateFeeSuspenseAmount, fee);
        var due = schedule.Where(i => i.DueDate <= day).ToList();
        var charges = due.Sum(i => i.ChargesDueAmount - i.ChargesPaidAmount);
        var insurance = due.Sum(i => i.InsuranceDueAmount - i.InsurancePaidAmount);
        return new LndWriteOffFiguresDto(LndEod.DaysLate(schedule, day), principal, interest - interestSusp, interestSusp, fee - feeSusp, feeSusp,
            charges, insurance, principal + interest + fee + charges + insurance);
    }

    public static IReadOnlyDictionary<string, decimal> Amounts(LndWriteOffFiguresDto f) => new Dictionary<string, decimal>
    {
        ["PRINCIPAL_WRITTEN_OFF"] = f.PrincipalAmount, ["INTEREST_WRITTEN_OFF"] = f.InterestAmount,
        ["INTEREST_SUSPENSE_WRITTEN_OFF"] = f.InterestSuspenseAmount, ["LATE_FEE_WRITTEN_OFF"] = f.LateFeeAmount,
        ["LATE_FEE_SUSPENSE_WRITTEN_OFF"] = f.LateFeeSuspenseAmount, ["CHARGES_WRITTEN_OFF"] = f.ChargesAmount,
        ["INSURANCE_WRITTEN_OFF"] = f.InsuranceAmount,
    };

    public async Task<LndWriteOffsPageDto> GetAsync(long loanId, bool canRequest, bool canApprove, CancellationToken cancellationToken)
    {
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, cancellationToken)
            ?? throw new NotFoundException($"Loan {loanId} was not found.");
        var today = await businessDay.TodayAsync(cancellationToken);
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(cancellationToken);
        var requests = await db.Set<LndWriteOff>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.WriteOffId).ToListAsync(cancellationToken);
        var pending = requests.Any(x => x.StatusCode == Statuses.Pending);
        // approved or rejected in the Inbox (22 Dec 2026): who has it
        var inbox = await Approvals.OpenOfTypeAsync(WriteOffApproval, cancellationToken);
        var blocked = loan.StatusCode != St.Active ? "Only an active loan can be written off."
            : pending ? "A write-off request is waiting for a decision." : null;
        var conditions = loan.StatusCode == St.Active ? await ConditionsAsync(loan, schedule, today, cancellationToken) : null;
        return new LndWriteOffsPageDto(loanId, loan.StatusCode, loan.IsWriteOffProposed, loan.IsNonAccrual, loan.LastEodDate, today,
            Figures(loan, schedule, today), canRequest && blocked is null, blocked,
            [.. requests.Select(r =>
            {
                var waiting = r.StatusCode != Statuses.Pending ? null
                    : inbox.TryGetValue(r.WriteOffId, out var with) ? $"In the Inbox · with {with}" : "Waiting for approval";
                return new LndWriteOffDto(r.WriteOffId, r.StatusCode, r.Reason, ToFigures(r), r.RequestedBy, r.RequestedAt, r.DecidedBy, r.DecidedAt,
                    r.DecisionNotes, r.WriteOffDate, r.GlTranSetId, false, waiting, false, r.BoardResolutionNo, r.BoardResolutionDate, r.BoardDocumentId,
                    r.CreditMemo, r.ProvisionAmount);
            })], conditions);
    }

    public async Task<long> RequestAsync(long loanId, LndWriteOffRequestDto dto, CancellationToken cancellationToken)
    {
        var reason = Blank(dto.Reason) ?? throw BusinessValidationException.For("reason", "Give the reason for the write-off.");
        if (reason.Length > 1000) throw BusinessValidationException.For("reason", "The reason is longer than 1,000 characters.");
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleOrDefaultAsync(x => x.LoanId == loanId, cancellationToken)
            ?? throw new NotFoundException($"Loan {loanId} was not found.");
        if (loan.StatusCode != St.Active) throw new BusinessRuleException("Only an active loan can be written off.");
        if (await db.Set<LndWriteOff>().AnyAsync(x => x.LoanId == loanId && x.StatusCode == Statuses.Pending, cancellationToken))
            throw new BusinessRuleException("A write-off request for this loan is already waiting for a decision.");
        var schedule = await db.Set<LndInstallment>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(cancellationToken);
        // the conditions of FRA Decree 137/2025 (22 Dec 2026), each with its switch
        var c = await ConditionsAsync(loan, schedule, GlTime.Today(clock), cancellationToken);
        var resolution = Blank(dto.BoardResolutionNo);
        var memo = Blank(dto.CreditMemo);
        if (resolution is { Length: > 100 }) throw BusinessValidationException.For("boardResolutionNo", "The resolution number is longer than 100 characters.");
        if (memo is { Length: > 4000 }) throw BusinessValidationException.For("creditMemo", "The memo is longer than 4,000 characters.");
        if (dto.BoardResolutionDate is { } rd && rd > GlTime.Today(clock)) throw BusinessValidationException.For("boardResolutionDate", "The resolution date cannot be after today.");
        if (c.BoardRequired)
        {
            if (resolution is null) throw BusinessValidationException.For("boardResolutionNo", "Enter the board resolution's number.");
            if (dto.BoardResolutionDate is null) throw BusinessValidationException.For("boardResolutionDate", "Enter the board resolution's date.");
            if (dto.BoardDocumentId is null) throw BusinessValidationException.For("boardDocumentId", "Attach the signed board resolution.");
        }
        if (dto.BoardDocumentId is { } doc && !await db.Set<LndLoanDocument>().AnyAsync(x => x.DocumentId == doc && x.LoanId == loanId && x.IsActive, cancellationToken))
            throw BusinessValidationException.For("boardDocumentId", "The document was not found on this finance.");
        if (c.MemoRequired && memo is null) throw BusinessValidationException.For("creditMemo", "Write the credit department's memo.");
        if (ProvisionShort(c) is { } shortOf) throw new BusinessRuleException(shortOf);
        var w = new LndWriteOff
        {
            LoanId = loanId, Reason = reason, RequestedBy = User, RequestedAt = clock.UtcNow, BoardResolutionNo = resolution,
            BoardResolutionDate = dto.BoardResolutionDate, BoardDocumentId = dto.BoardDocumentId, CreditMemo = memo, ProvisionAmount = loan.ProvisionAmount,
        };
        Apply(w, Figures(loan, schedule, GlTime.Today(clock)));
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        db.Set<LndWriteOff>().Add(w);
        await db.SaveChangesAsync(cancellationToken);
        // to the Inbox for approval (22 Dec 2026); with the approval switched off it is written off at once
        if (await Approvals.IsNeededAsync(WriteOffApproval, cancellationToken))
        {
            var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
            await Approvals.RequestAsync(new(WriteOffApproval, w.WriteOffId, loan.LoanNumber, $"Write off {loan.LoanNumber}", w.TotalAmount, client, dto.PickedApprover),
                cancellationToken);
        }
        else await ApproveAsync(w.WriteOffId, null, false, cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
        return w.WriteOffId;
    }

    /// <summary>The approver approves (the Inbox), or the write-off goes through at once when no approval is asked for (checkMaker false).</summary>
    internal async Task ApproveAsync(long writeOffId, string? notes, bool checkMaker, CancellationToken cancellationToken)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(cancellationToken) : null;
        var w = await PendingAsync(writeOffId, cancellationToken);
        var loanId = w.LoanId;
        if (checkMaker && SameUser(w.RequestedBy)) throw new BusinessRuleException("You asked for this write-off. Another user must approve it.");
        var loan = await db.Set<LndLoan>().SingleAsync(x => x.LoanId == loanId, cancellationToken);
        if (loan.StatusCode != St.Active) throw new BusinessRuleException("The loan is no longer active. Reject the request.");
        var product = await db.Set<AdmProduct>().AsNoTracking().SingleAsync(x => x.ProductId == loan.ProductId, cancellationToken);
        var schedule = await db.Set<LndInstallment>().Where(x => x.LoanId == loanId).OrderBy(x => x.InstallmentNo).ToListAsync(cancellationToken);
        var today = await businessDay.PostingDateAsync(cancellationToken);
        var figures = Figures(loan, schedule, today);
        // checked again: the provision may have changed while it waited
        if (ProvisionShort(await ConditionsAsync(loan, schedule, today, cancellationToken)) is { } shortOf) throw new BusinessRuleException(shortOf);

        // the provision is first set to exactly what it covers in the write-off, so the write-off uses all of it (23 Dec 2026)
        var covered = figures.PrincipalAmount + figures.InterestAmount + figures.LateFeeAmount;
        var (provisionChange, provisionGl) = await services.GetRequiredService<LndProvisionService>()
            .TrueUpAsync(loan, product, covered, today, $"PRV-WO-{loan.LoanNumber}", cancellationToken);

        string? glId = null;
        if (figures.TotalAmount > 0)
        {
            var plan = await rules.PlanByCodeAsync(product.ProductCode, RuleCode, today, cancellationToken)
                ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {RuleCode}. Add it in Admin > Business Lines > Consumer Finance > the product's Accounting rules "
                    + "(see setup-lending-gl.sql).");
            var lines = LndGl.Lines(plan, Amounts(figures), AmountCodes, "a write-off");
            var doc = new ProductActionDocument("LND_WRITE_OFF", w.WriteOffId.ToString(CultureInfo.InvariantCulture), $"WO-{loan.LoanNumber}", today,
                loan.CurrencyCode, $"Write-off of loan {loan.LoanNumber}: {w.Reason}");
            try
            {
                glId = await posting.PostLinesAsync(plan, lines, LndProductTerms.TranSetCodeOf(product),
                    "Finance write-off", "3100", product.BusinessLineCode, doc, cancellationToken);
            }
            catch (ApexProcessException ex)
            {
                throw new BusinessRuleException($"GL posting failed: {GlPostingApi.CleanMessage(ex.Message)}");
            }
        }

        foreach (var i in schedule.Where(i => i.StatusCode != "PAID")) i.StatusCode = "WRITTEN_OFF";
        loan.InterestSuspenseAmount = 0;
        loan.LateFeeSuspenseAmount = 0;
        loan.IsNonAccrual = false;
        loan.IsWriteOffProposed = false;
        // the provision, set to what it covers, is used by the write-off (22-23 Dec 2026)
        w.ProvisionAmount = provisionGl is not null ? covered : loan.ProvisionAmount;
        loan.ProvisionAmount = 0;
        loan.DaysLate = figures.DaysLate;
        Apply(w, figures);
        w.StatusCode = Statuses.Approved;
        w.DecidedBy = User;
        w.DecidedAt = clock.UtcNow;
        w.DecisionNotes = Blank(notes);
        w.WriteOffDate = today;
        w.GlTranSetId = glId;
        db.Set<LndLoanEvent>().Add(new LndLoanEvent
        {
            LoanId = loanId, EventCode = "WRITTEN_OFF", EventDate = today, EventAmount = figures.TotalAmount, GlTranSetId = glId,
            SourceDocumentType = "LND_WRITE_OFF", SourceDocumentId = w.WriteOffId,
            Notes = Cut($"Written off: principal {figures.PrincipalAmount:#,0.00}, interest {figures.InterestAmount + figures.InterestSuspenseAmount:#,0.00}, "
                + $"late fees {figures.LateFeeAmount + figures.LateFeeSuspenseAmount:#,0.00}; provision used {w.ProvisionAmount:#,0.00}"
                + (provisionGl is null ? "" : $" ({(provisionChange > 0 ? "topped up" : "released")} {Math.Abs(provisionChange):#,0.00} first, {provisionGl})")
                + (w.BoardResolutionNo is null ? "" : $"; board resolution {w.BoardResolutionNo} of {w.BoardResolutionDate:dd MMM yyyy}") + $". {w.Reason}", 1000),
        });
        await db.SaveChangesAsync(cancellationToken);
        await loans.ChangeStatusAsync(loanId, St.WrittenOff, Cut($"Write-off {w.WriteOffId}: {w.Reason}", 500), null, cancellationToken);
        if (tx is not null) await tx.CommitAsync(cancellationToken);
    }

    /// <summary>The approver rejects (the Inbox): nothing is posted. The caller's transaction holds it.</summary>
    internal async Task RejectAsync(long writeOffId, string? notes, CancellationToken cancellationToken)
    {
        var w = await PendingAsync(writeOffId, cancellationToken);
        w.StatusCode = Statuses.Rejected;
        w.DecidedBy = User;
        w.DecidedAt = clock.UtcNow;
        w.DecisionNotes = Blank(notes);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>What the approval screen shows of a write-off: the finance, the customer and what is written off.</summary>
    public async Task<WfeApprovalDetailDto> DescribeAsync(long writeOffId, CancellationToken cancellationToken)
    {
        var w = await db.Set<LndWriteOff>().AsNoTracking().SingleOrDefaultAsync(x => x.WriteOffId == writeOffId, cancellationToken)
            ?? throw new NotFoundException($"Write-off request {writeOffId} was not found.");
        var loan = await db.Set<LndLoan>().AsNoTracking().SingleAsync(x => x.LoanId == w.LoanId, cancellationToken);
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
        var f = ToFigures(w);
        static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);
        return new([new("Finance", loan.LoanNumber), new("Customer", client ?? "—"), new("Days late", f.DaysLate.ToString(CultureInfo.InvariantCulture)),
                new("Principal", N(f.PrincipalAmount)), new("Interest", N(f.InterestAmount + f.InterestSuspenseAmount)),
                new("Late fees", N(f.LateFeeAmount + f.LateFeeSuspenseAmount)), new("Charges and insurance", N(f.ChargesAmount + f.InsuranceAmount)),
                new("Total written off", N(f.TotalAmount)), new("Provision booked", N(loan.ProvisionAmount)), new("Reason", w.Reason),
                new("Board resolution", w.BoardResolutionNo is null ? "—" : $"{w.BoardResolutionNo} of {w.BoardResolutionDate:dd MMM yyyy}"),
                new("Signed resolution", w.BoardDocumentId is null ? "None" : "On the finance's documents"),
                new("Credit department memo", w.CreditMemo ?? "—")],
            ["On approval, the amounts are worked out again for the day, the GL posts and the finance is written off."],
            "Open the finance", "lnd-loan", new Dictionary<string, string> { ["loanId"] = loan.LoanId.ToString(CultureInfo.InvariantCulture) });
    }

    /// <summary>The write-off's conditions for the finance today, and a draft of the credit department's memo.</summary>
    private async Task<LndWriteOffConditionsDto> ConditionsAsync(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day, CancellationToken ct)
    {
        async Task<bool> On(string code) => await parameters.ValueAsync(code, LndParameterCatalog.ConsumerFinance, day, ct) == "true";
        var needed = LndProvisionService.BaseOf(loan, schedule);
        return new(await On(LndParameterCatalog.Codes.WriteOffBoard), await On(LndParameterCatalog.Codes.WriteOffMemo),
            await On(LndParameterCatalog.Codes.WriteOffFullProvision), loan.ProvisionAmount, needed, await MemoDraftAsync(loan, schedule, day, ct));
    }

    private static string? ProvisionShort(LndWriteOffConditionsDto c) =>
        c.FullProvisionRequired && c.ProvisionBooked + 0.005m < c.ProvisionNeeded
            ? $"The provision booked is {c.ProvisionBooked:#,0.00} of {c.ProvisionNeeded:#,0.00}: a full provision is needed first (Provisions › Run now, or the month-end run)."
            : null;

    /// <summary>A draft of the credit department's memo, written from the finance: what it is, what is owed, the collection done.</summary>
    private async Task<string> MemoDraftAsync(LndLoan loan, IReadOnlyList<LndInstallment> schedule, DateOnly day, CancellationToken ct)
    {
        var client = await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(ct);
        var f = Figures(loan, schedule, day);
        var contacts = await db.Set<Capitra.Domain.Modules.Col.ColCollectionContact>().AsNoTracking().CountAsync(x => x.LoanId == loan.LoanId, ct);
        var promises = await db.Set<Capitra.Domain.Modules.Col.ColPromiseToPay>().AsNoTracking().Where(x => x.LoanId == loan.LoanId)
            .Select(x => x.StatusCode).ToListAsync(ct);
        var visits = await db.Set<Capitra.Domain.Modules.Col.ColVisit>().AsNoTracking().CountAsync(x => x.LoanId == loan.LoanId, ct);
        var legal = await db.Set<Capitra.Domain.Modules.Col.ColLegalCase>().AsNoTracking().Where(x => x.LoanId == loan.LoanId)
            .OrderByDescending(x => x.LegalCaseId).Select(x => x.StageCode).FirstOrDefaultAsync(ct);
        var repossession = await db.Set<Capitra.Domain.Modules.Col.ColRepossession>().AsNoTracking().Where(x => x.LoanId == loan.LoanId)
            .OrderByDescending(x => x.RepossessionId).Select(x => x.StatusCode).FirstOrDefaultAsync(ct);
        static string N(decimal v) => v.ToString("#,0.00", CultureInfo.InvariantCulture);
        return string.Join("\n", new[]
        {
            $"Finance {loan.LoanNumber}, customer {client ?? "—"}: financed {N(loan.PrincipalAmount)} on {loan.DisbursementDate:dd MMM yyyy}.",
            $"{f.DaysLate} days late on {day:dd MMM yyyy}. Owed: principal {N(f.PrincipalAmount)}, interest {N(f.InterestAmount + f.InterestSuspenseAmount)}, "
                + $"late fees {N(f.LateFeeAmount + f.LateFeeSuspenseAmount)}, charges and insurance {N(f.ChargesAmount + f.InsuranceAmount)}; total {N(f.TotalAmount)}.",
            $"Provision booked: {N(loan.ProvisionAmount)}.",
            $"Collection: {contacts} contact(s), {visits} visit(s), {promises.Count} promise(s) to pay ({promises.Count(p => p == "BROKEN")} broken)"
                + (legal is null ? ", no legal case" : $", legal case at {legal.ToLowerInvariant()}")
                + (repossession is null ? ", no repossession." : $", repossession {repossession.ToLowerInvariant()}."),
            "Reasons for the write-off: ",
        });
    }

    private async Task<LndWriteOff> PendingAsync(long writeOffId, CancellationToken cancellationToken)
    {
        var w = await db.Set<LndWriteOff>().SingleOrDefaultAsync(x => x.WriteOffId == writeOffId, cancellationToken)
            ?? throw new NotFoundException($"Write-off request {writeOffId} was not found.");
        if (w.StatusCode != Statuses.Pending) throw new BusinessRuleException($"The write-off request is {w.StatusCode.ToLowerInvariant()} already.");
        return w;
    }

    private static void Apply(LndWriteOff w, LndWriteOffFiguresDto f)
    {
        w.DaysLate = f.DaysLate;
        w.PrincipalAmount = f.PrincipalAmount;
        w.InterestAmount = f.InterestAmount;
        w.InterestSuspenseAmount = f.InterestSuspenseAmount;
        w.LateFeeAmount = f.LateFeeAmount;
        w.LateFeeSuspenseAmount = f.LateFeeSuspenseAmount;
        w.ChargesAmount = f.ChargesAmount;
        w.InsuranceAmount = f.InsuranceAmount;
        w.TotalAmount = f.TotalAmount;
    }

    private static LndWriteOffFiguresDto ToFigures(LndWriteOff w) => new(w.DaysLate, w.PrincipalAmount, w.InterestAmount, w.InterestSuspenseAmount,
        w.LateFeeAmount, w.LateFeeSuspenseAmount, w.ChargesAmount, w.InsuranceAmount, w.TotalAmount);

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
