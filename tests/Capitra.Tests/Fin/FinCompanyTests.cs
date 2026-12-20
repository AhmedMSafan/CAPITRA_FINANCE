using Capitra.Application.Modules.Fin;
using Capitra.Domain.Modules.Fin;
using Xunit;

namespace Capitra.Tests.Fin;

/// <summary>Company profile: what the FRA still needs for a stake, and which logo files are accepted.</summary>
public sealed class FinCompanyTests
{
    [Theory]
    [InlineData(60, "APPROVED", null)]
    [InlineData(25, "NOTIFIED", "APPROVAL")]
    [InlineData(10, "NONE", "APPROVAL")]
    [InlineData(8, "NOTIFIED", null)]
    [InlineData(7, "NONE", "NOTICE")]
    [InlineData(4.99, "NONE", null)]
    public void A_stake_needs_the_FRA_notice_from_5_and_its_approval_from_10(decimal share, string status, string? needed) =>
        Assert.Equal(needed, FinCompanyService.FraNeeded(new FinShareholder { SharePct = share, FraStatusCode = status }, 5, 10));

    [Fact]
    public void Only_png_jpeg_and_webp_logos_are_accepted()
    {
        Assert.Equal("image/png", FinCompanyService.ImageType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
        Assert.Equal("image/jpeg", FinCompanyService.ImageType([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal("image/webp", FinCompanyService.ImageType("RIFF\0\0\0\0WEBP"u8.ToArray()));
        Assert.Null(FinCompanyService.ImageType("<svg xmlns='http://www.w3.org/2000/svg'></svg>"u8.ToArray()));
    }
}
