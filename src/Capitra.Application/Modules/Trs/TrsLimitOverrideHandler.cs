using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Lnd;
using Capitra.Domain.Modules.Mtg;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>
/// "Going above a rule" (TRS_OVERRIDE, agreed with Ahmed, 19 Dec 2026): a payment from a bank limit above a business-line rule set to Needs
/// approval. The approver sees the share, what it used and what this payment takes it to, and attaches the document that allows it. Approve lets
/// the payment go on; Reject gives back what the payment held, so a new source is chosen.
/// </summary>
public sealed class TrsLimitOverrideHandler(ICapitraDbContext db, IClock clock) : IWfeApprovalHandler
{
    public bool Handles(string typeCode) => typeCode == TrsLimitFunding.OverrideApproval;

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
        var o = await db.Set<TrsLimitOverride>().AsNoTracking().FirstOrDefaultAsync(x => x.OverrideId == entityId, cancellationToken)
            ?? throw new NotFoundException("The request was not found.");
        var f = await db.Set<TrsCreditFacility>().AsNoTracking().FirstAsync(x => x.FacilityId == o.FacilityId, cancellationToken);
        var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == f.BankId).Select(x => x.BankNameEn).FirstAsync(cancellationToken);
        var line = await db.Set<AdmLkpBusinessLine>().AsNoTracking().Where(x => x.Code == o.BusinessLineCode).Select(x => x.NameEn).FirstOrDefaultAsync(cancellationToken)
            ?? TrsLimitsService.LineLabel(o.BusinessLineCode);
        var pct = f.ApprovedLimit > 0 ? (o.ShareAmount / f.ApprovedLimit * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%" : "—";
        var facts = new List<WfeApprovalFactDto>
        {
            new("Bank", bank), new("Limit", $"{f.FacilityRef} · {N(f.ApprovedLimit)}"), new($"{line} limit", $"{pct} of the limit = {N(o.ShareAmount)}"),
            new("Used before", N(o.UsedBefore)), new("This payment", N(o.Amount)), new("After", $"{N(o.UsedBefore + o.Amount)} · {N(o.UsedBefore + o.Amount - o.ShareAmount)} above the limit"),
        };
        string? label = null, route = null;
        Dictionary<string, string>? args = null;
        if (o.LoanId is long loanId)
        {
            var loan = await db.Set<LndLoan>().AsNoTracking().Where(x => x.LoanId == loanId).Select(x => new { x.LoanNumber, x.ClientId }).FirstOrDefaultAsync(cancellationToken);
            var client = loan is null ? null : await db.Set<CrmClient>().AsNoTracking().Where(x => x.ClientId == loan.ClientId).Select(x => x.ClientName).FirstOrDefaultAsync(cancellationToken);
            facts.Insert(0, new("Finance", $"{loan?.LoanNumber ?? loanId.ToString(CultureInfo.InvariantCulture)}{(client is null ? "" : " · " + client)}"));
            label = "Open the finance";
            route = "lnd-loan";
            args = new Dictionary<string, string> { ["loanId"] = loanId.ToString(CultureInfo.InvariantCulture) };
        }
        if (o.PortfolioId is long portfolioId)
        {
            var no = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().Where(x => x.PortfolioId == portfolioId).Select(x => x.PortfolioNo).FirstOrDefaultAsync(cancellationToken);
            facts.Insert(0, new("Purchased portfolio", no ?? portfolioId.ToString(CultureInfo.InvariantCulture)));
        }
        var changes = o.StatusCode == "WITHDRAWN" ? new List<string> { "The source of funds was changed; this request no longer applies. Reject it." } : new List<string>();
        return new WfeApprovalDetailDto(facts, changes, label, route, args);
    }

    public async Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken)
    {
        var o = await PendingAsync(entityId, cancellationToken);
        o.StatusCode = "APPROVED";
        o.DecidedBy = approver;
        o.DecidedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken)
    {
        var o = await db.Set<TrsLimitOverride>().FirstOrDefaultAsync(x => x.OverrideId == entityId, cancellationToken)
            ?? throw new NotFoundException("The request was not found.");
        if (o.StatusCode == "PENDING")
        {
            o.StatusCode = "REJECTED";
            o.DecidedBy = approver;
            o.DecidedAt = clock.UtcNow;
            // what the payment held is given back: a new source is chosen
            if (o.LoanId is long loanId)
            {
                foreach (var u in await db.Set<TrsLimitUsage>().Where(x => x.LoanId == loanId && x.StatusCode == "RESERVED").ToListAsync(cancellationToken))
                    u.StatusCode = "RELEASED";
                foreach (var f in await db.Set<LndCfFunding>().Where(x => x.LoanId == loanId && x.StatusCode == "RESERVED").ToListAsync(cancellationToken))
                    f.StatusCode = "RELEASED";
            }
            if (o.PortfolioId is long portfolioId)
                foreach (var u in await db.Set<TrsLimitUsage>().Where(x => x.PortfolioId == portfolioId && x.StatusCode == "RESERVED").ToListAsync(cancellationToken))
                    u.StatusCode = "RELEASED";
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<TrsLimitOverride> PendingAsync(long id, CancellationToken cancellationToken)
    {
        var o = await db.Set<TrsLimitOverride>().FirstOrDefaultAsync(x => x.OverrideId == id, cancellationToken)
            ?? throw new NotFoundException("The request was not found.");
        return o.StatusCode == "PENDING" ? o
            : throw new BusinessRuleException(o.StatusCode == "WITHDRAWN" ? "The source of funds was changed; this request no longer applies. Reject it." : "This request is already decided.");
    }
}
