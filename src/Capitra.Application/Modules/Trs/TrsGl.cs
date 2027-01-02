using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Capitra.Application.Common.Exceptions;
using Capitra.Application.Modules.Apex;
using Capitra.Application.Modules.Gl.Journals;

namespace Capitra.Application.Modules.Trs;

/// <summary>One GL line of a Treasury entry.</summary>
public sealed record TrsGlLine(string Account, decimal Dr, decimal Cr, string Description);

/// <summary>One journal of a Treasury entry (e.g. one per bank), with the document it comes from.</summary>
public sealed record TrsGlJournal(string Name, string Description, string DocumentType, string DocumentId, string DocumentNo, IReadOnlyList<TrsGlLine> Lines);

/// <summary>
/// Posts a Treasury entry to the GL (agreed with Ahmed, 10-11 Dec 2026): the next CAP-TRS-{year}-{number} transaction set, source TREASURY,
/// company 01, branch HQ, cost centre 3100, business line TREASURY. Runs in the caller's transaction; any refusal raises an error in words.
/// </summary>
public static class TrsGl
{
    public static async Task<string> PostAsync(GlTranSetIds tranSetIds, GlPostingApi gl, string category, DateOnly date, string currency, string batchName,
        string description, IReadOnlyList<TrsGlJournal> journals, string nothingWas, CancellationToken cancellationToken,
        string source = "TREASURY", string sequence = "TRS")
    {
        try
        {
            var ts = await tranSetIds.NextAsync(sequence, date, cancellationToken);
            var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var js = new JsonArray();
            foreach (var j in journals)
            {
                var lines = new JsonArray();
                foreach (var l in j.Lines)
                    lines.Add(new JsonObject
                    {
                        ["company"] = "01", ["branch"] = "HQ", ["cost_center"] = "3100", ["account"] = l.Account, ["business_line"] = "TREASURY",
                        ["future1"] = "000", ["future2"] = "000", ["dr"] = l.Dr, ["cr"] = l.Cr, ["description"] = l.Description, ["reference_no"] = ts,
                    });
                js.Add(new JsonObject
                {
                    ["name"] = j.Name, ["description"] = j.Description, ["reference_no"] = ts, ["source_document_type"] = j.DocumentType,
                    ["source_document_id"] = j.DocumentId, ["source_document_no"] = j.DocumentNo, ["source_transaction_date"] = day, ["lines"] = lines,
                });
            }
            var payload = new JsonObject
            {
                ["tran_set_id"] = ts, ["source"] = source, ["category"] = category, ["accounting_date"] = day, ["currency"] = currency,
                ["batch_name"] = batchName, ["description"] = description, ["journals"] = js,
            };
            var res = JsonElement.Parse(await gl.PostTranSetAsync(payload.ToJsonString(), cancellationToken));
            if (Str(res, "status") != "OK")
                throw new BusinessRuleException($"GL refused the entry, nothing was {nothingWas}: " + GlPostingApi.CleanMessage(Str(res, "message") + " " + FirstError(res)));
            return ts;
        }
        catch (ApexProcessException ex)
        {
            throw new BusinessRuleException($"GL posting failed, nothing was {nothingWas}: " + GlPostingApi.CleanMessage(ex.Message));
        }
    }

    private static string? Str(JsonElement r, string name) =>
        r.ValueKind == JsonValueKind.Object && r.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()
            : null;

    private static string? FirstError(JsonElement r) =>
        r.TryGetProperty("errors", out var a) && a.ValueKind == JsonValueKind.Array && a.GetArrayLength() > 0 ? Str(a[0], "message") : null;
}
