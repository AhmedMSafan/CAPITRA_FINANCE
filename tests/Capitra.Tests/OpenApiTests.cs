using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Capitra.Tests;

/// <summary>The Swagger page (development) needs the OpenAPI description to build: a DTO the generator cannot describe breaks it (28 Dec 2026).</summary>
public class OpenApiTests
{
    [Fact]
    public async Task The_OpenApi_description_builds()
    {
        using var factory = new CapitraApiFactory().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        var provider = factory.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var document = await provider.GetOpenApiDocumentAsync();
        Assert.NotEmpty(document.Paths);
    }
}
