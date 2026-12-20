using AutoWorkshop.Api.Services;

namespace AutoWorkshop.Tests;

public class KavenegarMobileTests
{
    [Theory]
    [InlineData("09123456789", "09123456789")]
    [InlineData("+989123456789", "09123456789")]
    [InlineData("00989123456789", "09123456789")]
    [InlineData("۰۹۱۲۳۴۵۶۷۸۹", "09123456789")]
    public void NormalizesIranianMobile(string raw, string expected)
        => Assert.Equal(expected, KavenegarSmsSender.NormalizeIranianMobile(raw));

    [Theory]
    [InlineData("12345")]
    [InlineData("06123456789")]
    [InlineData("+31612345678")]
    public void RejectsInvalidOrNonIranianMobile(string raw)
        => Assert.Throws<InvalidOperationException>(() => KavenegarSmsSender.NormalizeIranianMobile(raw));
}
