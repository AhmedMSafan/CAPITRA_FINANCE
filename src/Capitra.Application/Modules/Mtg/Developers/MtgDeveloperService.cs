using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using System.Globalization;
using Capitra.Application.Modules.Adm.Settings;
using Capitra.Application.Modules.Crm;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Chq;
using Capitra.Domain.Modules.Mtg;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>A developer on the Real Estate Developers list.</summary>
public sealed record MtgDeveloperRowDto(long DeveloperId, string DeveloperCode, string Name, string? NameAr, string? RiskLevel, int Projects, int Portfolios,
    decimal? Limit, decimal Used, decimal? Left, bool IsPending, bool IsActive, long? ClientId = null);

/// <summary>The developer's limit: the limit, what is counted against it, what is left and the change waiting for approval.</summary>
public sealed record MtgDeveloperLimitDto(decimal? Limit, string Basis, string BasisName, decimal PaidOutstanding, decimal PaidTotal, decimal ApprovedNotPaid, decimal Used,
    decimal? Left, decimal? PendingLimit, string? PendingReason, string? PendingBy, DateTime? PendingAt);

/// <summary>A purchased portfolio of the developer (a tranche of one of its projects).</summary>
public sealed record MtgDeveloperPortfolioDto(long PortfolioId, string PortfolioNo, string Project, string Status, string StatusCode, decimal Amount, DateOnly? PaidOn,
    decimal Outstanding, bool WorkflowStarted = false);

public sealed record MtgDeveloperProjectDto(long ProjectId, string ProjectCode, string Name, string? Location, string? Status, bool IsActive,
    string? NameEn = null, string? NameAr = null);

public sealed record MtgDeveloperSignatoryDto(long SignatoryId, string Name, string? NationalId, string? JobTitle, DateOnly? ValidFrom, DateOnly? ValidTo, bool IsActive);

public sealed record MtgDeveloperDto(long DeveloperId, string DeveloperCode, string LegalNameAr, string? LegalNameEn, string? CommercialRegNo, string? TaxRegNo,
    DateOnly? IncorporationDate, string? AddressText, string? PhoneNo, string? EmailAddress, string? RiskLevelCode, bool IsActive, MtgDeveloperLimitDto Limit,
    IReadOnlyList<MtgDeveloperProjectDto> Projects, IReadOnlyList<MtgDeveloperPortfolioDto> Portfolios, IReadOnlyList<MtgDeveloperSignatoryDto> Signatories,
    IReadOnlyList<CrmOptionDto> RiskLevels, bool CanRecall, long? ClientId = null);

public sealed record MtgDeveloperSaveDto(string DeveloperCode, string LegalNameAr, string? LegalNameEn, string? CommercialRegNo, string? TaxRegNo, DateOnly? IncorporationDate,
    string? AddressText, string? PhoneNo, string? EmailAddress, string? RiskLevelCode, bool IsActive);

public sealed record MtgDeveloperLimitRequestDto(decimal Amount, string Reason);

/// <summary>
/// A portfolio against its developer's limit. State: OK (within), NO_LIMIT (none set), OVER (not asked yet), PENDING (waits in the Inbox),
/// APPROVED (an admin approved the excess) or REJECTED.
/// </summary>
public sealed record MtgPortfolioLimitDto(long DeveloperId, string DeveloperName, decimal? Limit, string BasisName, decimal Used, decimal ThisPortfolio, decimal? LeftAfter,
    decimal Over, string State, string? DecidedBy, DateTime? DecidedAt);

/// <summary>
/// Developers are made from CRM (31 Dec 2026, MtgDeveloperLink): a customer's Real Estate Developer role, once active, makes its developer.
/// Purchased Portfolio › Real Estate Developers in CAPITRA's own screens (Ahmed, 31 Dec 2026): the developer's details, projects, portfolios
/// and signatories, and its limit (FRD Portfolio acquisition 2 and 3). A new limit waits for approval in the Inbox (MPP_DEVELOPER_LIMIT, any
/// admin, not the one who asked). What counts against the limit is a setting (Purchased Portfolio Settings, MPP.DEVELOPER_LIMIT_BASIS):
/// the current outstanding (what is still due on the paid portfolios, plus the approved ones not paid yet), or the total purchased amount.
/// </summary>
public sealed class MtgDeveloperService(ICapitraDbContext db, IClock clock, ICurrentUser currentUser, IModuleSettings settings, IServiceProvider services)
{
    public const string LimitApproval = "MPP_DEVELOPER_LIMIT";

    /// <summary>A portfolio over the developer's limit, accepted by the board only after an admin approves it (31 Dec 2026).</summary>
    public const string ExcessApproval = "MPP_LIMIT_EXCESS";

    /// <summary>Approved and not paid yet: accepted by the board (the workflow) or approved through the approval steps.</summary>
    private static readonly string[] ApprovedStatuses = ["BOARD_REVIEW_ACCEPTED", "APPROVED"];

    private string User => currentUser.UserName ?? currentUser.UserId ?? "SYSTEM";

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public async Task<IReadOnlyList<MtgDeveloperRowDto>> ListAsync(CancellationToken ct)
    {
        var devs = await db.Set<MtgDeveloper>().AsNoTracking().OrderBy(x => x.DeveloperCode).ToListAsync(ct);
        var risks = await db.Set<AdmLkpRiskLevel>().AsNoTracking().ToDictionaryAsync(x => x.RiskLevelCode, x => x.RiskLevelNameEn, ct);
        var projects = await db.Set<MtgProject>().AsNoTracking().GroupBy(x => x.DeveloperId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var portfolios = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().GroupBy(x => x.DeveloperId).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var basis = await BasisAsync(ct);
        var used = await UsedByDeveloperAsync(null, null, ct);
        return [.. devs.Select(d =>
        {
            var u = used.GetValueOrDefault(d.DeveloperId) ?? NoUse;
            var usedAmount = basis == "TOTAL" ? u.PaidTotal + u.ApprovedNotPaid : u.PaidOutstanding + u.ApprovedNotPaid;
            return new MtgDeveloperRowDto(d.DeveloperId, d.DeveloperCode, d.LegalNameEn ?? d.LegalNameAr, d.LegalNameAr,
                d.RiskLevelCode is null ? null : risks.GetValueOrDefault(d.RiskLevelCode, d.RiskLevelCode), projects.GetValueOrDefault(d.DeveloperId),
                portfolios.GetValueOrDefault(d.DeveloperId), d.LimitAmount, usedAmount, d.LimitAmount - usedAmount, d.PendingLimitAmount is not null, d.IsActive, d.ClientId);
        })];
    }

    /// <summary>The developer of a CRM customer (Customer 360 › Real Estate Developer, 1 Jan 2027); null when the role has not made one yet.</summary>
    public async Task<MtgDeveloperDto?> ByClientAsync(long clientId, CancellationToken ct)
    {
        var id = await db.Set<MtgDeveloper>().Where(x => x.ClientId == clientId).Select(x => (long?)x.DeveloperId).FirstOrDefaultAsync(ct);
        return id is null ? null : await GetAsync(id.Value, ct);
    }

    public async Task<MtgDeveloperDto> GetAsync(long developerId, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().AsNoTracking().SingleOrDefaultAsync(x => x.DeveloperId == developerId, ct)
            ?? throw new NotFoundException($"Developer {developerId} was not found.");
        var projects = await db.Set<MtgProject>().AsNoTracking().Where(x => x.DeveloperId == developerId).OrderBy(x => x.ProjectCode).ToListAsync(ct);
        var names = projects.ToDictionary(x => x.ProjectId, x => x.ProjectNameEn ?? x.ProjectNameAr);
        var statuses = await db.Set<MtgLkpPortfolioStatus>().AsNoTracking().ToDictionaryAsync(x => x.StatusCode, x => x.StatusNameEn, ct);
        var portfolios = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.DeveloperId == developerId).OrderByDescending(x => x.PortfolioId).ToListAsync(ct);
        var paid = await PaidAsync(portfolios.Select(x => x.PortfolioId).ToList(), ct);
        var signatories = await db.Set<MtgDeveloperSignatory>().AsNoTracking().Where(x => x.DeveloperId == developerId).OrderBy(x => x.SignatoryName)
            .Select(x => new MtgDeveloperSignatoryDto(x.SignatoryId, x.SignatoryName, x.NationalId, x.JobTitle, x.ValidFromDate, x.ValidToDate, x.IsActive)).ToListAsync(ct);
        var risks = await db.Set<AdmLkpRiskLevel>().AsNoTracking().OrderBy(x => x.SortOrder).Select(x => new CrmOptionDto(x.RiskLevelCode, x.RiskLevelNameEn)).ToListAsync(ct);
        var canRecall = d.PendingLimitAmount is not null && string.Equals(d.PendingLimitBy, User, StringComparison.OrdinalIgnoreCase);
        return new(d.DeveloperId, d.DeveloperCode, d.LegalNameAr, d.LegalNameEn, d.CommercialRegNo, d.TaxRegNo, d.IncorporationDate, d.AddressText, d.PhoneNo,
            d.EmailAddress, d.RiskLevelCode, d.IsActive, await LimitAsync(d, null, ct),
            [.. projects.Select(x => new MtgDeveloperProjectDto(x.ProjectId, x.ProjectCode, x.ProjectNameEn ?? x.ProjectNameAr, x.LocationText, x.ProjectStatus, x.IsActive,
                x.ProjectNameEn, x.ProjectNameAr))],
            [.. portfolios.Select(x =>
            {
                var p = paid.GetValueOrDefault(x.PortfolioId);
                return new MtgDeveloperPortfolioDto(x.PortfolioId, x.PortfolioNo, names.GetValueOrDefault(x.ProjectId, ""), statuses.GetValueOrDefault(x.PortfolioStatusCode, x.PortfolioStatusCode),
                    x.PortfolioStatusCode, p?.Total ?? x.ProposedPurchaseValue, p?.PaidOn, p?.Outstanding ?? 0, x.WorkflowInstanceId is not null);
            })],
            signatories, risks, canRecall, d.ClientId);
    }

    /// <summary>
    /// The details of a developer changed. A developer is made from CRM (31 Dec 2026): one linked to its CRM customer takes its details and
    /// its active state from there, and only its risk level is changed here.
    /// </summary>
    public async Task<long> SaveAsync(long developerId, MtgDeveloperSaveDto dto, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().SingleOrDefaultAsync(x => x.DeveloperId == developerId, ct)
            ?? throw new NotFoundException($"Developer {developerId} was not found.");
        if (d.ClientId is null)
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(dto.DeveloperCode)) errors["developerCode"] = ["Enter the code."];
            if (string.IsNullOrWhiteSpace(dto.LegalNameAr)) errors["legalNameAr"] = ["Enter the Arabic name."];
            var code = (dto.DeveloperCode ?? "").Trim().ToUpperInvariant();
            if (await db.Set<MtgDeveloper>().AnyAsync(x => x.DeveloperCode == code && x.DeveloperId != developerId, ct)) errors["developerCode"] = ["Another developer has this code."];
            if (errors.Count > 0) throw new BusinessValidationException(errors);
            d.DeveloperCode = code;
            d.LegalNameAr = dto.LegalNameAr.Trim();
            d.LegalNameEn = Clean(dto.LegalNameEn);
            d.CommercialRegNo = Clean(dto.CommercialRegNo);
            d.TaxRegNo = Clean(dto.TaxRegNo);
            d.IncorporationDate = dto.IncorporationDate;
            d.AddressText = Clean(dto.AddressText);
            d.PhoneNo = Clean(dto.PhoneNo);
            d.EmailAddress = Clean(dto.EmailAddress);
            d.IsActive = dto.IsActive;
        }
        d.RiskLevelCode = Clean(dto.RiskLevelCode);
        await db.SaveChangesAsync(ct);
        return d.DeveloperId;
    }

    /// <summary>A new limit: it waits for an admin's approval in the Inbox, unless the approval is switched off.</summary>
    public async Task RequestLimitAsync(long developerId, MtgDeveloperLimitRequestDto dto, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().SingleOrDefaultAsync(x => x.DeveloperId == developerId, ct)
            ?? throw new NotFoundException($"Developer {developerId} was not found.");
        if (dto.Amount <= 0) throw new BusinessValidationException(new Dictionary<string, string[]> { ["amount"] = ["Enter the limit."] });
        if (string.IsNullOrWhiteSpace(dto.Reason)) throw new BusinessValidationException(new Dictionary<string, string[]> { ["reason"] = ["Say why."] });
        if (d.PendingLimitAmount is not null) throw new BusinessRuleException("A new limit already waits for approval.");
        await using var tx = db.CurrentTransaction is null ? await db.BeginTransactionAsync(ct) : null;
        d.PendingLimitAmount = dto.Amount;
        d.PendingLimitReason = dto.Reason.Trim();
        d.PendingLimitBy = User;
        d.PendingLimitAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (await Approvals.IsNeededAsync(LimitApproval, ct))
            await Approvals.RequestAsync(new(LimitApproval, d.DeveloperId, d.DeveloperCode, string.Create(CultureInfo.InvariantCulture, $"Limit of {d.LegalNameEn ?? d.LegalNameAr}: {dto.Amount:#,0.00}"), dto.Amount), ct);
        else await DecideAsync(d.DeveloperId, true, ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    /// <summary>The Inbox: the new limit applies (approved) or is dropped (rejected, or recalled by the maker).</summary>
    internal async Task DecideAsync(long developerId, bool approve, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().SingleAsync(x => x.DeveloperId == developerId, ct);
        if (d.PendingLimitAmount is null) throw new BusinessRuleException("No new limit waits for this developer.");
        if (approve) d.LimitAmount = d.PendingLimitAmount;
        d.PendingLimitAmount = null;
        d.PendingLimitReason = null;
        d.PendingLimitBy = null;
        d.PendingLimitAt = null;
        await db.SaveChangesAsync(ct);
    }

    internal async Task<WfeApprovalDetailDto> DescribeAsync(long developerId, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().AsNoTracking().SingleAsync(x => x.DeveloperId == developerId, ct);
        var l = await LimitAsync(d, null, ct);
        return new(
        [
            new("Developer", $"{d.DeveloperCode} · {d.LegalNameEn ?? d.LegalNameAr}"),
            new("Current limit", d.LimitAmount is { } a ? a.ToString("#,0.00", CultureInfo.InvariantCulture) : "None"),
            new("New limit", d.PendingLimitAmount is { } n ? n.ToString("#,0.00", CultureInfo.InvariantCulture) : "—"),
            new("Used now", l.Used.ToString("#,0.00", CultureInfo.InvariantCulture)),
            new("Counted as", l.BasisName),
            new("Why", d.PendingLimitReason ?? "—")
        ], [], "Open the developer", "mtg-developer", new Dictionary<string, string> { ["developerId"] = d.DeveloperId.ToString(CultureInfo.InvariantCulture) });
    }

    /// <summary>
    /// The developer's limit and what is counted against it, leaving out one portfolio (the one being approved, shown apart as "This portfolio").
    /// </summary>
    public async Task<MtgDeveloperLimitDto> LimitAsync(long developerId, long? excludePortfolioId, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().AsNoTracking().SingleAsync(x => x.DeveloperId == developerId, ct);
        return await LimitAsync(d, excludePortfolioId, ct);
    }

    /// <summary>The developer's limit, used and available, as the Developer Workspace shows them (for the Portfolio screen, 2 Jan 2027).</summary>
    public async Task<MtgDeveloperLimitDto> LimitOfAsync(long developerId, CancellationToken ct)
    {
        var d = await db.Set<MtgDeveloper>().AsNoTracking().SingleAsync(x => x.DeveloperId == developerId, ct);
        return await LimitAsync(d, null, ct);
    }

    private async Task<MtgDeveloperLimitDto> LimitAsync(MtgDeveloper d, long? excludePortfolioId, CancellationToken ct)
    {
        var basis = await BasisAsync(ct);
        var u = (await UsedByDeveloperAsync(d.DeveloperId, excludePortfolioId, ct)).GetValueOrDefault(d.DeveloperId) ?? NoUse;
        var used = basis == "TOTAL" ? u.PaidTotal + u.ApprovedNotPaid : u.PaidOutstanding + u.ApprovedNotPaid;
        return new(d.LimitAmount, basis, basis == "TOTAL" ? "Total purchased amount" : "Current outstanding", u.PaidOutstanding, u.PaidTotal, u.ApprovedNotPaid, used,
            d.LimitAmount - used, d.PendingLimitAmount, d.PendingLimitReason, d.PendingLimitBy, d.PendingLimitAt);
    }

    /// <summary>The portfolio against its developer's limit: what the others use, this portfolio, what is left after it and the approval of an excess.</summary>
    public async Task<MtgPortfolioLimitDto> PortfolioLimitAsync(long portfolioId, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().SingleAsync(x => x.PortfolioId == portfolioId, ct);
        var d = await db.Set<MtgDeveloper>().AsNoTracking().SingleAsync(x => x.DeveloperId == p.DeveloperId, ct);
        var l = await LimitAsync(d, p.PortfolioId, ct);
        var left = l.Limit - l.Used - p.ProposedPurchaseValue;
        var over = left is < 0 ? -left.Value : 0;
        var state = l.Limit is null ? "NO_LIMIT"
            : over == 0 ? "OK"
            : p.LimitExcessStatusCode == "APPROVED" && (p.LimitExcessAmount ?? 0) >= over ? "APPROVED"
            : p.LimitExcessStatusCode is "PENDING" or "REJECTED" ? p.LimitExcessStatusCode
            : "OVER";
        return new(d.DeveloperId, d.LegalNameEn ?? d.LegalNameAr, l.Limit, l.BasisName, l.Used, p.ProposedPurchaseValue, left, over, state, p.LimitExcessDecidedBy,
            p.LimitExcessDecidedAt);
    }

    /// <summary>
    /// The board accepts the portfolio: within the limit, or an excess already approved, it goes on (null). With no limit, or an excess waiting,
    /// it stops. Over the limit otherwise: the excess is sent to the admins in the Inbox and the message says so (the board accepts again after it).
    /// </summary>
    public async Task<string?> BoardAcceptAsync(long portfolioId, CancellationToken ct)
    {
        var c = await PortfolioLimitAsync(portfolioId, ct);
        switch (c.State)
        {
            case "OK" or "APPROVED":
                return null;
            case "NO_LIMIT":
                throw new BusinessRuleException($"Set the limit of {c.DeveloperName} first (Real Estate Developers › the developer › Limit).");
            case "PENDING":
                throw new BusinessRuleException("This portfolio is over the developer's limit and its approval still waits in the Inbox.");
        }
        var p = await db.Set<MtgPurchasedPortfolio>().SingleAsync(x => x.PortfolioId == portfolioId, ct);
        p.LimitExcessStatusCode = "PENDING";
        p.LimitExcessAmount = c.Over;
        p.LimitExcessDecidedBy = null;
        p.LimitExcessDecidedAt = null;
        await db.SaveChangesAsync(ct);
        var over = c.Over.ToString("#,0.00", CultureInfo.InvariantCulture);
        if (await Approvals.IsNeededAsync(ExcessApproval, ct))
        {
            await Approvals.RequestAsync(new(ExcessApproval, p.PortfolioId, p.PortfolioNo, $"{p.PortfolioNo} is {over} over the limit of {c.DeveloperName}", c.Over), ct);
            return $"Over the developer's limit by {over}: sent to the admins for approval in the Inbox. The board decision is not recorded yet; accept again after it is approved.";
        }
        await DecideExcessAsync(p.PortfolioId, true, ct);
        return null;
    }

    /// <summary>The Inbox: the excess is approved (the board can accept) or rejected.</summary>
    internal async Task DecideExcessAsync(long portfolioId, bool approve, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().SingleAsync(x => x.PortfolioId == portfolioId, ct);
        if (p.LimitExcessStatusCode != "PENDING") throw new BusinessRuleException("No excess over the limit waits for this portfolio.");
        p.LimitExcessStatusCode = approve ? "APPROVED" : "REJECTED";
        p.LimitExcessDecidedBy = User;
        p.LimitExcessDecidedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    internal async Task<WfeApprovalDetailDto> DescribeExcessAsync(long portfolioId, CancellationToken ct)
    {
        var c = await PortfolioLimitAsync(portfolioId, ct);
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().SingleAsync(x => x.PortfolioId == portfolioId, ct);
        string M(decimal? v) => v is null ? "None" : v.Value.ToString("#,0.00", CultureInfo.InvariantCulture);
        return new(
        [
            new("Portfolio", p.PortfolioNo),
            new("Developer", c.DeveloperName),
            new("Developer limit", M(c.Limit)),
            new("Used by its other portfolios", M(c.Used)),
            new("This portfolio", M(c.ThisPortfolio)),
            new("Over the limit by", M(p.LimitExcessAmount)),
            new("Counted as", c.BasisName)
        ], [], "Open the developer", "mtg-developer", new Dictionary<string, string> { ["developerId"] = c.DeveloperId.ToString(CultureInfo.InvariantCulture) });
    }

    private async Task<string> BasisAsync(CancellationToken ct) =>
        await settings.TextAsync(ModuleSettingCatalog.Codes.MppDeveloperLimitBasis, ct) == "TOTAL" ? "TOTAL" : "OUTSTANDING";

    private sealed record Paid(decimal Total, decimal Outstanding, DateOnly PaidOn);

    private sealed record Use(decimal PaidOutstanding, decimal PaidTotal, decimal ApprovedNotPaid);

    private static readonly Use NoUse = new(0, 0, 0);

    /// <summary>The paid portfolios: the purchase value paid, what is still due (the principal of the cheques not collected yet) and the day paid.</summary>
    private async Task<Dictionary<long, Paid>> PaidAsync(List<long> portfolioIds, CancellationToken ct)
    {
        var disb = await db.Set<MtgPurchasedPortfolioDisbursement>().AsNoTracking().Where(x => portfolioIds.Contains(x.PortfolioId))
            .GroupBy(x => x.PortfolioId).Select(g => new { g.Key, Total = g.Sum(x => x.PvAmount ?? 0), On = g.Min(x => x.DisbursementDate) }).ToListAsync(ct);
        var paidIds = disb.Select(x => x.Key).ToList();
        var due = await (from s in db.Set<MtgPurchasedPortfolioRepaymentSchedule>().AsNoTracking()
                         join c in db.Set<ChqCheque>().AsNoTracking() on s.WalletChequeId equals c.ChequeId into cs
                         from c in cs.DefaultIfEmpty()
                         where paidIds.Contains(s.PortfolioId) && (c == null || c.CollectionAt == null)
                         group s by s.PortfolioId into g
                         select new { g.Key, Due = g.Sum(x => x.PrincipalAmount ?? 0) }).ToDictionaryAsync(x => x.Key, x => x.Due, ct);
        return disb.ToDictionary(x => x.Key, x => new Paid(x.Total, due.GetValueOrDefault(x.Key), x.On));
    }

    private async Task<Dictionary<long, Use>> UsedByDeveloperAsync(long? developerId, long? excludePortfolioId, CancellationToken ct)
    {
        var portfolios = await db.Set<MtgPurchasedPortfolio>().AsNoTracking()
            .Where(x => (developerId == null || x.DeveloperId == developerId) && x.PortfolioId != excludePortfolioId)
            .Select(x => new { x.PortfolioId, x.DeveloperId, x.PortfolioStatusCode, x.ProposedPurchaseValue }).ToListAsync(ct);
        var paid = await PaidAsync(portfolios.Select(x => x.PortfolioId).ToList(), ct);
        return portfolios.GroupBy(x => x.DeveloperId).ToDictionary(g => g.Key, g => new Use(
            g.Where(x => paid.ContainsKey(x.PortfolioId)).Sum(x => paid[x.PortfolioId].Outstanding),
            g.Where(x => paid.ContainsKey(x.PortfolioId)).Sum(x => paid[x.PortfolioId].Total),
            g.Where(x => !paid.ContainsKey(x.PortfolioId) && ApprovedStatuses.Contains(x.PortfolioStatusCode)).Sum(x => x.ProposedPurchaseValue)));
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
