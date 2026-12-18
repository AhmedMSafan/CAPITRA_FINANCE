using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Capitra.Application.Abstractions;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Fct;
using Capitra.Application.Modules.Gl.Journals;
using Capitra.Domain.Modules.Adm;
using Capitra.Domain.Modules.Gl;
using Microsoft.EntityFrameworkCore;

namespace Capitra.Application.Modules.Adm.Products;

/// <summary>The source document of a product action's posting, as the GL journals show it.</summary>
public sealed record ProductActionDocument(string DocumentType, string DocumentId, string DocumentNo, DateOnly Date, string? CurrencyCode, string Description);

/// <summary>
/// Posts the GL entries of a product action (see <see cref="ProductActions"/>): the rule linked to the action in Admin Setup,
/// its GL lines filled with the action's figures, under the next CAP-{module} transaction set ID. It runs in the caller's
/// transaction and does not commit, so the action's own changes and its GL are saved together or not at all.
/// </summary>
public sealed class ProductActionPosting(ICapitraDbContext db, AdmProductEventRuleService rules, GlTranSetIds tranSetIds, GlPostingApi gl)
{
    private const string Company = "01";
    private const string Branch = "HQ";
    private const string Future = "000";

    /// <summary>Returns the transaction set ID posted; any problem raises an error, so the caller's transaction rolls back.
    /// moduleCode: the transaction set code to post under instead of the action's (e.g. the finance's own product code); sourceCode: the
    /// journal source instead of the rule's (e.g. COLLECTION when Collection posts it, 18 Dec 2026).</summary>
    public Task<string> PostAsync(string actionCode, ProductActionDocument doc, Func<string, decimal?> amountOf, CancellationToken ct,
        string? moduleCode = null, string? sourceCode = null) =>
        PostAsync(actionCode, doc, [(null, amountOf)], ct, moduleCode: moduleCode, sourceCode: sourceCode);

    /// <summary>
    /// The same with the rule's lines filled once per part, each with its own bank account for the rule's bank-account lines
    /// (e.g. the collected cheques of each deposit bank account), all under one transaction set ID. ruleCode: the rule a workflow step
    /// names (finova:ruleCode) on the action's product, used instead of the rule linked to the action.
    /// </summary>
    public async Task<string> PostAsync(
        string actionCode, ProductActionDocument doc, IReadOnlyList<(string? BankAccount, Func<string, decimal?> AmountOf)> parts, CancellationToken ct,
        string? ruleCode = null, string? moduleCode = null, string? sourceCode = null)
    {
        var (def, plan) = await PlanAsync(actionCode, doc.Date, ct, ruleCode);
        return await PostLinesAsync(plan, Lines(def, plan, parts), moduleCode ?? def.ModuleCode, def.ActionNameEn, def.CostCenter, def.BusinessLine, doc, ct,
            sourceCode);
    }

    /// <summary>
    /// The rule an action posts on a date (the rule a workflow step names when ruleCode is given, else the one linked to the action),
    /// checked against what the action provides. Any problem raises an error.
    /// </summary>
    public async Task<(ProductActionDefinition Def, ProductEventPlan Plan)> PlanAsync(string actionCode, DateOnly date, CancellationToken ct,
        string? ruleCode = null)
    {
        var def = ProductActions.Find(actionCode) ?? throw new InvalidOperationException($"Unknown product action {actionCode}.");
        var plan = string.IsNullOrWhiteSpace(ruleCode) ? await LinkedPlanAsync(def, date, ct)
            : await rules.PlanByCodeAsync(def.ProductCode, ruleCode.Trim(), date, ct)
              ?? throw Fail(-20984, $"The workflow step names rule {ruleCode.Trim()}, which is not an active rule of product {def.ProductCode} on {D(date)}.");
        if (plan.Charges.Count > 0)
            throw Fail(-20985, $"Rule {plan.RuleCode} has charge components; the action \"{def.ActionNameEn}\" posts only the rule's own GL entries.");
        var unknown = plan.Lines.Select(x => x.AmountCode).Where(x => !def.AmountCodes.Contains(x)).Distinct().ToList();
        if (unknown.Count > 0)
            throw Fail(-20986, $"Rule {plan.RuleCode} posts {string.Join(", ", unknown)}, which the action \"{def.ActionNameEn}\" does not provide (it provides {string.Join(", ", def.AmountCodes)}).");
        return (def, plan);
    }

    private async Task<ProductEventPlan> LinkedPlanAsync(ProductActionDefinition def, DateOnly date, CancellationToken ct)
    {
        var link = await (from a in db.Set<AdmProductAction>().AsNoTracking()
                          join p in db.Set<AdmProduct>() on a.ProductId equals p.ProductId
                          where a.ActionCode == def.ActionCode
                          select new { a.ProductEventRuleId, a.IsActive, p.ProductCode }).FirstOrDefaultAsync(ct);
        if (link?.ProductEventRuleId is not { } ruleId || !link.IsActive)
            throw Fail(-20983, $"No product rule is linked to the action \"{def.ActionNameEn}\". Link one on product {def.ProductCode}: Admin > Business Lines > the product's Actions, or Admin > Core Services for a core service.");

        return await rules.PlanOfRuleAsync(ruleId, date, ct)
            ?? throw Fail(-20984, $"The rule linked to \"{def.ActionNameEn}\" on product {link.ProductCode} is inactive or not in effect on {D(date)}.");
    }

    /// <summary>
    /// The rule's lines filled once per part, each part with its own bank account for the rule's bank-account lines; the lines of one
    /// journal on the same account and side are added together (e.g. one credit to customer liability).
    /// </summary>
    public static List<ProductEventPostingLine> Lines(ProductActionDefinition def, ProductEventPlan plan,
        IReadOnlyList<(string? BankAccount, Func<string, decimal?> AmountOf)> parts)
    {
        if (parts.Any(p => p.BankAccount is null) && plan.Lines.Any(l => l.FromBankAccount))
            throw Fail(-20990, $"Rule {plan.RuleCode} posts to a bank account, which the action \"{def.ActionNameEn}\" does not give.");
        return [.. parts.SelectMany(p => ProductEventPosting.Build(plan, l => p.AmountOf(l.AmountCode) ?? 0, p.BankAccount))
            .GroupBy(x => (x.JournalNo, x.Account, Debit: x.Dr != 0))
            .Select(g => g.First() with { Dr = g.Sum(x => x.Dr), Cr = g.Sum(x => x.Cr) })
            .OrderBy(x => x.JournalNo).ThenBy(x => x.Dr == 0).ThenBy(x => x.Account)];
    }

    /// <summary>
    /// Posts lines already built from a rule (e.g. its charges' lines) under the next CAP-{moduleCode} transaction set ID, in the
    /// caller's transaction; returns that ID. Every journal must balance. sourceCode: the journal source instead of the rule's.
    /// </summary>
    public async Task<string> PostLinesAsync(
        ProductEventPlan plan, IReadOnlyList<ProductEventPostingLine> lines, string moduleCode, string title, string costCenter, string businessLine,
        ProductActionDocument doc, CancellationToken ct, string? sourceCode = null)
    {
        if (lines.Count == 0)
            throw Fail(-20987, $"Rule {plan.RuleCode} gives no GL entries for this {doc.DocumentType.ToLowerInvariant().Replace('_', ' ')}.");
        foreach (var j in lines.GroupBy(x => x.JournalNo))
            if (j.Sum(x => x.Dr) != j.Sum(x => x.Cr))
                throw Fail(-20988, $"Journal {j.Key} of rule {plan.RuleCode} is not balanced: debit {j.Sum(x => x.Dr):#,##0.00}, credit {j.Sum(x => x.Cr):#,##0.00}. Check its GL lines.");

        var ts = await tranSetIds.NextAsync(moduleCode, doc.Date, ct);
        var res = await gl.PostTranSetAsync(Payload(title, costCenter, businessLine, doc, ts, sourceCode ?? plan.SourceCode, plan.CategoryCode, plan.RuleCode, lines), ct);
        var r = JsonElement.Parse(res);
        if (Str(r, "status") != "OK")
            throw Fail(-20989, "GL refused the entries: " + Str(r, "message") + " " + FirstError(r));
        return ts;
    }

    internal static string Payload(string title, string costCenter, string businessLine, ProductActionDocument doc, string ts, string source, string category,
        string ruleCode, IReadOnlyList<ProductEventPostingLine> lines)
    {
        var o = new JsonObject
        {
            ["tran_set_id"] = ts,
            ["source"] = source,
            ["category"] = category,
            ["accounting_date"] = D(doc.Date),
        };
        if (!string.IsNullOrWhiteSpace(doc.CurrencyCode))
            o["currency"] = doc.CurrencyCode.Trim();
        o["batch_name"] = title + " - " + doc.DocumentNo;
        o["description"] = doc.Description;
        var js = new JsonArray();
        foreach (var j in lines.GroupBy(x => x.JournalNo).OrderBy(x => x.Key))
        {
            var ls = new JsonArray();
            foreach (var l in j)
            {
                ls.Add(new JsonObject
                {
                    ["company"] = Company,
                    ["branch"] = Branch,
                    ["cost_center"] = costCenter,
                    ["account"] = l.Account,
                    // 230104 is Collection's (the money it holds for the customer): its lines are under COLLECTION whoever's dues it pays (18 Dec 2026)
                    ["business_line"] = l.Account == ColCustomerAccountBook.ReceiptsGlAccount ? ColCustomerAccountBook.BusinessLine : businessLine,
                    ["future1"] = Future,
                    ["future2"] = Future,
                    ["dr"] = l.Dr,
                    ["cr"] = l.Cr,
                    ["description"] = l.Description,
                    ["reference_no"] = ts,
                });
            }

            js.Add(new JsonObject
            {
                ["name"] = doc.DocumentNo + " - " + title + (j.Key > 1 ? " " + j.Key.ToString(CultureInfo.InvariantCulture) : string.Empty),
                ["description"] = doc.Description + " (rule " + ruleCode + ")",
                ["reference_no"] = ts,
                ["source_document_type"] = doc.DocumentType,
                ["source_document_id"] = doc.DocumentId,
                ["source_document_no"] = doc.DocumentNo,
                ["source_transaction_date"] = D(doc.Date),
                ["lines"] = ls,
            });
        }

        o["journals"] = js;
        return o.ToJsonString();
    }

    private static string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static ApexProcessException Fail(int code, string message) => new("ORA" + code.ToString(CultureInfo.InvariantCulture) + ": " + message);

    private static string? Str(JsonElement r, string name) =>
        r.ValueKind == JsonValueKind.Object && r.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()
            : null;

    private static string? FirstError(JsonElement r) =>
        r.TryGetProperty("errors", out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0 ? Str(a[0], "message") : null;
}
