using System.Text.Json;
using Capitra.Application.Modules.Adm.Products;
using Capitra.Application.Modules.Fct;
using Xunit;

namespace Capitra.Tests.Col;

/// <summary>A payment of dues from the money Collection holds (230104): the 230104 line under COLLECTION, the due's lines under the due's business line.</summary>
public sealed class ColBusinessLineTests
{
    [Fact]
    public void Line_on_230104_is_posted_under_collection_the_others_under_the_transaction_business_line()
    {
        var doc = new ProductActionDocument("LND_RECEIPT", "31", "LN-2026-0000031", new DateOnly(2026, 12, 18), "EGP", "Finance LN-2026-0000031: bills paid");
        var lines = new List<ProductEventPostingLine>
        {
            new(1, ColCustomerAccountBook.ReceiptsGlAccount, 10_000m, 0, "Paid from the customer's receipts"),
            new(1, "120801", 0, 9_280m, "Principal paid"),
            new(1, "120804", 0, 720m, "Interest paid"),
        };
        var json = JsonDocument.Parse(ProductActionPosting.Payload("Finance payment", "3100", "CONSUMER_FINANCE", doc, "TS-1", "LND", "RECEIPT", "LND_RECEIPT", lines));
        var posted = json.RootElement.EnumerateObject().First(p => p.Value.ValueKind == JsonValueKind.Array).Value
            .EnumerateArray().SelectMany(j => j.GetProperty("lines").EnumerateArray())
            .ToDictionary(l => l.GetProperty("account").GetString()!, l => l.GetProperty("business_line").GetString());

        Assert.Equal("COLLECTION", posted[ColCustomerAccountBook.ReceiptsGlAccount]);
        Assert.Equal("CONSUMER_FINANCE", posted["120801"]);
        Assert.Equal("CONSUMER_FINANCE", posted["120804"]);
    }
}
