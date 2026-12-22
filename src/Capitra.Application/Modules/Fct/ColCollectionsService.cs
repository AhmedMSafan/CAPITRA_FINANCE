using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Security;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Fct;

public sealed record ColOptionDto(string Code, string Name);

/// <summary>An outcome of a contact by one channel; PROMISE: the customer promised to pay (the promise box is filled).</summary>
public sealed record ColOutcomeDto(string Channel, string Code, string Name, bool Promise = false);

/// <summary>Send the reminder email through the Communication Center's mail server; the contact is logged as Email · Sent.</summary>
public sealed record ColEmailSendDto(long LoanId, string? Subject, string? EnglishText, string? ArabicText, string? Note, string? NextActionCode,
    DateOnly? NextActionDate);

public sealed record ColCollectorDto(string UserName, string Name);

/// <summary>
/// One finance on the worklist: overdue, or (DUE_IN_DAYS set) with a bill falling due within the reminder days (Ahmed, 16 Dec 2026); then
/// OVERDUE_AMOUNT and OVERDUE_BILLS are the coming bill(s).
/// </summary>
public sealed record ColWorkRowDto(
    long LoanId, string LoanNumber, string? Goods, string? Supplier, long ClientId, string ClientName, string? Mobile, int DaysLate, string Bucket,
    decimal OverdueAmount, int OverdueBills, DateTime? LastContactAt, string? LastContactChannel, string? LastContactOutcome,
    decimal? PromiseAmount, DateOnly? PromiseDate, string? PromiseStatus, string? Collector, string? CollectorName, string? NextActionCode,
    DateOnly? NextActionDate, int? DueInDays = null, bool InLegal = false, string? LegalClosedReason = null, string? RepossessionStatus = null,
    DateOnly? HardshipUntil = null);

public sealed record ColBucketCountDto(string Bucket, int Count, decimal Amount);

public sealed record ColWorklistDto(
    DateOnly Today, IReadOnlyList<ColWorkRowDto> Rows, IReadOnlyList<ColBucketCountDto> Buckets, int PromisesDueToday, int BrokenPromises,
    int NotAssigned, IReadOnlyList<ColCollectorDto> Collectors, bool CanAssign, string Me);

public sealed record ColBillDto(int InstallmentNo, DateOnly DueDate, int DaysLate, decimal Amount, decimal LateFee);

public sealed record ColPromiseDto(long PromiseId, DateOnly MadeDate, string MadeBy, DateOnly PayByDate, decimal Amount, decimal PaidAmount, string StatusCode);

/// <summary>One line of the contact history: a contact, a payment, or a promise kept or broken.</summary>
public sealed record ColHistoryDto(DateTime At, string Kind, string Title, string? Detail, string By);

public sealed record ColContactRulesDto(int FromHour, int ToHour, int MaxCallsDay, int CallsToday, int MaxContactsWeek, int ContactsWeek);

public sealed record ColCaseDto(
    long LoanId, string LoanNumber, string? Goods, string? Supplier, long ClientId, string ClientNumber, string ClientName, string? Mobile,
    string? Address, string? Email, int DaysLate, string Bucket, decimal OverdueAmount, decimal? PayoffToday, string? Collector, string? CollectorName,
    string? NextActionCode, DateOnly? NextActionDate, IReadOnlyList<ColBillDto> Bills, IReadOnlyList<ColPromiseDto> Promises,
    IReadOnlyList<ColHistoryDto> History, ColContactRulesDto Rules, bool CanWork, bool CanAssign, IReadOnlyList<ColCollectorDto> Collectors,
    IReadOnlyList<ColOptionDto> Channels, IReadOnlyList<ColOutcomeDto> Outcomes, IReadOnlyList<ColOptionDto> Actions, DateOnly Today,
    decimal DueSoonAmount = 0, int? DueInDays = null, bool IsClosed = false, DateOnly? ClosedDate = null);

public sealed record ColContactSaveDto(
    long LoanId, string? ChannelCode, string? OutcomeCode, string? Note, string? NextActionCode, DateOnly? NextActionDate,
    decimal? PromiseAmount, DateOnly? PromiseDate);

public sealed record ColAssignDto(IReadOnlyList<long>? LoanIds, string? CollectorUserName);

public sealed record ColCollectorStatDto(string? Collector, string Name, int Finances, decimal OverdueAmount, decimal CollectedThisMonth,
    int PromisesKept, int PromisesBroken);

public sealed record ColDashboardDto(DateOnly Today, IReadOnlyList<ColBucketCountDto> Buckets, int PromisesMade, int PromisesKept,
    int PromisesBroken, int PromisesOpen, IReadOnlyList<ColCollectorStatDto> Collectors);

/// <summary>
/// Collections Phase 1 (agreed with Ahmed, 16 Dec 2026, Previews 8 and 9; free tools only). The worklist of overdue finances, assigning
/// them to collectors, the customer collection page with contacts logged after they happen (call, SMS, WhatsApp, visit, letter),
/// promises to pay (kept when the finance's payments from the promise day reach the amount, broken the day after the pay-by date), the
/// contact rules (Collections settings) and the dashboard. A collector (COLLECTION.WORK) works the finances assigned to them and the ones
/// not assigned; a supervisor (COLLECTION.ASSIGN) works all and assigns.
/// </summary>
public sealed class ColCollectionsService(ICapitraDbContext db, ICurrentUser currentUser, IClock clock, BusinessDay businessDay,
    IModuleSettings settings, IUserDirectory users, LndFinanceSummaryService summary, ICustomerEmailSender email, LndHardshipService hardship)
{
    public static readonly ColOptionDto[] Channels =
    [
        new("CALL", "Call"), new("SMS", "SMS"), new("WHATSAPP", "WhatsApp"), new("EMAIL", "Email"), new("VISIT", "Visit"),
        new("LETTER", "Letter"),
    ];

    /// <summary>Each channel's own outcomes (Ahmed, 16 Dec 2026).</summary>
    public static readonly ColOutcomeDto[] Outcomes =
    [
        new("CALL", "PROMISED", "Promised to pay", true), new("CALL", "REFUSED", "Refused"), new("CALL", "ASKED_TIME", "Asked for time"),
        new("CALL", "NO_ANSWER", "No answer"), new("CALL", "PHONE_OFF", "Phone off"), new("CALL", "WRONG_NUMBER", "Wrong number"),
        new("CALL", "RELATIVE", "Spoke to a relative"),
        .. Message("SMS", "NOT_DELIVERED", "Not delivered"),
        .. Message("WHATSAPP", "NOT_DELIVERED", "Not delivered"),
        .. Message("EMAIL", "BOUNCED", "Bounced (wrong email)"),
        new("VISIT", "MET_PROMISED", "Met · promised to pay", true), new("VISIT", "MET_REFUSED", "Met · refused"),
        new("VISIT", "MET_ASKED_TIME", "Met · asked for time"), new("VISIT", "NOT_HOME", "Not at home"), new("VISIT", "RELATIVE", "Spoke to a relative"),
        new("VISIT", "WRONG_ADDRESS", "Wrong address"),
        new("LETTER", "POSTED", "Sent by post"), new("LETTER", "HAND_DELIVERED", "Delivered by hand"),
        new("LETTER", "RETURNED", "Returned (wrong address)"),
    ];

    private static ColOutcomeDto[] Message(string channel, string failCode, string failName) =>
    [
        new(channel, "SENT", "Sent"), new(channel, "REPLIED_PROMISED", "Replied · promised to pay", true),
        new(channel, "REPLIED_ASKED_TIME", "Replied · asked for time"), new(channel, failCode, failName),
    ];

    /// <summary>The outcome's name (a contact logged before 16 Dec 2026 may have an outcome no longer offered).</summary>
    private static string OutcomeName(string channel, string code) =>
        Outcomes.FirstOrDefault(x => x.Channel == channel && x.Code == code)?.Name ?? Outcomes.FirstOrDefault(x => x.Code == code)?.Name
        ?? code switch { "SENT" => "Sent", "NOT_HOME" => "Not at home", _ => code };

    public static readonly ColOptionDto[] Actions =
        [new("CALL", "Call"), new("VISIT", "Visit"), new("LETTER", "Letter"), new("CHECK_PAYMENT", "Check payment"), new("ESCALATE", "Escalate")];

    /// <summary>The worklist group of finances with a bill falling due within the reminder days.</summary>
    public const string DueSoon = "Due soon";

    internal static readonly string[] PaymentEvents = ["RECEIPT", "RESCHEDULE", "SETTLEMENT", "PREPAYMENT"];
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    /// <summary>A collector works only the finances a Collections supervisor assigned to them (17 Dec 2026).</summary>
    public const string NotAssignedYet = "Not assigned to you yet. A Collections supervisor assigns finances.";

    // ---------------------------------------------------------------- worklist

    public async Task<ColWorklistDto> WorklistAsync(CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        await RefreshPromisesAsync(null, today, ct);
        var rows = await RowsAsync(today, ct);
        var collectors = await CollectorsAsync(ct);
        var canAssign = await CanAssignAsync(ct);
        // a collector sees the finances assigned to them and the ones not assigned yet (view only), not the other collectors' (17 Dec 2026)
        if (!canAssign) rows = [.. rows.Where(r => r.Collector is null || string.Equals(r.Collector, User, StringComparison.OrdinalIgnoreCase))];
        return new ColWorklistDto(today, rows, BucketCounts(rows),
            rows.Count(r => r.PromiseStatus == "OPEN" && r.PromiseDate == today), rows.Count(r => r.PromiseStatus == "BROKEN"),
            rows.Count(r => r.Collector is null), collectors, canAssign, User);
    }

    private static List<ColBucketCountDto> BucketCounts(IEnumerable<ColWorkRowDto> rows) =>
        [.. rows.GroupBy(r => r.Bucket).Select(g => new ColBucketCountDto(g.Key, g.Count(), g.Sum(r => r.OverdueAmount)))
            .OrderBy(b => b.Bucket == DueSoon ? -1 : b.Bucket.EndsWith('+') ? int.MaxValue : int.Parse(b.Bucket.Split('-')[0], CultureInfo.InvariantCulture))];

    /// <summary>The last day a coming bill is shown on the worklist: today + the reminder days; none when the setting is 0.</summary>
    private async Task<DateOnly> HorizonAsync(DateOnly today, CancellationToken ct)
    {
        var days = await settings.IntAsync(ModuleSettingCatalog.Codes.LndColRemindDays, ct);
        return days > 0 ? today.AddDays(days) : today.AddDays(-1);
    }

    /// <summary>
    /// Every active finance with a bill past its due date and not fully paid; with none, the ones with a bill not paid falling due from
    /// today to the reminder days ahead (Due soon).
    /// </summary>
    internal async Task<List<ColWorkRowDto>> RowsAsync(DateOnly today, CancellationToken ct)
    {
        var horizon = await HorizonAsync(today, ct);
        var last = horizon < today ? today.AddDays(-1) : horizon;
        var bills = await (from i in db.Set<LndInstallment>().AsNoTracking()
                           join l in db.Set<LndLoan>().AsNoTracking() on i.LoanId equals l.LoanId
                           where l.StatusCode == St.Active && i.DueDate <= last && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled
                           select i).ToListAsync(ct);
        var overdue = bills.Where(i => LndEod.Owed(i) > 0).GroupBy(i => i.LoanId).ToDictionary(g => g.Key, g =>
        {
            // overdue bills when there are any, else the coming ones
            var late = g.Where(i => i.DueDate < today).ToList();
            var shown = late.Count > 0 ? late : g.ToList();
            return (Amount: shown.Sum(i => LndEod.Owed(i)), Count: shown.Count, Oldest: shown.Min(i => i.DueDate));
        });
        var ids = overdue.Keys.ToList();
        if (ids.Count == 0) return [];

        var loans = await (from l in db.Set<LndLoan>().AsNoTracking()
                           join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                           where ids.Contains(l.LoanId)
                           select new { l.LoanId, l.LoanNumber, l.GoodsDescription, l.MerchantName, l.ClientId, l.LicenceCode, c.ClientName, c.MobileNumber })
            .ToListAsync(ct);
        var cases = await db.Set<ColCollectionCase>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToDictionaryAsync(x => x.LoanId, ct);
        var lastContact = (await db.Set<ColCollectionContact>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToListAsync(ct))
            .GroupBy(x => x.LoanId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ContactAt).First());
        var promises = (await db.Set<ColPromiseToPay>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToListAsync(ct))
            .GroupBy(x => x.LoanId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.PromiseId).First());
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        var ends = new Dictionary<string, IReadOnlyList<int>>();

        var rows = new List<ColWorkRowDto>();
        foreach (var l in loans)
        {
            var o = overdue[l.LoanId];
            if (!ends.TryGetValue(l.LicenceCode, out var e)) ends[l.LicenceCode] = e = await summary.BucketEndsAsync(l.LicenceCode, today, ct);
            var days = today.DayNumber - o.Oldest.DayNumber;
            var soon = days <= 0;
            cases.TryGetValue(l.LoanId, out var cs);
            lastContact.TryGetValue(l.LoanId, out var lc);
            promises.TryGetValue(l.LoanId, out var p);
            rows.Add(new ColWorkRowDto(l.LoanId, l.LoanNumber, l.GoodsDescription, l.MerchantName, l.ClientId, l.ClientName, l.MobileNumber, soon ? 0 : days,
                soon ? DueSoon : LndFinanceSummaryService.Bucket(days, e), o.Amount, o.Count, lc?.ContactAt, lc?.ChannelCode, lc?.OutcomeCode,
                p?.Amount, p?.PayByDate, p?.StatusCode, cs?.CollectorUserName,
                cs?.CollectorUserName is { } u ? names.GetValueOrDefault(u, u) : null, cs?.NextActionCode, cs?.NextActionDate,
                soon ? -days : null));
        }
        // in legal (Phase 2): still on the worklist, marked
        var legal = (await db.Set<ColLegalCase>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && x.StageCode != "CLOSED").Select(x => x.LoanId)
            .ToListAsync(ct)).ToHashSet();
        // no open case: the last closed case's reason, shown as "Legal closed · reason"
        var closedLegal = (await db.Set<ColLegalCase>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && x.StageCode == "CLOSED")
                .Select(x => new { x.LoanId, x.LegalCaseId, x.ClosingReasonCode }).ToListAsync(ct))
            .GroupBy(x => x.LoanId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.LegalCaseId).First().ClosingReasonCode);
        rows = [.. rows.Select(r => legal.Contains(r.LoanId) ? r with { InLegal = true }
            : closedLegal.TryGetValue(r.LoanId, out var why)
                ? r with { LegalClosedReason = ColLegalService.ClosingReasons.FirstOrDefault(o => o.Code == why)?.Name ?? why ?? "—" } : r)];
        // a repossession in progress (Collections Phase 3 C, 18 Dec 2026): shown on the row
        var repos = (await db.Set<ColRepossession>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && (x.StatusCode == "PENDING" || x.StatusCode == "APPROVED" || x.StatusCode == "TAKEN"))
            .Select(x => new { x.LoanId, x.StatusCode }).ToListAsync(ct)).GroupBy(x => x.LoanId).ToDictionary(g => g.Key, g => g.First().StatusCode);
        rows = [.. rows.Select(r => repos.TryGetValue(r.LoanId, out var rs) ? r with { RepossessionStatus = rs } : r)];
        // hardship (22 Dec 2026): an open case shows on the row with its end date
        var hardship = (await db.Set<LndHardshipCase>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && x.StatusCode == LndHardshipService.Open)
            .Select(x => new { x.LoanId, x.ToDate }).ToListAsync(ct)).GroupBy(x => x.LoanId).ToDictionary(g => g.Key, g => g.Max(x => x.ToDate));
        rows = [.. rows.Select(r => hardship.TryGetValue(r.LoanId, out var until) ? r with { HardshipUntil = until } : r)];
        // broken promises first, then the next action that is due soonest, then the most days late
        return [.. rows.OrderBy(r => r.PromiseStatus == "BROKEN" ? 0 : 1).ThenBy(r => r.NextActionDate ?? DateOnly.MaxValue)
            .ThenByDescending(r => r.DaysLate)];
    }

    // ---------------------------------------------------------------- assign

    public async Task<int> AssignAsync(ColAssignDto dto, CancellationToken ct)
    {
        var ids = (dto.LoanIds ?? []).Distinct().ToList();
        if (ids.Count == 0) throw new BusinessRuleException("Choose the finances to assign.");
        var collector = string.IsNullOrWhiteSpace(dto.CollectorUserName) ? null : dto.CollectorUserName.Trim();
        if (collector is not null && !(await CollectorsAsync(ct)).Any(c => string.Equals(c.UserName, collector, StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException($"{collector} is not a collector. Give the user the Collector role first.");
        var closed = await db.Set<LndLoan>().AsNoTracking().Where(l => ids.Contains(l.LoanId) && l.StatusCode == St.Closed).Select(l => l.LoanNumber).FirstOrDefaultAsync(ct);
        if (closed is not null) throw new BusinessRuleException(ClosedFinance(closed));
        var now = clock.UtcNow;
        foreach (var id in ids)
        {
            var c = await CaseAsync(id, ct);
            c.CollectorUserName = collector;
            c.AssignedBy = User;
            c.AssignedAt = now;
        }
        await db.SaveChangesAsync(ct);
        return ids.Count;
    }

    /// <summary>The finance's case, made the first time it is needed.</summary>
    internal async Task<ColCollectionCase> CaseAsync(long loanId, CancellationToken ct)
    {
        var c = await db.Set<ColCollectionCase>().FirstOrDefaultAsync(x => x.LoanId == loanId, ct);
        if (c is not null) return c;
        var clientId = await db.Set<LndLoan>().Where(x => x.LoanId == loanId).Select(x => (long?)x.ClientId).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        c = new ColCollectionCase { LoanId = loanId, ClientId = clientId };
        db.Set<ColCollectionCase>().Add(c);
        return c;
    }

    // ---------------------------------------------------------------- customer collection page

    public async Task<ColCaseDto> GetAsync(long loanId, CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        await RefreshPromisesAsync(loanId, today, ct);
        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var client = await db.Set<CrmClient>().AsNoTracking().FirstAsync(x => x.ClientId == loan.ClientId, ct);
        var s = await summary.GetAsync(loanId, ct);
        var horizon = await HorizonAsync(today, ct);
        var lastDue = horizon < today ? today.AddDays(-1) : horizon;
        // the overdue bills and the ones falling due within the reminder days (negative days late: due in)
        var bills = (await db.Set<LndInstallment>().AsNoTracking()
                .Where(i => i.LoanId == loanId && i.DueDate <= lastDue && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled)
                .OrderBy(i => i.InstallmentNo).ToListAsync(ct))
            .Where(i => LndEod.Owed(i) > 0)
            .Select(i => new ColBillDto(i.InstallmentNo, i.DueDate, today.DayNumber - i.DueDate.DayNumber, LndEod.Owed(i) - (i.LateFeeDueAmount - i.LateFeePaidAmount),
                i.LateFeeDueAmount - i.LateFeePaidAmount)).ToList();
        var c = await db.Set<ColCollectionCase>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == loanId, ct);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);
        var promises = await db.Set<ColPromiseToPay>().AsNoTracking().Where(x => x.LoanId == loanId).OrderByDescending(x => x.PromiseId).ToListAsync(ct);
        var ends = await summary.BucketEndsAsync(loan.LicenceCode, today, ct);
        var days = bills.Count == 0 ? 0 : Math.Max(0, bills.Max(b => b.DaysLate));
        var coming = bills.Where(b => b.DaysLate <= 0).ToList();
        var address = string.Join(", ", new[] { client.AddressLine, client.Governorate }.Where(x => !string.IsNullOrWhiteSpace(x)));
        // a closed (paid off) finance is display only (Ahmed, 18 Dec 2026): no contact, no assignment
        var closed = loan.StatusCode == St.Closed;
        var canAssign = !closed && await CanAssignAsync(ct);
        DateOnly? closedOn = closed
            ? await db.Set<LndLoanStatusHist>().AsNoTracking().Where(h => h.LoanId == loanId && h.ToStatusCode == St.Closed)
                .OrderByDescending(h => h.LoanStatusHistId).Select(h => (DateTime?)h.CreatedAt).FirstOrDefaultAsync(ct) is { } at ? DateOnly.FromDateTime(at) : null
            : null;
        return new ColCaseDto(loan.LoanId, loan.LoanNumber, loan.GoodsDescription, loan.MerchantName, client.ClientId, client.ClientNumber,
            client.ClientName, client.MobileNumber, address.Length == 0 ? null : address, client.Email, days,
            days == 0 && coming.Count > 0 ? DueSoon : LndFinanceSummaryService.Bucket(days, ends),
            bills.Where(b => b.DaysLate > 0).Sum(b => b.Amount + b.LateFee), s.PayoffToday, c?.CollectorUserName,
            c?.CollectorUserName is { } u ? names.GetValueOrDefault(u, u) : null, c?.NextActionCode, c?.NextActionDate, bills,
            [.. promises.Select(p => new ColPromiseDto(p.PromiseId, p.MadeDate, names.GetValueOrDefault(p.CreatedBy, p.CreatedBy), p.PayByDate, p.Amount,
                p.PaidAmount, p.StatusCode))],
            await HistoryAsync(loanId, promises, names, ct), await RulesAsync(loan.ClientId, ct),
            !closed && (canAssign || (await CanWorkAsync(ct) && c?.CollectorUserName is not null && string.Equals(c.CollectorUserName, User, StringComparison.OrdinalIgnoreCase))),
            canAssign, canAssign ? await CollectorsAsync(ct) : [], Channels, Outcomes, Actions, today,
            coming.Sum(b => b.Amount + b.LateFee), coming.Count == 0 ? null : -coming.Max(b => b.DaysLate), closed, closedOn);
    }

    /// <summary>The message when something is asked of a closed (paid off) finance: its page is display only.</summary>
    public static string ClosedFinance(string loanNumber) => $"Finance {loanNumber} is closed (paid off). Its collection page is display only.";

    private async Task<List<ColHistoryDto>> HistoryAsync(long loanId, List<ColPromiseToPay> promises, Dictionary<string, string> names, CancellationToken ct)
    {
        var list = new List<ColHistoryDto>();
        var contacts = await db.Set<ColCollectionContact>().AsNoTracking().Where(x => x.LoanId == loanId).ToListAsync(ct);
        foreach (var x in contacts)
        {
            var promise = x.PromiseId is { } pid ? promises.FirstOrDefault(p => p.PromiseId == pid) : null;
            var detail = string.Join(" · ", new[]
            {
                promise is null ? null : $"{promise.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} by {promise.PayByDate.ToString("dd MMM", CultureInfo.InvariantCulture)}",
                x.Note,
            }.Where(t => !string.IsNullOrWhiteSpace(t)));
            // an automatic reminder (Phase 2) was sent by End of Day
            list.Add(new ColHistoryDto(x.ContactAt, "CONTACT:" + x.ChannelCode,
                $"{Name(Channels, x.ChannelCode)} · {OutcomeName(x.ChannelCode, x.OutcomeCode)}{(x.ReminderCode is null ? "" : " (automatic)")}",
                detail.Length == 0 ? null : detail, x.ReminderCode is null ? names.GetValueOrDefault(x.CreatedBy, x.CreatedBy) : "End of Day"));
        }
        foreach (var p in promises.Where(p => p.StatusCode != "OPEN" && p.ClosedDate is not null))
            list.Add(new ColHistoryDto(p.ClosedDate!.Value.ToDateTime(TimeOnly.MinValue), "PROMISE:" + p.StatusCode,
                p.StatusCode == "KEPT" ? "Promise kept" : "Promise broken",
                $"{p.Amount.ToString("#,0.00", CultureInfo.InvariantCulture)} by {p.PayByDate.ToString("dd MMM", CultureInfo.InvariantCulture)}"
                + (p.StatusCode == "BROKEN" ? $" · {p.PaidAmount.ToString("#,0.00", CultureInfo.InvariantCulture)} paid" : ""), "system"));
        var payments = await db.Set<LndLoanEvent>().AsNoTracking().Where(x => x.LoanId == loanId && PaymentEvents.Contains(x.EventCode))
            .OrderByDescending(x => x.LoanEventId).Take(20).ToListAsync(ct);
        var reversed = await ReversedAsync(payments.Select(x => x.GlTranSetId), ct);
        foreach (var e in payments)
            list.Add(new ColHistoryDto(e.CreatedAt, "PAYMENT", $"Payment received · {e.EventAmount.ToString("#,0.00", CultureInfo.InvariantCulture)}",
                (e.GlTranSetId ?? "") + (e.GlTranSetId is not null && reversed.Contains(e.GlTranSetId) ? " · reversed" : ""), "system"));
        return [.. list.OrderByDescending(x => x.At).Take(60)];
    }

    private static string Name(ColOptionDto[] list, string code) => list.FirstOrDefault(x => x.Code == code)?.Name ?? code;

    // ---------------------------------------------------------------- log a contact

    public Task<ColCaseDto> SaveContactAsync(ColContactSaveDto dto, CancellationToken ct) => LogAsync(dto, null, ct);

    /// <summary>
    /// Sends the reminder email to the customer's CRM email through the Communication Center's mail server (recorded in its email log)
    /// and logs the contact as Email · Sent, after the same checks as logging a contact. Not sent: nothing is logged and the reason is shown.
    /// </summary>
    public async Task<ColCaseDto> SendEmailAsync(ColEmailSendDto dto, CancellationToken ct)
    {
        var subject = (dto.Subject ?? "").Trim();
        var english = (dto.EnglishText ?? "").Trim();
        var arabic = (dto.ArabicText ?? "").Trim();
        if (subject.Length == 0) throw new BusinessRuleException("Enter the email subject.");
        if (subject.Length > 300) throw new BusinessRuleException("The subject can have at most 300 characters.");
        if (english.Length == 0 && arabic.Length == 0) throw new BusinessRuleException("Enter the email message.");
        var to = await (from l in db.Set<LndLoan>().AsNoTracking()
                        join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                        where l.LoanId == dto.LoanId
                        select c.Email).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(to)) throw new BusinessRuleException("The customer has no email in CRM.");
        var note = (dto.Note ?? "").Trim();
        return await LogAsync(new ColContactSaveDto(dto.LoanId, "EMAIL", "SENT", note.Length == 0 ? $"Subject: {subject}" : $"Subject: {subject} · {note}",
            dto.NextActionCode, dto.NextActionDate, null, null), async () =>
        {
            var (status, error) = await email.SendAsync(to.Trim(), subject, english, arabic, ct);
            if (status != "SENT")
                throw new BusinessRuleException(status switch
                {
                    "NOT_CONFIGURED" => "The email was not sent: no mail server is set up in the Communication Center.",
                    _ => $"The email was not sent: {error ?? status}.",
                });
        }, ct);
    }

    /// <summary>
    /// A planned field visit's result (Collections Phase 3 B, 18 Dec 2026): logged as a Visit contact. The visit was planned by a supervisor and
    /// done in the hours, so the contact hours and counts are not checked again, nor the finance's collector (the visit's collector records it).
    /// </summary>
    internal Task<ColCaseDto> LogVisitAsync(ColContactSaveDto dto, CancellationToken ct) => LogAsync(dto, null, ct, true);

    private async Task<ColCaseDto> LogAsync(ColContactSaveDto dto, Func<Task>? send, CancellationToken ct, bool plannedVisit = false)
    {
        var channel = (dto.ChannelCode ?? "").Trim().ToUpperInvariant();
        var outcome = (dto.OutcomeCode ?? "").Trim().ToUpperInvariant();
        if (!Channels.Any(x => x.Code == channel)) throw new BusinessRuleException("Choose how the customer was contacted.");
        var outcomeDef = Outcomes.FirstOrDefault(x => x.Channel == channel && x.Code == outcome)
            ?? throw new BusinessRuleException("Choose the outcome.");
        var action = string.IsNullOrWhiteSpace(dto.NextActionCode) ? null : dto.NextActionCode.Trim().ToUpperInvariant();
        if (action is not null && !Actions.Any(x => x.Code == action)) throw new BusinessRuleException("Choose the next action from the list.");
        var today = await businessDay.TodayAsync(ct);
        if (dto.NextActionDate is { } nd && nd < today) throw new BusinessRuleException("The next action cannot be before today.");

        var loan = await db.Set<LndLoan>().AsNoTracking().FirstOrDefaultAsync(x => x.LoanId == dto.LoanId, ct)
            ?? throw new NotFoundException($"Finance {dto.LoanId} was not found.");
        if (loan.StatusCode == St.Closed) throw new BusinessRuleException(ClosedFinance(loan.LoanNumber));
        var c = await CaseAsync(loan.LoanId, ct);
        if (!plannedVisit && !await CanAssignAsync(ct))
        {
            if (!await CanWorkAsync(ct)) throw new BusinessRuleException("You are not a collector.");
            if (c.CollectorUserName is null) throw new BusinessRuleException(NotAssignedYet);
            if (!string.Equals(c.CollectorUserName, User, StringComparison.OrdinalIgnoreCase))
                throw new BusinessRuleException($"This finance is assigned to {c.CollectorUserName}. Ask a supervisor to reassign it.");
        }

        // the contact rules (consumer protection): hours for calls and visits, calls a day, contacts a week; letters are not counted
        var rules = await RulesAsync(loan.ClientId, ct);
        var hour = TimeZoneInfo.ConvertTimeFromUtc(clock.UtcNow, Cairo).Hour;
        if (!plannedVisit && RuleProblem(channel, hour, rules) is { } problem) throw new BusinessRuleException(problem);

        // the email goes out only once every check has passed
        if (send is not null) await send();

        ColPromiseToPay? promise = null;
        if (outcomeDef.Promise)
        {
            if (dto.PromiseAmount is not > 0) throw new BusinessRuleException("Enter the amount the customer promised to pay.");
            if (decimal.Round(dto.PromiseAmount.Value, 2) != dto.PromiseAmount) throw new BusinessRuleException("The amount can have at most 2 decimals.");
            if (dto.PromiseDate is not { } by || by < today) throw new BusinessRuleException("Enter the date the customer will pay by (today or later).");
            if (await db.Set<ColPromiseToPay>().AnyAsync(x => x.LoanId == loan.LoanId && x.StatusCode == "OPEN", ct))
                throw new BusinessRuleException("This finance already has an open promise to pay; it is kept or broken first.");
            promise = new ColPromiseToPay { LoanId = loan.LoanId, ClientId = loan.ClientId, MadeDate = today, PayByDate = by, Amount = dto.PromiseAmount.Value };
            db.Set<ColPromiseToPay>().Add(promise);
            await db.SaveChangesAsync(ct);
        }

        var note = (dto.Note ?? "").Trim();
        // with a promise and no next action given: check the payment on the pay-by date
        var nextCode = action ?? (promise is null ? null : "CHECK_PAYMENT");
        var nextDate = dto.NextActionDate ?? promise?.PayByDate;
        db.Set<ColCollectionContact>().Add(new ColCollectionContact
        {
            LoanId = loan.LoanId, ClientId = loan.ClientId, ChannelCode = channel, OutcomeCode = outcome, Note = note.Length == 0 ? null : note[..Math.Min(note.Length, 1000)],
            ContactAt = clock.UtcNow, NextActionCode = nextCode, NextActionDate = nextDate, PromiseId = promise?.PromiseId,
        });
        c.NextActionCode = nextCode;
        c.NextActionDate = nextDate;
        await db.SaveChangesAsync(ct);
        return await GetAsync(loan.LoanId, ct);
    }

    private async Task<ColContactRulesDto> RulesAsync(long clientId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var local = TimeZoneInfo.ConvertTimeFromUtc(now, Cairo).Date;
        var dayStart = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Cairo);
        var weekStart = now.AddDays(-7);
        var recent = await db.Set<ColCollectionContact>().AsNoTracking().Where(x => x.ClientId == clientId && x.ContactAt >= weekStart)
            .Select(x => new { x.ChannelCode, x.ContactAt }).ToListAsync(ct);
        return new ColContactRulesDto(await settings.IntAsync(ModuleSettingCatalog.Codes.LndColCallFromHour, ct),
            await settings.IntAsync(ModuleSettingCatalog.Codes.LndColCallToHour, ct), await settings.IntAsync(ModuleSettingCatalog.Codes.LndColMaxCallsDay, ct),
            recent.Count(x => x.ChannelCode == "CALL" && x.ContactAt >= dayStart), await settings.IntAsync(ModuleSettingCatalog.Codes.LndColMaxContactsWeek, ct),
            recent.Count(x => x.ChannelCode != "LETTER"));
    }

    // ---------------------------------------------------------------- promises

    /// <summary>
    /// Open promises (all, or one finance's): kept once the finance's payments from the promise day reach the amount (a reversed payment does
    /// not count), broken the day after the pay-by date if not.
    /// </summary>
    private async Task RefreshPromisesAsync(long? loanId, DateOnly today, CancellationToken ct)
    {
        var open = await db.Set<ColPromiseToPay>().Where(x => x.StatusCode == "OPEN" && (loanId == null || x.LoanId == loanId)).ToListAsync(ct);
        if (open.Count == 0) return;
        var loans = open.Select(x => x.LoanId).Distinct().ToList();
        var from = open.Min(x => x.MadeDate);
        var events = await db.Set<LndLoanEvent>().AsNoTracking()
            .Where(x => loans.Contains(x.LoanId) && PaymentEvents.Contains(x.EventCode) && x.EventDate >= from)
            .Select(x => new { x.LoanId, x.EventDate, x.EventAmount, x.GlTranSetId }).ToListAsync(ct);
        var reversed = await ReversedAsync(events.Select(x => x.GlTranSetId), ct);
        foreach (var p in open)
            Settle(p, events.Where(e => e.LoanId == p.LoanId && (e.GlTranSetId is null || !reversed.Contains(e.GlTranSetId)))
                .Select(e => (e.EventDate, e.EventAmount)), today);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// An open promise against the finance's payments (not reversed): KEPT on the day the payments from MADE_DATE on reach the amount,
    /// BROKEN the day after PAY_BY_DATE if they did not; else it stays OPEN with what was paid so far.
    /// </summary>
    public static void Settle(ColPromiseToPay p, IEnumerable<(DateOnly Date, decimal Amount)> payments, DateOnly today)
    {
        var paid = payments.Where(e => e.Date >= p.MadeDate).OrderBy(e => e.Date).ToList();
        p.PaidAmount = paid.Sum(e => e.Amount);
        if (p.PaidAmount >= p.Amount)
        {
            var running = 0m;
            p.ClosedDate = paid.First(e => (running += e.Amount) >= p.Amount).Date;
            p.StatusCode = "KEPT";
        }
        else if (today > p.PayByDate)
        {
            p.StatusCode = "BROKEN";
            p.ClosedDate = p.PayByDate.AddDays(1);
        }
    }

    /// <summary>Why a contact by this channel is not allowed now under the contact rules, or null; letters are not counted.</summary>
    public static string? RuleProblem(string channel, int hour, ColContactRulesDto rules)
    {
        if (channel is "CALL" or "VISIT" && (hour < rules.FromHour || hour >= rules.ToHour))
            return $"Calls and visits are allowed from {rules.FromHour}:00 to {rules.ToHour}:00 only.";
        if (channel == "CALL" && rules.CallsToday >= rules.MaxCallsDay)
            return $"This customer was already called {rules.CallsToday} times today; the most is {rules.MaxCallsDay}.";
        if (channel != "LETTER" && rules.ContactsWeek >= rules.MaxContactsWeek)
            return $"This customer was already contacted {rules.ContactsWeek} times in 7 days; the most is {rules.MaxContactsWeek}.";
        return null;
    }

    private async Task<HashSet<string>> ReversedAsync(IEnumerable<string?> tranSets, CancellationToken ct)
    {
        var list = tranSets.OfType<string>().Distinct().ToList();
        return list.Count == 0 ? [] : [.. await db.Set<ColPaymentReversal>().AsNoTracking()
            .Where(x => x.StatusCode == ColPaymentReversalService.Approved && list.Contains(x.PaymentGlTranSetId)).Select(x => x.PaymentGlTranSetId).ToListAsync(ct)];
    }

    // ---------------------------------------------------------------- automatic email reminders (End of Day)

    public const string DueSoonReminder = "DUE_SOON";
    public const string OverdueReminder = "OVERDUE";

    /// <summary>The Collection settings of the automatic reminders.</summary>
    public sealed record ReminderSettings(bool DueSoon, bool Overdue, int RepeatDays, int StopDays, int RemindDays);

    /// <summary>
    /// The reminder a finance gets on the day, or null (Ahmed, 17 Dec 2026, Preview 12). Overdue (days late from 1 up to the stop days): once
    /// for each time it falls late, then again every repeat days (0: once). Not late, with a bill falling due within the reminder days: once
    /// for that bill. lastDueSoon and lastOverdue are the days the last automatic reminders of each kind were sent.
    /// </summary>
    public static string? ReminderDue(ReminderSettings s, DateOnly day, int daysLate, DateOnly? oldestLateDue, DateOnly? nextDue,
        DateOnly? lastDueSoon, DateOnly? lastOverdue)
    {
        if (daysLate > 0)
        {
            if (!s.Overdue || daysLate > s.StopDays || oldestLateDue is not { } late) return null;
            if (lastOverdue is not { } last || last < late) return OverdueReminder;
            return s.RepeatDays > 0 && day.DayNumber - last.DayNumber >= s.RepeatDays ? OverdueReminder : null;
        }
        if (!s.DueSoon || s.RemindDays <= 0 || nextDue is not { } next || next < day || next.DayNumber - day.DayNumber > s.RemindDays) return null;
        return lastDueSoon is { } sent && sent >= next.AddDays(-s.RemindDays) ? null : DueSoonReminder;
    }

    /// <summary>The ready reminder, in English and Arabic (the same text collectors send by hand).</summary>
    public static (string Subject, string English, string Arabic) ReminderText(string kind, string clientName, string loanNumber, decimal amount, DateOnly? dueDate)
    {
        var a = amount.ToString("#,0.00", CultureInfo.InvariantCulture);
        if (kind == OverdueReminder)
            return ($"CAPITRA Finance · payment reminder · {loanNumber}",
                $"Dear {clientName}, this is a reminder from CAPITRA Finance that {a} EGP is overdue on your finance {loanNumber}. Please pay at your "
                + "earliest convenience or reply to this message. Thank you.",
                $"السيد/السيدة {clientName}، نذكركم من كابيترا للتمويل بأن مبلغ {a} جنيه متأخر السداد على تمويلكم رقم {loanNumber}. يرجى السداد في أقرب وقت أو "
                + "الرد على هذه الرسالة. شكرًا لكم.");
        var d = dueDate?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "";
        return ($"CAPITRA Finance · instalment reminder · {loanNumber}",
            $"Dear {clientName}, this is a reminder from CAPITRA Finance that your instalment of {a} EGP on your finance {loanNumber} is due on {d}. Thank you.",
            $"السيد/السيدة {clientName}، نذكركم من كابيترا للتمويل بأن قسطكم بمبلغ {a} جنيه على تمويلكم رقم {loanNumber} مستحق في {d}. شكرًا لكم.");
    }

    /// <summary>
    /// End of Day: emails the reminders due on the day through the Communication Center's mail server and logs each as Email · Sent with its
    /// reminder kind. Skipped: customers with no email in CRM, finances in legal, and customers already at the contacts a week (the reminder
    /// waits). Returns (sent, skipped, failed, the reason when no mail server is set up).
    /// </summary>
    public async Task<(int Sent, int Skipped, int Failed, string? Stopped)> RemindAsync(DateOnly day, CancellationToken ct)
    {
        var s = new ReminderSettings(await settings.BoolAsync(ModuleSettingCatalog.Codes.ColAutoRemindDueSoon, ct),
            await settings.BoolAsync(ModuleSettingCatalog.Codes.ColAutoRemindOverdue, ct),
            await settings.IntAsync(ModuleSettingCatalog.Codes.ColAutoRemindRepeatDays, ct), await settings.IntAsync(ModuleSettingCatalog.Codes.ColAutoRemindStopDays, ct),
            await settings.IntAsync(ModuleSettingCatalog.Codes.LndColRemindDays, ct));
        if (!s.DueSoon && !s.Overdue) return (0, 0, 0, null);
        var last = day.AddDays(Math.Max(0, s.RemindDays));
        var bills = (await (from i in db.Set<LndInstallment>().AsNoTracking()
                            join l in db.Set<LndLoan>().AsNoTracking() on i.LoanId equals l.LoanId
                            where l.StatusCode == St.Active && i.DueDate <= last && i.StatusCode != "PAID" && i.StatusCode != LndEod.Rescheduled
                            select i).ToListAsync(ct)).Where(i => LndEod.Owed(i) > 0).GroupBy(i => i.LoanId).ToList();
        if (bills.Count == 0) return (0, 0, 0, null);
        var ids = bills.Select(g => g.Key).ToList();
        var loans = await (from l in db.Set<LndLoan>().AsNoTracking()
                           join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                           where ids.Contains(l.LoanId)
                           select new { l.LoanId, l.LoanNumber, l.ClientId, c.ClientName, c.Email }).ToDictionaryAsync(x => x.LoanId, ct);
        var legal = (await db.Set<ColLegalCase>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && x.StageCode != "CLOSED").Select(x => x.LoanId)
            .ToListAsync(ct)).ToHashSet();
        // hardship (22 Dec 2026): no reminder while the customer's case pauses Collections
        legal.UnionWith(await hardship.CollectionPausedAsync(ids, day, ct));
        var sentBefore = (await db.Set<ColCollectionContact>().AsNoTracking().Where(x => ids.Contains(x.LoanId) && x.ReminderCode != null)
                .Select(x => new { x.LoanId, x.ReminderCode, x.ContactAt }).ToListAsync(ct))
            .GroupBy(x => (x.LoanId, x.ReminderCode!)).ToDictionary(g => g.Key, g => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(g.Max(x => x.ContactAt), Cairo)));
        var maxWeek = await settings.IntAsync(ModuleSettingCatalog.Codes.LndColMaxContactsWeek, ct);
        int sent = 0, skipped = 0, failed = 0;
        foreach (var g in bills)
        {
            var l = loans[g.Key];
            var late = g.Where(i => i.DueDate < day).ToList();
            var coming = g.Where(i => i.DueDate >= day).OrderBy(i => i.DueDate).ToList();
            var kind = ReminderDue(s, day, late.Count == 0 ? 0 : day.DayNumber - late.Min(i => i.DueDate).DayNumber, late.Count == 0 ? null : late.Min(i => i.DueDate),
                coming.Count == 0 ? null : coming[0].DueDate, sentBefore.TryGetValue((g.Key, DueSoonReminder), out var ds) ? ds : null,
                sentBefore.TryGetValue((g.Key, OverdueReminder), out var od) ? od : null);
            if (kind is null) continue;
            if (string.IsNullOrWhiteSpace(l.Email) || legal.Contains(g.Key))
            {
                skipped++;
                continue;
            }
            var weekStart = clock.UtcNow.AddDays(-7);
            var contacts = await db.Set<ColCollectionContact>().AsNoTracking()
                .CountAsync(x => x.ClientId == l.ClientId && x.ContactAt >= weekStart && x.ChannelCode != "LETTER", ct);
            if (contacts >= maxWeek)
            {
                skipped++;
                continue;
            }
            var shown = kind == OverdueReminder ? late : coming.Where(i => i.DueDate == coming[0].DueDate).ToList();
            var (subject, english, arabic) = ReminderText(kind, l.ClientName, l.LoanNumber, shown.Sum(i => LndEod.Owed(i)), coming.Count == 0 ? null : coming[0].DueDate);
            var (status, _) = await email.SendAsync(l.Email!.Trim(), subject, english, arabic, ct);
            if (status == "NOT_CONFIGURED") return (sent, skipped, failed, "No mail server is set up in the Communication Center: no reminders were sent.");
            if (status != "SENT")
            {
                failed++;
                continue;
            }
            db.Set<ColCollectionContact>().Add(new ColCollectionContact
            {
                LoanId = l.LoanId, ClientId = l.ClientId, ChannelCode = "EMAIL", OutcomeCode = "SENT", Note = $"Subject: {subject}", ContactAt = clock.UtcNow,
                ReminderCode = kind,
            });
            await db.SaveChangesAsync(ct);
            sent++;
        }
        return (sent, skipped, failed, null);
    }

    // ---------------------------------------------------------------- dashboard

    public async Task<ColDashboardDto> DashboardAsync(CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        await RefreshPromisesAsync(null, today, ct);
        var rows = (await RowsAsync(today, ct)).Where(r => r.DueInDays is null).ToList();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var promises = await db.Set<ColPromiseToPay>().AsNoTracking().Where(x => x.MadeDate >= monthStart).ToListAsync(ct);
        var cases = await db.Set<ColCollectionCase>().AsNoTracking().Where(x => x.CollectorUserName != null).ToListAsync(ct);
        var byLoan = cases.ToDictionary(x => x.LoanId, x => x.CollectorUserName!);
        var caseLoans = byLoan.Keys.ToList();
        var paid = await db.Set<LndLoanEvent>().AsNoTracking()
            .Where(x => caseLoans.Contains(x.LoanId) && PaymentEvents.Contains(x.EventCode) && x.EventDate >= monthStart)
            .Select(x => new { x.LoanId, x.EventAmount, x.GlTranSetId }).ToListAsync(ct);
        var reversed = await ReversedAsync(paid.Select(x => x.GlTranSetId), ct);
        var names = (await users.ActiveUsersAsync(ct)).ToDictionary(u => u.UserName, u => u.FullName ?? u.UserName, StringComparer.OrdinalIgnoreCase);

        var stats = rows.GroupBy(r => r.Collector ?? "").Select(g =>
        {
            var who = g.Key.Length == 0 ? null : g.Key;
            var theirs = byLoan.Where(kv => string.Equals(kv.Value, who, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToHashSet();
            return new ColCollectorStatDto(who, who is null ? "Not assigned" : names.GetValueOrDefault(who, who), g.Count(), g.Sum(r => r.OverdueAmount),
                who is null ? 0 : paid.Where(p => theirs.Contains(p.LoanId) && (p.GlTranSetId is null || !reversed.Contains(p.GlTranSetId))).Sum(p => p.EventAmount),
                promises.Count(p => p.StatusCode == "KEPT" && theirs.Contains(p.LoanId)), promises.Count(p => p.StatusCode == "BROKEN" && theirs.Contains(p.LoanId)));
        }).OrderBy(s => s.Collector is null ? 1 : 0).ThenBy(s => s.Name).ToList();
        return new ColDashboardDto(today, BucketCounts(rows), promises.Count, promises.Count(p => p.StatusCode == "KEPT"),
            promises.Count(p => p.StatusCode == "BROKEN"), promises.Count(p => p.StatusCode == "OPEN"), stats);
    }

    // ---------------------------------------------------------------- who

    internal async Task<IReadOnlyList<ColCollectorDto>> CollectorsAsync(CancellationToken ct)
    {
        var list = (await users.UsersWithPermissionAsync(Permissions.Collection.Work, ct))
            .Concat(await users.UsersWithPermissionAsync(Permissions.Collection.Assign, ct));
        return [.. list.GroupBy(u => u.UserName, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .Select(u => new ColCollectorDto(u.UserName, u.FullName ?? u.UserName)).OrderBy(u => u.Name)];
    }

    internal Task<bool> CanAssignAsync(CancellationToken ct) => users.HasPermissionAsync(User, Permissions.Collection.Assign, ct);

    internal Task<bool> CanWorkAsync(CancellationToken ct) => users.HasPermissionAsync(User, Permissions.Collection.Work, ct);
}
