using Capitra.Application.Abstractions;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Lnd;
using Capitra.Domain.Modules.Col;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Fct;

/// <summary>
/// One due of a customer (Ahmed, 12 Dec 2026, dues-preview): a factoring claim (FCT) or a consumer finance claim (CF); instalments come
/// later. Id is the claim's (FCT) or the finance's (CF).
/// </summary>
public sealed record ColDueDto(string Kind, long Id, string Reference, string? Detail, DateOnly DueDate, decimal Amount, decimal PaidAmount,
    decimal OutstandingAmount, string StatusCode);

public sealed record ColDuesDto(decimal CustomerBalance, IReadOnlyList<ColDueDto> Dues, IReadOnlyList<FctClaimSourceDto> Sources);

public sealed record ColDueRefDto(string Kind, long Id);

public sealed record ColPayDuesDto(long ClientId, long RepaymentSourceId, decimal? Amount, IReadOnlyList<ColDueRefDto>? Dues);

public sealed record ColDuesPaidDto(string Message, ColDuesDto Dues);

/// <summary>
/// Collection › Customer Payments by dues (Ahmed, 12 Dec 2026): every open due of the customer, oldest first; the ticked ones are paid from
/// one payment source, oldest first, each in full while the amount lasts (the last one partly), all in one database transaction. Each due
/// posts its own GL as before.
/// </summary>
public sealed class ColCustomerDuesService(ICapitraDbContext db, FctCustomerClaimService claims, LndCfClaimService cfClaims)
{
    public async Task<ColDuesDto> GetAsync(long clientId, CancellationToken ct)
    {
        var dues = new List<ColDueDto>();
        foreach (var c in await claims.ListAsync(clientId, true, ct))
        {
            var detail = await claims.GetAsync(c.ClaimId, ct);
            dues.Add(new ColDueDto("FCT", c.ClaimId, c.ClaimNumber, Lines(detail, "Disbursement " + c.DisbursementNumber), c.ClaimDate, c.TotalAmount,
                c.PaidAmount, c.OutstandingAmount, c.StatusCode));
        }
        foreach (var c in await cfClaims.OpenClaimsAsync(clientId, ct))
        {
            var detail = await cfClaims.CollectionClaimAsync(c.ClaimId, ct);
            dues.Add(new ColDueDto("CF", c.ClaimId, c.ClaimNumber, Lines(detail, null), c.ClaimDate, c.TotalAmount, c.PaidAmount, c.OutstandingAmount,
                c.StatusCode));
        }
        var balance = await db.Set<ColCustomerAccount>().AsNoTracking().Where(x => x.ClientId == clientId).Select(x => (decimal?)x.BalanceAmount)
            .FirstOrDefaultAsync(ct) ?? 0;
        return new ColDuesDto(balance, [.. dues.OrderBy(x => x.DueDate).ThenBy(x => x.Reference, StringComparer.Ordinal)],
            await claims.SourcesAsync(clientId, ct));
    }

    /// <summary>"Admin fee 2,280.00 · Down payment 4,220.00": what the due is made of.</summary>
    private static string? Lines(FctClaimDto claim, string? fallback) =>
        claim.Lines.Count == 0 ? fallback
            : string.Join(" · ", claim.Lines.Where(l => l.OutstandingAmount > 0).Select(l => $"{l.ChargeName ?? l.ChargeCode} {l.OutstandingAmount:#,0.00}"));

    public async Task<ColDuesPaidDto> PayAsync(ColPayDuesDto dto, CancellationToken ct)
    {
        var picked = (dto.Dues ?? []).Select(x => (Kind: (x.Kind ?? "").Trim().ToUpperInvariant(), x.Id)).Distinct().ToList();
        if (picked.Count == 0) throw new BusinessRuleException("Tick at least one due to pay.");
        if (dto.Amount is <= 0) throw new BusinessRuleException("The amount to pay must be more than zero.");
        var now = await GetAsync(dto.ClientId, ct);
        var dues = now.Dues.Where(d => picked.Contains((d.Kind, d.Id))).ToList();
        if (dues.Count != picked.Count) throw new BusinessRuleException("A ticked due is no longer open. Refresh the page.");
        var source = now.Sources.FirstOrDefault(x => x.RepaymentSourceId == dto.RepaymentSourceId)
            ?? throw new BusinessRuleException("Choose one of the customer's payment sources with balance.");
        var left = Math.Min(Math.Min(dto.Amount ?? decimal.MaxValue, source.AvailableAmount), dues.Sum(d => d.OutstandingAmount));

        await using var tx = await db.BeginTransactionAsync(ct);
        var paid = new List<string>();
        foreach (var d in dues)
        {
            if (left <= 0) break;
            var pay = Math.Min(left, d.OutstandingAmount);
            if (d.Kind == "CF") await cfClaims.PayFromSourceAsync(d.Id, new FctClaimPayDto(dto.RepaymentSourceId, pay), ct);
            else await claims.PayAsync(d.Id, new FctClaimPayDto(dto.RepaymentSourceId, pay), ct);
            left -= pay;
            paid.Add($"{d.Reference} {pay:#,0.00}" + (pay < d.OutstandingAmount ? " (part)" : ""));
        }
        await tx.CommitAsync(ct);
        return new ColDuesPaidDto($"Paid from {source.RepaymentNumber}: " + string.Join(", ", paid) + ".", await GetAsync(dto.ClientId, ct));
    }
}
