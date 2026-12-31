using Capitra.Application.Abstractions;
using Capitra.Application.Common;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Lnd;
using Capitra.Application.Modules.Mtg.Packages;
using Capitra.Application.Modules.Trs;
using Capitra.Application.Modules.Wfe;
using Capitra.Domain.Modules.Gl;
using Capitra.Domain.Modules.Mtg;
using Capitra.Domain.Modules.Trs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Capitra.Application.Modules.Mtg.Developers;

/// <summary>The Disbursement step's screen: the calculation (the package's preview), the source of funds and what the developer is paid.</summary>
public sealed record MtgDisbursementScreenDto(object Preview, LndCfFundingDto Funding, decimal Payable);

/// <summary>Complete the Disbursement: the date, the source of funds (a bank limit and its tranches, or our own funds), the payment reference and a comment.</summary>
public sealed record MtgDisbursementCompleteDto(DateOnly? DisbDate, string? MarginMode, LndCfFundingLineDto? Source, string? PaymentRef, string? Comment, long? TaskId);

/// <summary>Done (the tran set), or held: going above the bank limit's Mortgage share waits for approval (Message).</summary>
public sealed record MtgDisbursementResultDto(string? TranSetId, string? Message);

/// <summary>
/// Purchased Portfolio, paying the developer (Ahmed, 31 Dec 2026: the same rules as the consumer finance supplier payment). The developer is paid
/// from a bank limit (the limit's account, its tranches oldest first unless changed, checked against each tranche, the limit, the Mortgage share
/// and the account balance) or our own funds (one of our current accounts). Above a Mortgage share set to Needs approval the limit is held and
/// the request goes to the Inbox (TRS_OVERRIDE); Complete again once it is approved. On completion the disbursement is booked (the package), the
/// account's balance goes down and the limit's usage becomes USED. Everything is checked again at completion.
/// </summary>
public sealed class MtgPortfolioFundingService(ICapitraDbContext db, TrsLimitFunding limits, MtgDisbursementPackage disbursement, IServiceProvider services)
{
    public const string BusinessLine = "MORTGAGE";
    private const decimal Tolerance = 0.005m;

    private WfeApprovals Approvals => services.GetRequiredService<WfeApprovals>();

    public async Task<MtgDisbursementScreenDto> GetAsync(long portfolioId, DateOnly? disbDate, string? marginMode, CancellationToken ct)
    {
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().SingleOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        var input = new MtgDisbursementInput(portfolioId, disbDate, null, marginMode, null);
        var preview = await disbursement.PreviewJsonAsync(input, ct);
        var done = await db.Set<MtgPurchasedPortfolioDisbursement>().AsNoTracking().FirstOrDefaultAsync(x => x.PortfolioId == portfolioId, ct);
        var payable = done?.PayableAmount ?? await disbursement.PayableAsync(input, ct);
        return new(preview, await FundingAsync(p, done, ct), payable);
    }

    private async Task<LndCfFundingDto> FundingAsync(MtgPurchasedPortfolio p, MtgPurchasedPortfolioDisbursement? done, CancellationToken ct)
    {
        var cur = p.CurrencyCode.Trim();
        var accounts = await AccountsAsync(cur, ct);
        var usages = await db.Set<TrsLimitUsage>().AsNoTracking().Where(x => x.PortfolioId == p.PortfolioId && x.StatusCode != "RELEASED").OrderBy(x => x.UsageId).ToListAsync(ct);
        var lines = new List<LndCfFundingPaidDto>();
        if (usages.Count > 0)
        {
            var fid = usages[0].FacilityId;
            var facility = await db.Set<TrsCreditFacility>().AsNoTracking().FirstAsync(x => x.FacilityId == fid, ct);
            var trancheIds = usages.Select(x => x.TrancheId).ToList();
            var names = await db.Set<TrsFacilityTranche>().AsNoTracking().Where(x => trancheIds.Contains(x.TrancheId)).ToDictionaryAsync(x => x.TrancheId, x => x.TrancheName, ct);
            var ov = await db.Set<TrsLimitOverride>().AsNoTracking().Where(x => x.PortfolioId == p.PortfolioId && x.StatusCode != "WITHDRAWN")
                .OrderByDescending(x => x.OverrideId).FirstOrDefaultAsync(ct);
            var with = ov?.StatusCode == "PENDING" ? (await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, ov.OverrideId, ct))?.With : null;
            var account = accounts.FirstOrDefault(x => x.AccountId == facility.PaymentAccountId);
            lines.Add(new LndCfFundingPaidDto(LndCfFundingService.FromBanks, usages.Sum(x => x.Amount), usages.Any(x => x.StatusCode == "USED") ? "EXECUTED" : "RESERVED",
                facility.PaymentAccountId, account?.BankName, account?.AccountNo, account?.Purpose, usages[0].GlTranSetId, fid, facility.FacilityRef,
                [.. usages.Select(u => new LndCfFundingSplitDto(u.TrancheId, names.GetValueOrDefault(u.TrancheId) ?? $"Tranche {u.TrancheId}", u.Amount))],
                ov?.StatusCode, with, ov is null ? null : $"Limit {ov.ShareAmount:N2}, used {ov.UsedBefore:N2}, this payment {ov.Amount:N2}."));
        }
        else if (done?.BankAccountId is long paidFrom)
        {
            var a = accounts.FirstOrDefault(x => x.AccountId == paidFrom);
            lines.Add(new LndCfFundingPaidDto(LndCfFundingService.OwnFunds, done.PayableAmount ?? 0, "EXECUTED", paidFrom, a?.BankName, a?.AccountNo, a?.Purpose, done.TranSetId));
        }
        var status = done is not null ? "EXECUTED" : lines.Count > 0 ? "RESERVED" : "NONE";
        List<TrsLimitOptionDto> options = done is not null ? [] : await limits.OptionsAsync(cur, BusinessLine, null, null, ct, null, p.PortfolioId);
        return new LndCfFundingDto(cur, accounts, lines, status, LndCfFundingService.FromBanks, options, BusinessLine);
    }

    private async Task<List<LndCfFundingAccountDto>> AccountsAsync(string currencyCode, CancellationToken ct)
    {
        var rows = await (from a in db.Set<TrsBankAccount>().AsNoTracking()
                          join b in db.Set<TrsBank>() on a.BankId equals b.BankId
                          where a.IsActive && a.CurrencyCode == currencyCode
                          orderby b.BankNameEn, a.AccountNo
                          select new { a, b.BankNameEn }).ToListAsync(ct);
        var codes = rows.Where(x => x.a.ErpAccountCode != null).Select(x => x.a.ErpAccountCode!.Trim()).Distinct().ToList();
        var names = (await db.Set<GlAccount>().AsNoTracking().Where(x => codes.Contains(x.AccountCode)).Select(x => new { x.AccountCode, x.AccountNameEn }).ToListAsync(ct))
            .GroupBy(x => x.AccountCode).ToDictionary(g => g.Key, g => g.First().AccountNameEn);
        return [.. rows.Select(x => new LndCfFundingAccountDto(x.a.AccountId, x.a.BankId, x.BankNameEn, x.a.AccountNo, x.a.PurposeEn, x.a.CurrentBalance,
            x.a.ErpAccountCode?.Trim(), x.a.ErpAccountCode is { } c ? names.GetValueOrDefault(c.Trim()) : null))];
    }

    /// <summary>
    /// Completes the Disbursement step in one transaction: the source checked (held when it waits for approval: the message), the disbursement
    /// booked by the package from the source's account, the account's balance down and the limit's usage USED.
    /// </summary>
    public async Task<MtgDisbursementResultDto> CompleteAsync(long portfolioId, MtgDisbursementCompleteDto dto, CancellationToken ct)
    {
        await using var tx = await db.BeginTransactionAsync(ct);
        var p = await db.Set<MtgPurchasedPortfolio>().AsNoTracking().SingleOrDefaultAsync(x => x.PortfolioId == portfolioId, ct)
            ?? throw new NotFoundException($"Portfolio {portfolioId} was not found.");
        if (dto.DisbDate is null) throw BusinessValidationException.For("disbDate", "Enter the disbursement date.");
        if (string.IsNullOrWhiteSpace(dto.PaymentRef)) throw BusinessValidationException.For("paymentRef", "Enter the payment reference of the transfer to the developer.");
        if (string.IsNullOrWhiteSpace(dto.Comment)) throw BusinessValidationException.For("comment", "Enter a comment.");
        var cur = p.CurrencyCode.Trim();
        var payable = await disbursement.PayableAsync(new MtgDisbursementInput(portfolioId, dto.DisbDate, null, dto.MarginMode, null), ct);
        var line = dto.Source ?? throw BusinessValidationException.For("sources", "Choose a bank limit or our own funds.");
        if (Math.Abs(Money.Round(line.Amount, 2) - payable) > Tolerance)
            throw BusinessValidationException.For("sources", $"The amount must be what the developer is paid, {payable:N2}.");
        var type = (line.SourceTypeCode ?? "").Trim().ToUpperInvariant();
        long accountId;
        var bank = false;
        if (type == LndCfFundingService.OwnFunds)
        {
            accountId = line.AccountId ?? throw BusinessValidationException.For("sources", "Choose the current account the developer is paid from.");
            await limits.ReleaseAsync(null, null, ct, portfolioId);
            await WithdrawOverridesAsync(portfolioId, ct);
        }
        else if (type == LndCfFundingService.FromBanks)
        {
            var facilityId = line.FacilityId ?? throw BusinessValidationException.For("sources", "Choose the bank limit.");
            var check = await limits.CheckAsync(facilityId, line.Splits, payable, cur, BusinessLine, null, null, ct, portfolioId);
            var held = await limits.HeldAsync(null, null, ct, portfolioId);
            var heldFacility = await db.Set<TrsLimitUsage>().Where(x => x.PortfolioId == portfolioId && x.StatusCode == "RESERVED").Select(x => (long?)x.FacilityId).FirstOrDefaultAsync(ct);
            var same = heldFacility == facilityId && TrsLimitFunding.SameSplit(held, check.Splits);
            var needsApproval = check.NeedsApproval && await Approvals.IsNeededAsync(TrsLimitFunding.OverrideApproval, ct);
            if (needsApproval)
            {
                var ov = await db.Set<TrsLimitOverride>().AsNoTracking().Where(x => x.PortfolioId == portfolioId && x.FacilityId == facilityId && x.StatusCode != "WITHDRAWN")
                    .OrderByDescending(x => x.OverrideId).FirstOrDefaultAsync(ct);
                if (!(same && ov?.StatusCode == "APPROVED" && Math.Abs(ov.Amount - payable) <= Tolerance))
                {
                    if (same && ov?.StatusCode == "PENDING")
                        return new(null, $"Going above the Mortgage share is waiting for approval with {(await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, ov.OverrideId, ct))?.With ?? "the approver"}. Complete again once it is approved.");
                    await limits.ReleaseAsync(null, null, ct, portfolioId);
                    await WithdrawOverridesAsync(portfolioId, ct);
                    await limits.ReserveAsync(check, BusinessLine, null, null, $"Portfolio {p.PortfolioNo}", ct, portfolioId);
                    var o = new TrsLimitOverride
                    {
                        FacilityId = facilityId, BusinessLineCode = BusinessLine, PortfolioId = portfolioId, Amount = payable, ShareAmount = check.ShareAmount,
                        UsedBefore = check.UsedBefore, Reference = p.PortfolioNo, StatusCode = "PENDING",
                    };
                    db.Set<TrsLimitOverride>().Add(o);
                    await db.SaveChangesAsync(ct);
                    await Approvals.RequestAsync(new WfeApprovalRequest(TrsLimitFunding.OverrideApproval, o.OverrideId, p.PortfolioNo,
                        $"Above the Mortgage share of {check.Limit.FacilityRef} · portfolio {p.PortfolioNo}", payable), ct);
                    await tx.CommitAsync(ct);
                    var with = (await Approvals.OpenOfAsync(TrsLimitFunding.OverrideApproval, o.OverrideId, ct))?.With ?? "the approver";
                    return new(null, $"This payment goes above the Mortgage share of {check.Limit.FacilityRef}. {check.ApprovalReason} It was sent for approval to {with}; Complete again once it is approved.");
                }
            }
            else if (!same)
            {
                await limits.ReleaseAsync(null, null, ct, portfolioId);
                await WithdrawOverridesAsync(portfolioId, ct);
                await limits.ReserveAsync(check, BusinessLine, null, null, $"Portfolio {p.PortfolioNo}", ct, portfolioId);
            }
            accountId = check.Limit.AccountId ?? throw BusinessValidationException.For("sources", $"{check.Limit.FacilityRef} has no account to pay from. Set it in Treasury.");
            bank = true;
        }
        else throw BusinessValidationException.For("sources", "Choose a bank limit or our own funds.");

        var account = await db.Set<TrsBankAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.AccountId == accountId, ct)
            ?? throw BusinessValidationException.For("sources", "The current account was not found.");
        if (account.CurrentBalance + Tolerance < payable)
            throw BusinessValidationException.For("sources", $"Current account {account.AccountNo} has {account.CurrentBalance:N2}; not enough to pay {payable:N2}.");

        var (ts, _) = await disbursement.CompleteAsync(new MtgDisbursementInput(portfolioId, dto.DisbDate, accountId, dto.MarginMode, null), dto.TaskId, account.BankId,
            dto.PaymentRef, dto.Comment, ct);
        await TrsAccountBook.MoveAsync(db, accountId, dto.DisbDate.Value, -payable, TrsAccountBook.MtgDeveloperPayment, p.PortfolioNo,
            $"Developer paid · portfolio {p.PortfolioNo}", ts, ct);
        if (bank) await limits.UseAsync(null, null, ts, ct, portfolioId);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(ts, null);
    }

    private async Task WithdrawOverridesAsync(long portfolioId, CancellationToken ct)
    {
        foreach (var o in await db.Set<TrsLimitOverride>().Where(x => x.PortfolioId == portfolioId && (x.StatusCode == "PENDING" || x.StatusCode == "APPROVED")).ToListAsync(ct))
            o.StatusCode = "WITHDRAWN";
        await db.SaveChangesAsync(ct);
    }
}
