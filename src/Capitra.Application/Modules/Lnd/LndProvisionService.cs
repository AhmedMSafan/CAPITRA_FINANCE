using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Adm.Calendar;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Eod;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;
using P = Capitra.Application.Modules.Lnd.LndParameterCatalog.Codes;
using St = Capitra.Application.Modules.Lnd.LndLoanService.Statuses;

namespace Capitra.Application.Modules.Lnd;

public sealed record LndProvisionRunDto(long RunId, DateOnly RunDate, bool IsMonthEnd, int LoansCount, decimal ProvisionAmount, decimal ChargedAmount,
    decimal ReleasedAmount, bool IsGlPosted, string? GlTranSetIds, string RunBy, DateTime RunAt);

public sealed record LndProvisionBucketDto(int BucketNo, string DaysLabel, decimal RatePct, int Count, decimal BaseAmount, decimal ProvisionAmount);

public sealed record LndProvisionStageDto(int StageNo, string DaysLabel, int Count, decimal BaseAmount, decimal ProvisionAmount);

/// <summary>A finance in a run; OldestDueDate is the due date of its oldest instalment not paid in full on the run date (run date − days late).</summary>
public sealed record LndProvisionRowDto(long LoanId, string LoanNumber, string ClientName, int DaysLate, DateOnly? OldestDueDate, int StageNo, int BucketNo,
    decimal RatePct, decimal BaseAmount, decimal RequiredAmount, decimal PreviousAmount, decimal ChangeAmount);

public sealed record LndWrittenOffRowDto(long LoanId, string LoanNumber, string ClientName, DateOnly? WriteOffDate, decimal TotalAmount,
    decimal PrincipalAmount, decimal ProvisionUsedAmount, string? BoardResolutionNo, DateOnly? BoardResolutionDate, decimal RecoveredAmount, string Reason,
    string RequestedBy, string? DecidedBy);

/// <summary>A finance's provision in one run.</summary>
public sealed record LndLoanProvisionRowDto(DateOnly RunDate, bool IsMonthEnd, int DaysLate, int StageNo, int BucketNo, decimal RatePct, decimal BaseAmount,
    decimal RequiredAmount, decimal ChangeAmount);

/// <summary>A finance's provision (23 Dec 2026): what is booked now, and its runs, newest first.</summary>
public sealed record LndLoanProvisionDto(decimal ProvisionAmount, LndLoanProvisionRowDto? Last, IReadOnlyList<LndLoanProvisionRowDto> History);

/// <summary>The Provisions page: the run shown (the last one by default), its totals by bucket and stage, its finances, the runs, and the written-off finances.</summary>
public sealed record LndProvisionPageDto(LndProvisionRunDto? Run, IReadOnlyList<LndProvisionBucketDto> Buckets, IReadOnlyList<LndProvisionStageDto> Stages,
    IReadOnlyList<LndProvisionRowDto> Rows, IReadOnlyList<LndProvisionRunDto> Runs, IReadOnlyList<LndWrittenOffRowDto> WrittenOff, bool PostsToGl,
    DateOnly Today, string? CannotRunReason);

/// <summary>
/// Provisioning (Ahmed, 22 Dec 2026, close to ECL without PD × LGD yet). At month-end End of Day (job LND_PROVISIONS), or on demand from the
/// Provisions page, each active finance gets its stage (CF parameters Stage 2 after, Stage 3 after) and its bucket (the bucket ends) from its
/// days late, and its provision: the bucket's rate × the principal still owed with the interest and late fees taken to income and not paid
/// (what is in suspense is not income, so it needs none). A finance no longer active has none. Only the change since the last run posts, by the
/// product's rule LND_PROVISION (PROVISION_CHARGED: Dr provision expense / Cr provision for doubtful finances; PROVISION_RELEASED the other way),
/// when LND.PROVISION_POST is on; off, it is worked out and shown for the accountants to book. A write-off uses the finance's provision.
/// </summary>
public sealed class LndProvisionService(ICapitraDbContext db, ICurrentUser currentUser, ILndParameters parameters, BusinessDay businessDay,
    AdmProductEventRuleService rules, ProductActionPosting posting)
{
    public const string RuleCode = "LND_PROVISION";
    public static readonly IReadOnlyList<string> AmountCodes = ["PROVISION_CHARGED", "PROVISION_RELEASED"];
    private const string Cf = LndParameterCatalog.ConsumerFinance;

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private static string N(decimal v) => v.ToString("#,0.00", CultureInfo.InvariantCulture);

    /// <summary>The provision base: principal still owed, and the interest and late fees taken to income and not paid.</summary>
    public static decimal BaseOf(LndLoan loan, IReadOnlyList<LndInstallment> schedule)
    {
        var live = schedule.Where(i => i.StatusCode != LndEod.Rescheduled).ToList();
        var principal = live.Sum(i => i.PrincipalDueAmount - i.PrincipalPaidAmount);
        var interest = Math.Max(0, LndEod.UnpaidAccrued(live) - Math.Max(0, loan.InterestSuspenseAmount));
        var fees = Math.Max(0, LndEod.UnpaidLateFee(live) - Math.Max(0, loan.LateFeeSuspenseAmount));
        return Math.Max(0, principal + interest + fees);
    }

    /// <summary>The bucket (1 to 5) from the bucket ends.</summary>
    public static int BucketOf(int daysLate, IReadOnlyList<int> ends)
    {
        for (var i = 0; i < ends.Count; i++)
            if (daysLate <= ends[i]) return i + 1;
        return ends.Count + 1;
    }

    public static int StageOf(int daysLate, int stage2After, int stage3After) => daysLate > stage3After ? 3 : daysLate > stage2After ? 2 : 1;

    private sealed record Setup(IReadOnlyList<int> Ends, IReadOnlyList<decimal> Rates, int Stage2, int Stage3, bool Post);

    private async Task<Setup> SetupAsync(DateOnly day, CancellationToken ct)
    {
        var ends = new List<int>();
        foreach (var code in new[] { P.Bucket1MaxDays, P.Bucket2MaxDays, P.Bucket3MaxDays, P.Bucket4MaxDays })
            ends.Add((int)(await parameters.NumberAsync(code, Cf, day, ct) ?? throw new BusinessRuleException($"Set {code} in Consumer Finance Parameters › Provisions first.")));
        for (var i = 1; i < ends.Count; i++)
            if (ends[i] <= ends[i - 1]) throw new BusinessRuleException("The bucket ends must grow from bucket 1 to bucket 4 (Consumer Finance Parameters › Provisions).");
        var rates = new List<decimal>();
        foreach (var code in new[] { P.Provision1Pct, P.Provision2Pct, P.Provision3Pct, P.Provision4Pct, P.Provision5Pct })
            rates.Add(await parameters.NumberAsync(code, Cf, day, ct) ?? throw new BusinessRuleException($"Set {code} in Consumer Finance Parameters › Provisions first."));
        // a stage starts where its bucket starts: stage 2 after the end of the bucket before it (Ahmed, 23 Dec 2026)
        var b2 = (int)(await parameters.NumberAsync(P.Stage2FromBucket, Cf, day, ct) ?? 2);
        var b3 = (int)(await parameters.NumberAsync(P.Stage3FromBucket, Cf, day, ct) ?? 3);
        if (b2 is < 2 or > 5 || b3 is < 2 or > 5 || b3 <= b2)
            throw new BusinessRuleException("Stage 3 must start at a later bucket than stage 2, both from bucket 2 to 5 (Consumer Finance Parameters › Provisions).");
        var s2 = ends[b2 - 2];
        var s3 = ends[b3 - 2];
        return new(ends, rates, s2, s3, await parameters.ValueAsync(P.ProvisionPost, Cf, day, ct) == "true");
    }

    // ================================================================ running

    /// <summary>End of Day: the run of the month's last day, once the days of the night reach it. Returns null when it is not month-end.</summary>
    public async Task<LndProvisionRunDto?> MonthEndAsync(EodJobContext context, CancellationToken ct)
    {
        var day = context.BusinessDate;
        var monthEnd = new DateOnly(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month));
        if (context.AccrueToDate < monthEnd) return null;
        if (await db.Set<LndProvisionRun>().AnyAsync(x => x.RunDate == monthEnd, ct)) return null;
        return await RunAsync(monthEnd, true, "SYSTEM", ct);
    }

    /// <summary>On demand from the Provisions page, for today's business date.</summary>
    public async Task<LndProvisionRunDto> RunNowAsync(CancellationToken ct)
    {
        var day = await businessDay.TodayAsync(ct);
        if (await db.Set<LndProvisionRun>().AnyAsync(x => x.RunDate == day, ct))
            throw new BusinessRuleException($"Provisioning already ran for {day:dd MMM yyyy}.");
        return await RunAsync(day, false, User, ct);
    }

    private async Task<LndProvisionRunDto> RunAsync(DateOnly day, bool monthEnd, string by, CancellationToken ct)
    {
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        var setup = await SetupAsync(day, ct);
        var loans = await db.Set<LndLoan>().Where(l => l.StatusCode == St.Active || l.ProvisionAmount != 0).OrderBy(l => l.LoanId).ToListAsync(ct);
        var ids = loans.Select(l => l.LoanId).ToList();
        var schedules = (await db.Set<LndInstallment>().AsNoTracking().Where(x => ids.Contains(x.LoanId)).ToListAsync(ct)).ToLookup(x => x.LoanId);

        var run = new LndProvisionRun { RunDate = day, IsMonthEnd = monthEnd, CreatedBy = by };
        db.Add(run);
        await db.SaveChangesAsync(ct);
        var rows = new List<(LndLoan Loan, LndProvision Row)>();
        foreach (var loan in loans)
        {
            var active = loan.StatusCode == St.Active;
            // days late worked out from the schedule on the run date, not taken from the last End of Day (Ahmed, 23 Dec 2026)
            var days = active ? LndEod.DaysLate(schedules[loan.LoanId].Where(i => i.StatusCode != LndEod.Rescheduled), day) : 0;
            var bucket = BucketOf(days, setup.Ends);
            var rate = active ? setup.Rates[bucket - 1] : 0;
            var baseAmount = active ? BaseOf(loan, [.. schedules[loan.LoanId]]) : 0;
            var required = Money.Round(baseAmount * rate / 100m);
            var row = new LndProvision
            {
                ProvisionRunId = run.ProvisionRunId, LoanId = loan.LoanId, DaysLate = days, StageNo = StageOf(days, setup.Stage2, setup.Stage3),
                BucketNo = bucket, RatePct = rate, BaseAmount = baseAmount, RequiredAmount = required, PreviousAmount = loan.ProvisionAmount,
                ChangeAmount = required - loan.ProvisionAmount, CreatedBy = by,
            };
            rows.Add((loan, row));
        }

        // GL: the change, one entry per product
        var gl = new List<string>();
        if (setup.Post)
        {
            var productIds = rows.Select(x => x.Loan.ProductId).Distinct().ToList();
            var products = await db.Set<AdmProduct>().AsNoTracking().Where(p => productIds.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId, ct);
            foreach (var g in rows.GroupBy(x => x.Loan.ProductId).OrderBy(x => products[x.Key].ProductCode))
            {
                var charged = g.Where(x => x.Row.ChangeAmount > 0).Sum(x => x.Row.ChangeAmount);
                var released = g.Where(x => x.Row.ChangeAmount < 0).Sum(x => -x.Row.ChangeAmount);
                if (charged == 0 && released == 0) continue;
                var product = products[g.Key];
                var plan = await rules.PlanByCodeAsync(product.ProductCode, RuleCode, day, ct)
                    ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {RuleCode}. Run setup-provision-gl.sql, or add the rule in Admin › "
                        + "Product Event Rules: PROVISION_CHARGED Dr provision expense / Cr provision for doubtful finances, PROVISION_RELEASED the other way. "
                        + "Or switch off \"Post the provision to GL\".");
                var amounts = new Dictionary<string, decimal> { ["PROVISION_CHARGED"] = charged, ["PROVISION_RELEASED"] = released };
                var lines = LndGl.Lines(plan, amounts, AmountCodes, "provisioning");
                var doc = new ProductActionDocument("LND_PROVISION", run.ProvisionRunId.ToString(CultureInfo.InvariantCulture),
                    $"PRV-{day:yyyyMMdd}-{product.ProductCode}", day, g.First().Loan.CurrencyCode,
                    $"Provision {day:dd MMM yyyy}, product {product.ProductCode}: more {N(charged)}, released {N(released)}");
                try
                {
                    gl.Add(await posting.PostLinesAsync(plan, lines, LndProductTerms.TranSetCodeOf(product), "Provision for doubtful finances", "3100",
                        product.BusinessLineCode, doc, ct));
                }
                catch (ApexProcessException ex)
                {
                    throw new BusinessRuleException($"GL posting of the provision of product {product.ProductCode} failed, nothing was saved: {GlPostingApi.CleanMessage(ex.Message)}");
                }
            }
        }

        foreach (var (loan, row) in rows)
        {
            db.Add(row);
            loan.ProvisionAmount = row.RequiredAmount;
        }
        run.LoansCount = rows.Count(x => x.Loan.StatusCode == St.Active);
        run.ProvisionAmount = rows.Sum(x => x.Row.RequiredAmount);
        run.ChargedAmount = rows.Where(x => x.Row.ChangeAmount > 0).Sum(x => x.Row.ChangeAmount);
        run.ReleasedAmount = rows.Where(x => x.Row.ChangeAmount < 0).Sum(x => -x.Row.ChangeAmount);
        run.IsGlPosted = setup.Post && gl.Count > 0;
        var joined = string.Join(", ", gl);
        run.GlTranSetIds = gl.Count == 0 ? null : joined.Length > 500 ? joined[..500] : joined;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToDto(run);
    }

    /// <summary>
    /// At write-off (23 Dec 2026): the finance's provision is set to exactly what is written off with it (principal, interest and late fees
    /// taken to income), the difference posted by LND_PROVISION (more, or released) when LND.PROVISION_POST is on, so the write-off then uses the
    /// whole provision and the provision account ends at zero for the finance. Returns the change and its GL reference.
    /// </summary>
    public async Task<(decimal Change, string? GlTranSetId)> TrueUpAsync(LndLoan loan, AdmProduct product, decimal writtenOff, DateOnly day, string reference,
        CancellationToken ct)
    {
        var change = Money.Round(writtenOff - loan.ProvisionAmount);
        if (change == 0 || await parameters.ValueAsync(P.ProvisionPost, Cf, day, ct) != "true") return (change, null);
        var plan = await rules.PlanByCodeAsync(product.ProductCode, RuleCode, day, ct)
            ?? throw new BusinessRuleException($"Product {product.ProductCode} has no active rule {RuleCode}: the provision cannot be set to the amount written off. "
                + "Run setup-provision-gl.sql, or switch off \"Post the provision to GL\".");
        var amounts = new Dictionary<string, decimal> { ["PROVISION_CHARGED"] = Math.Max(0, change), ["PROVISION_RELEASED"] = Math.Max(0, -change) };
        var lines = LndGl.Lines(plan, amounts, AmountCodes, "the provision at write-off");
        var doc = new ProductActionDocument("LND_PROVISION", loan.LoanId.ToString(CultureInfo.InvariantCulture), reference, day, loan.CurrencyCode,
            $"Provision of {loan.LoanNumber} set to the amount written off: {(change > 0 ? "more" : "released")} {N(Math.Abs(change))}");
        try
        {
            return (change, await posting.PostLinesAsync(plan, lines, LndProductTerms.TranSetCodeOf(product), "Provision for doubtful finances", "3100",
                product.BusinessLineCode, doc, ct));
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting of the provision at write-off failed, nothing was written off: {GlPostingApi.CleanMessage(ex.Message)}");
        }
    }

    private static LndProvisionRunDto ToDto(LndProvisionRun r) => new(r.ProvisionRunId, r.RunDate, r.IsMonthEnd, r.LoansCount, r.ProvisionAmount,
        r.ChargedAmount, r.ReleasedAmount, r.IsGlPosted, r.GlTranSetIds, r.CreatedBy, r.CreatedAt);

    // ================================================================ the page

    public async Task<LndProvisionPageDto> PageAsync(long? runId, CancellationToken ct)
    {
        var today = await businessDay.TodayAsync(ct);
        var runs = await db.Set<LndProvisionRun>().AsNoTracking().OrderByDescending(x => x.RunDate).Take(60).ToListAsync(ct);
        var run = runId is { } id ? runs.FirstOrDefault(x => x.ProvisionRunId == id) ?? await db.Set<LndProvisionRun>().AsNoTracking().FirstOrDefaultAsync(x => x.ProvisionRunId == id, ct)
            : runs.FirstOrDefault();
        var rows = new List<LndProvisionRowDto>();
        var buckets = new List<LndProvisionBucketDto>();
        var stages = new List<LndProvisionStageDto>();
        if (run is not null)
        {
            var data = await (from p in db.Set<LndProvision>().AsNoTracking()
                              join l in db.Set<LndLoan>().AsNoTracking() on p.LoanId equals l.LoanId
                              join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                              where p.ProvisionRunId == run.ProvisionRunId
                              orderby p.BucketNo descending, p.DaysLate descending, l.LoanNumber
                              select new LndProvisionRowDto(l.LoanId, l.LoanNumber, c.ClientName, p.DaysLate, null, p.StageNo, p.BucketNo, p.RatePct, p.BaseAmount,
                                  p.RequiredAmount, p.PreviousAmount, p.ChangeAmount)).ToListAsync(ct);
            var runDate = run.RunDate;
            rows = [.. data.Select(x => x with { OldestDueDate = x.DaysLate > 0 ? runDate.AddDays(-x.DaysLate) : null })];
            Setup? setup = null;
            try { setup = await SetupAsync(run.RunDate, ct); } catch (BusinessRuleException) { setup = null; }
            var ends = setup?.Ends ?? [30, 90, 120, 180];
            for (var b = 1; b <= 5; b++)
            {
                var label = b == 1 ? $"0–{ends[0]}" : b == 5 ? $"{ends[3]}+" : $"{ends[b - 2] + 1}–{ends[b - 1]}";
                var inB = rows.Where(x => x.BucketNo == b && x.BaseAmount > 0).ToList();
                buckets.Add(new(b, label, inB.FirstOrDefault()?.RatePct ?? setup?.Rates[b - 1] ?? 0, inB.Count, inB.Sum(x => x.BaseAmount), inB.Sum(x => x.RequiredAmount)));
            }
            var s2 = setup?.Stage2 ?? 30;
            var s3 = setup?.Stage3 ?? 90;
            for (var s = 1; s <= 3; s++)
            {
                var label = s == 1 ? $"0–{s2}" : s == 2 ? $"{s2 + 1}–{s3}" : $"{s3 + 1}+";
                var inS = rows.Where(x => x.StageNo == s && x.BaseAmount > 0).ToList();
                stages.Add(new(s, label, inS.Count, inS.Sum(x => x.BaseAmount), inS.Sum(x => x.RequiredAmount)));
            }
        }
        var post = await parameters.ValueAsync(P.ProvisionPost, Cf, today, ct) == "true";
        var cannot = await db.Set<LndProvisionRun>().AnyAsync(x => x.RunDate == today, ct) ? $"Provisioning already ran for {today:dd MMM yyyy}." : null;
        return new(run is null ? null : ToDto(run), buckets, stages, rows, [.. runs.Select(ToDto)], await WrittenOffAsync(ct), post, today, cannot);
    }

    /// <summary>A finance's provision, for its page: booked now, and each run that included it.</summary>
    public async Task<LndLoanProvisionDto> LoanAsync(long loanId, CancellationToken ct)
    {
        var booked = await db.Set<LndLoan>().AsNoTracking().Where(l => l.LoanId == loanId).Select(l => (decimal?)l.ProvisionAmount).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Finance {loanId} was not found.");
        var history = await (from p in db.Set<LndProvision>().AsNoTracking()
                             join r in db.Set<LndProvisionRun>().AsNoTracking() on p.ProvisionRunId equals r.ProvisionRunId
                             where p.LoanId == loanId
                             orderby r.RunDate descending
                             select new LndLoanProvisionRowDto(r.RunDate, r.IsMonthEnd, p.DaysLate, p.StageNo, p.BucketNo, p.RatePct, p.BaseAmount, p.RequiredAmount,
                                 p.ChangeAmount)).Take(120).ToListAsync(ct);
        return new(booked, history.FirstOrDefault(), history);
    }

    /// <summary>The written-off finances (FRA Decree 137/2025: the statement of written-off debts for the auditor), with what was recovered since.</summary>
    private async Task<List<LndWrittenOffRowDto>> WrittenOffAsync(CancellationToken ct)
    {
        var list = await (from w in db.Set<LndWriteOff>().AsNoTracking()
                          join l in db.Set<LndLoan>().AsNoTracking() on w.LoanId equals l.LoanId
                          join c in db.Set<CrmClient>().AsNoTracking() on l.ClientId equals c.ClientId
                          where w.StatusCode == LndWriteOffService.Statuses.Approved
                          orderby w.WriteOffDate descending
                          select new { w, l.LoanNumber, c.ClientName }).ToListAsync(ct);
        var ids = list.Select(x => x.w.LoanId).ToList();
        var recovered = (await db.Set<LndLoanEvent>().AsNoTracking().Where(e => ids.Contains(e.LoanId) && (e.EventCode == "RECOVERY" || e.EventCode == "RECOVERY_REVERSED"))
                .Select(e => new { e.LoanId, e.EventCode, e.EventAmount }).ToListAsync(ct))
            .GroupBy(e => e.LoanId).ToDictionary(g => g.Key, g => g.Sum(e => e.EventCode == "RECOVERY" ? e.EventAmount : -e.EventAmount));
        return [.. list.Select(x => new LndWrittenOffRowDto(x.w.LoanId, x.LoanNumber, x.ClientName, x.w.WriteOffDate, x.w.TotalAmount, x.w.PrincipalAmount,
            x.w.ProvisionAmount, x.w.BoardResolutionNo, x.w.BoardResolutionDate, recovered.GetValueOrDefault(x.w.LoanId), x.w.Reason, x.w.RequestedBy, x.w.DecidedBy))];
    }
}

/// <summary>End of Day job LND_PROVISIONS (22 Dec 2026): the month-end provisioning, once the night reaches the month's last day.</summary>
public sealed class LndProvisionsEodJob(LndProvisionService provisions) : IEodJob
{
    public string JobCode => "LND_PROVISIONS";
    public string ModuleCode => "LND";
    public string NameEn => "Consumer Finance: month-end provisions";
    public string NameAr => "التمويل الاستهلاكي: مخصصات نهاية الشهر";
    public string DescriptionEn => "On the month's last day: each active finance gets its stage and bucket from its days late and its provision (the bucket's rate × principal "
        + "and unpaid income taken); the change since the last run posts by rule LND_PROVISION when \"Post the provision to GL\" is on. Other days it does nothing.";
    public string DescriptionAr => "في آخر يوم من الشهر: يحسب مخصص كل تمويل نشط حسب أيام التأخير ويقيد الفرق.";
    public IReadOnlyList<EodParameterDefinition> Parameters => [];

    public async Task<EodJobOutcome> RunAsync(EodJobContext context, CancellationToken cancellationToken)
    {
        var run = await provisions.MonthEndAsync(context, cancellationToken);
        return run is null ? new EodJobOutcome(0, "Not month-end: nothing to do.")
            : new EodJobOutcome(run.LoansCount, string.Create(CultureInfo.InvariantCulture,
                $"{run.LoansCount} finance(s); provision {run.ProvisionAmount:#,0.00} (more {run.ChargedAmount:#,0.00}, released {run.ReleasedAmount:#,0.00}){(run.IsGlPosted ? "; posted." : "; not posted.")}"));
    }
}
