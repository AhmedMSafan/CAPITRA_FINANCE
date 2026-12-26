using System.Globalization;
using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Col;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Trs;

/// <summary>
/// Treasury's approvals through the generic Approval workflow (agreed with Ahmed, 19 Dec 2026): a new or changed limit, a tranche's activation or
/// reversal, a bank rule and a Transaction Posting. Describes each request for the approval screen and carries it out when it is approved. The
/// services are taken when needed (they ask for approvals themselves).
/// </summary>
public sealed class TrsApprovalHandler(ICapitraDbContext db, IServiceProvider services) : IWfeApprovalHandler
{
    private static readonly string[] Codes =
        [TrsLimitsService.LimitApproval, TrsLimitsService.RuleApproval, TrsBanksService.ActivateApproval, TrsBanksService.ReverseApproval, TrsTransactionPostingService.PostingApproval,
         TrsTransactionPostingService.ReverseApproval];

    public bool Handles(string typeCode) => Codes.Contains(typeCode);

    private static string N(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private static string D(DateOnly d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Q(string key, string value) => new() { [key] = value };

    public async Task<WfeApprovalDetailDto> DescribeAsync(string typeCode, long entityId, CancellationToken cancellationToken)
    {
        if (typeCode == TrsLimitsService.LimitApproval)
        {
            var f = await db.Set<TrsCreditFacility>().AsNoTracking().FirstOrDefaultAsync(x => x.FacilityId == entityId, cancellationToken)
                ?? throw new NotFoundException("The limit was not found.");
            var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == f.BankId).Select(x => x.BankNameEn).FirstAsync(cancellationToken);
            var accounts = await db.Set<TrsBankAccount>().AsNoTracking().Where(x => x.BankId == f.BankId).ToListAsync(cancellationToken);
            var account = accounts.FirstOrDefault(a => a.AccountId == f.PaymentAccountId);
            var changes = f.ApprovalStatusCode == "NEW"
                ? [$"New limit {N(f.ApprovedLimit)} {f.CurrencyCode} · {D(f.StartDate)} to {D(f.MaturityDate)}", "It can pay and receive tranches once approved."] : TrsBanksService.PendingChanges(f, accounts, [],
                    await db.Set<AdmRateIndex>().AsNoTracking().ToDictionaryAsync(x => x.RateIndexId, x => x.RateIndexName, cancellationToken));
            return new([new("Bank", bank), new("Limit", f.FacilityRef), new("Approved limit", $"{N(f.ApprovedLimit)} {f.CurrencyCode}"),
                    new("Dates", $"{D(f.StartDate)} to {D(f.MaturityDate)}"), new("Paid from account", account is null ? "—" : "No. " + account.AccountNo)],
                changes, "Open the bank", "trs-banks", null, $"bank={f.BankId}");
        }
        if (typeCode is TrsBanksService.ActivateApproval or TrsBanksService.ReverseApproval)
        {
            var t = await db.Set<TrsFacilityTranche>().AsNoTracking().FirstOrDefaultAsync(x => x.TrancheId == entityId, cancellationToken)
                ?? throw new NotFoundException("The tranche was not found.");
            var f = await db.Set<TrsCreditFacility>().AsNoTracking().FirstAsync(x => x.FacilityId == t.FacilityId, cancellationToken);
            var b = await db.Set<TrsBank>().AsNoTracking().FirstAsync(x => x.BankId == f.BankId, cancellationToken);
            var account = t.AccountId is long aid ? await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == aid, cancellationToken) : null;
            var activate = typeCode == TrsBanksService.ActivateApproval;
            var dr = activate ? account?.ErpAccountCode : b.PrincipalGlCode;
            var cr = activate ? b.PrincipalGlCode : account?.ErpAccountCode;
            return new([new("Bank", b.BankNameEn), new("Limit", $"{f.FacilityRef} · {N(f.ApprovedLimit)}"), new("Tranche", $"{t.TrancheName} · {N(t.TrancheAmount)}"),
                    new(activate ? "Received" : "Reversed", activate && t.PendingDate is { } pd ? D(pd) : "On approval"),
                    new(activate ? "Into account" : "From account", account is null ? "—" : "No. " + account.AccountNo),
                    new("GL on approval", $"Dr {dr ?? "—"} · Cr {cr ?? "—"}")],
                [], "Open the bank", "trs-banks", null, $"bank={f.BankId}");
        }
        if (typeCode == TrsLimitsService.RuleApproval)
        {
            var r = await db.Set<TrsBankRule>().AsNoTracking().FirstOrDefaultAsync(x => x.RuleId == entityId, cancellationToken)
                ?? throw new NotFoundException("The rule was not found.");
            var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == r.BankId).Select(x => x.BankNameEn).FirstAsync(cancellationToken);
            var facility = r.FacilityId is long fid
                ? await db.Set<TrsCreditFacility>().AsNoTracking().Where(x => x.FacilityId == fid).Select(x => x.FacilityRef).FirstOrDefaultAsync(cancellationToken) : null;
            var limit = r.LimitPct is decimal p ? p.ToString("0.##", CultureInfo.InvariantCulture) + "%" : r.LimitAmount is decimal a ? N(a) : r.MaxTenorDays is int d ? $"{d} days" : "—";
            return new([new("Bank", bank), new("Limit", facility ?? "Every limit of the bank"), new("Rule", r.RuleTypeCode.Replace('_', ' ').ToLowerInvariant()),
                    new("Applies to", $"{r.SubjectTypeCode.Replace('_', ' ').ToLowerInvariant()} {r.SubjectValue ?? r.SubjectClientId?.ToString(CultureInfo.InvariantCulture) ?? ""}".Trim()),
                    new("At most", limit), new("Payment above the rule", r.BreachActionCode == "OVERRIDE" ? "Allowed with approval" : "Not allowed")],
                [], "Open the bank", "trs-banks", null, $"bank={r.BankId}");
        }
        {
            var t = await db.Set<TrsTransaction>().AsNoTracking().FirstOrDefaultAsync(x => x.TransactionId == entityId, cancellationToken)
                ?? throw new NotFoundException("The transaction was not found.");
            var a = await db.Set<TrsBankAccount>().AsNoTracking().FirstAsync(x => x.AccountId == t.AccountId, cancellationToken);
            var bank = await db.Set<TrsBank>().AsNoTracking().Where(x => x.BankId == a.BankId).Select(x => x.BankNameEn).FirstAsync(cancellationToken);
            var lawyer = t.LawyerCode is null ? null
                : await db.Set<ColLkpLawyer>().AsNoTracking().Where(x => x.Code == t.LawyerCode).Select(x => x.NameEn).FirstOrDefaultAsync(cancellationToken);
            var facts = new List<WfeApprovalFactDto>
            {
                new("Transaction", t.TransactionNo), new("Type", TrsTransactionPostingService.TypeName(t.TypeCode)), new("Amount", $"{N(t.Amount)} {t.CurrencyCode}"),
                new("Account", $"{bank} · No. {a.AccountNo}"), new("Reference", t.Reference),
            };
            if (lawyer is not null) facts.Add(new("Lawyer", lawyer));
            if (t.Note is not null) facts.Add(new("Note", t.Note));
            if (typeCode == TrsTransactionPostingService.ReverseApproval)
            {
                facts.Add(new("GL of the transaction", t.GlTranSetId ?? "—"));
                facts.Add(new("Reason", t.ReversalReason ?? "—"));
                return new(facts, [lawyer is null ? "On approval, the GL entry is reversed and the account's balance moves back."
                        : "On approval, the GL entry is reversed, the account's balance moves back and the lawyer's fees are due to them again (the latest paid first)."],
                    "Open Transaction Posting history", "trs-transaction-history", null);
            }
            return new(facts, [], "Open Transaction Posting", "trs-transaction-posting", null);
        }
    }

    public async Task ApproveAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken)
    {
        switch (typeCode)
        {
            case TrsLimitsService.LimitApproval: await services.GetRequiredService<TrsLimitsService>().ApproveFacilityAsync(entityId, cancellationToken); break;
            case TrsLimitsService.RuleApproval: await services.GetRequiredService<TrsLimitsService>().DecideRuleAsync(entityId, true, approver, comment, cancellationToken); break;
            case TrsBanksService.ActivateApproval or TrsBanksService.ReverseApproval:
                await services.GetRequiredService<TrsBanksService>().ApproveTrancheAsync(entityId, cancellationToken); break;
            case TrsTransactionPostingService.ReverseApproval:
                await services.GetRequiredService<TrsTransactionPostingService>().DecideReverseAsync(entityId, true, cancellationToken); break;
            default: await services.GetRequiredService<TrsTransactionPostingService>().ApproveAsync(entityId, cancellationToken); break;
        }
    }

    public async Task RejectAsync(string typeCode, long entityId, string approver, string? comment, CancellationToken cancellationToken)
    {
        switch (typeCode)
        {
            case TrsLimitsService.LimitApproval: await services.GetRequiredService<TrsLimitsService>().RejectFacilityAsync(entityId, cancellationToken); break;
            case TrsLimitsService.RuleApproval: await services.GetRequiredService<TrsLimitsService>().DecideRuleAsync(entityId, false, approver, comment, cancellationToken); break;
            case TrsBanksService.ActivateApproval or TrsBanksService.ReverseApproval:
                await services.GetRequiredService<TrsBanksService>().RejectTrancheAsync(entityId, cancellationToken); break;
            case TrsTransactionPostingService.ReverseApproval:
                await services.GetRequiredService<TrsTransactionPostingService>().DecideReverseAsync(entityId, false, cancellationToken); break;
            default: await services.GetRequiredService<TrsTransactionPostingService>().RejectAsync(entityId, new TrsPostingRejectDto(comment), cancellationToken); break;
        }
    }
}
