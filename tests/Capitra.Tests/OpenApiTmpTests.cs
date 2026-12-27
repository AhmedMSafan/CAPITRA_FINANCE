using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace Capitra.Tests;
public class OpenApiTmpTests
{
    [Fact]
    public async Task Doc()
    {
        using var f = new CapitraApiFactory().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        var p = f.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        try { await p.GetOpenApiDocumentAsync(); }
        catch (Exception e) { Assert.Fail(e.ToString()); }
    }
}
