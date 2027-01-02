using Capitra.Application.Abstractions;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Crm;
using Capitra.Domain.Modules.Fct;
using Capitra.Domain.Modules.Lnd;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Trs;

/// <summary>
/// What a disbursement is, for the bank rules on a business line, a product or a client segment. Reverse: reverse factoring, a product of
/// business line FACTORING (not a business line of its own, Ahmed, 16 Dec 2026).
/// </summary>
public sealed record TrsFundingProfile(string BusinessLine, string? ProductCode, string? Segment, bool Reverse = false)
{
    /// <summary>This profile's member of a rule dimension (BUSINESS_LINE, PRODUCT or CLIENT_SEGMENT); null when not known.</summary>
    public string? Member(string dimension) => dimension switch
    {
        "BUSINESS_LINE" => BusinessLine,
        "PRODUCT" => ProductCode,
        "CLIENT_SEGMENT" => Segment,
        _ => null,
    };
}

/// <summary>
/// The bank rule dimensions agreed with Ahmed (6 Nov 2026), from the APEX funding policy: a bank may exclude, or cap the share of, a
/// business line, a product or a client segment. Activity (industry) and asset wait for their lookups.
/// </summary>
public static class TrsFundingProfiles
{
    public static readonly string[] Dimensions = ["BUSINESS_LINE", "PRODUCT", "CLIENT_SEGMENT"];

    public static bool IsDimension(string? subjectTypeCode) => subjectTypeCode is not null && Dimensions.Contains(subjectTypeCode);

    /// <summary>A factoring disbursement's business line.</summary>
    public const string Factoring = "FACTORING";

    /// <summary>
    /// Reverse factoring: its product's factoring mode is REVERSE (as Invoice Entry decides) or the agreement's factoring type says so.
    /// </summary>
    public static bool IsReverse(string? factoringType, string? productFactoringMode = null) =>
        string.Equals(productFactoringMode, "REVERSE", StringComparison.OrdinalIgnoreCase)
        || factoringType?.Contains("REVERSE", StringComparison.OrdinalIgnoreCase) == true;

    public static async Task<Dictionary<long, TrsFundingProfile>> LoadAsync(ICapitraDbContext db, IEnumerable<long> disbursementIds,
        CancellationToken cancellationToken)
    {
        var ids = disbursementIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var rows = await (from d in db.Set<FctDisbursement>().AsNoTracking()
                          where ids.Contains(d.DisbursementId)
                          join a in db.Set<FctAgreement>() on d.AgreementId equals a.AgreementId into aj
                          from a in aj.DefaultIfEmpty()
                          join p in db.Set<AdmProduct>() on d.ProductId equals p.ProductId into pj
                          from p in pj.DefaultIfEmpty()
                          join c in db.Set<CrmClient>() on d.ClientId equals c.ClientId into cj
                          from c in cj.DefaultIfEmpty()
                          select new { d.DisbursementId, FactoringType = a == null ? null : a.FactoringType, ProductCode = p == null ? null : p.ProductCode,
                              ProductMode = p == null ? null : p.FactoringModeCode,
                              Segment = c == null ? null : c.ClientSegment })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(x => x.DisbursementId,
            x => new TrsFundingProfile(Factoring, x.ProductCode, string.IsNullOrWhiteSpace(x.Segment) ? null : x.Segment.Trim(),
                IsReverse(x.FactoringType, x.ProductMode)));
    }

    /// <summary>What each consumer finance or microfinance is (30 Nov 2026): its product's business line, its product and the customer's segment.</summary>
    public static async Task<Dictionary<long, TrsFundingProfile>> LoadLoansAsync(ICapitraDbContext db, IEnumerable<long> loanIds,
        CancellationToken cancellationToken)
    {
        var ids = loanIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var rows = await (from l in db.Set<LndLoan>().AsNoTracking()
                          where ids.Contains(l.LoanId)
                          join p in db.Set<AdmProduct>() on l.ProductId equals p.ProductId into pj
                          from p in pj.DefaultIfEmpty()
                          join c in db.Set<CrmClient>() on l.ClientId equals c.ClientId into cj
                          from c in cj.DefaultIfEmpty()
                          select new { l.LoanId, Line = p == null ? null : p.BusinessLineCode, ProductCode = p == null ? null : p.ProductCode,
                              Segment = c == null ? null : c.ClientSegment })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(x => x.LoanId, x => new TrsFundingProfile(string.IsNullOrWhiteSpace(x.Line) ? "CONSUMER_FINANCE" : x.Line.Trim().ToUpperInvariant(),
            x.ProductCode, string.IsNullOrWhiteSpace(x.Segment) ? null : x.Segment.Trim()));
    }

    /// <summary>"business line Consumer Finance", "product Invoice Discounting", "client segment SME".</summary>
    public static string Describe(string dimension, string? member, IReadOnlyDictionary<string, string> productNames) => dimension switch
    {
        "BUSINESS_LINE" => $"business line {TrsLimitsService.LineLabel(member)}",
        "PRODUCT" => $"product {(member is not null && productNames.TryGetValue(member, out var n) ? n : member)}",
        _ => $"client segment {Segment(member)}",
    };

    public static string Segment(string? code) => code switch
    {
        "SME" => "SME",
        "CORPORATE" => "Corporate",
        "LARGE_CORPORATE" => "Large corporate",
        null => "not set",
        _ => code,
    };
}
