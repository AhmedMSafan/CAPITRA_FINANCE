using Capitra.Application.Modules.Fct;

namespace Capitra.Tests.Col;

public sealed class ColPhase3Tests
{
    [Theory]
    [InlineData("29001010112345", "01")]
    [InlineData("30105152112345", "21")]
    [InlineData("2900101011234", null)]
    [InlineData("2900101A112345", null)]
    [InlineData(null, null)]
    public void The_governorate_comes_from_digits_8_and_9_of_the_national_id(string? nationalId, string? expected) =>
        Assert.Equal(expected, ColPhase3Service.GovernorateOf(nationalId));

    [Fact]
    public void Every_governorate_code_has_two_digits_and_a_name() =>
        Assert.All(ColPhase3Service.Governorates, g => { Assert.Equal(2, g.Code.Length); Assert.False(string.IsNullOrWhiteSpace(g.Name)); });
}
