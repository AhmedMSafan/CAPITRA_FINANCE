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

/// <summary>Pay one due (Kind FCT or CF, Id) from one or more of the customer's payment sources, an amount from each.</summary>
public sealed record ColPayDueDto(long ClientId, string Kind, long Id, IReadOnlyList<ColSourcePartDto>? Sources);

public sealed record ColDuesPaidDto(string Message, ColDuesDto Dues);

/// <summary>
/// Collection › Customer Payments (Ahmed, 13 Dec 2026, alloc-preview): every open due of the customer, oldest first, and the customer's
/// payment sources. One due is paid at a time from one or more sources, an amount from each (at most what is left on it; together at most
/// the due's outstanding; part payment allowed), under one GL transaction set.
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

    public async Task<ColDuesPaidDto> PayAsync(ColPayDueDto dto, CancellationToken ct)
    {
        var parts = (dto.Sources ?? []).Where(x => x.Amount is not null and not 0).ToList();
        if (parts.Count == 0) throw new BusinessRuleException("Enter the amount to use from at least one payment source.");
        if (parts.Any(x => x.Amount < 0)) throw new BusinessRuleException("An amount cannot be negative.");
        var kind = (dto.Kind ?? "").Trim().ToUpperInvariant();
        var now = await GetAsync(dto.ClientId, ct);
        var due = now.Dues.FirstOrDefault(d => d.Kind == kind && d.Id == dto.Id)
            ?? throw new BusinessRuleException("The due is no longer open. Refresh the page.");
        if (parts.Any(p => now.Sources.All(s => s.RepaymentSourceId != p.RepaymentSourceId)))
            throw new BusinessRuleException("A payment source is not one of the customer's sources with balance. Refresh the page.");
        var r = kind == "CF" ? await cfClaims.PayFromSourcesAsync(due.Id, parts, ct) : await claims.PayAsync(due.Id, parts, ct);
        return new ColDuesPaidDto(r.Message, await GetAsync(dto.ClientId, ct));
    }
}
