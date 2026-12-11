using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class PaneRoundnessTests
{
    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(22, 22)]
    [InlineData(40, 40)]
    [InlineData(999, 40)]
    public void Clamp_KeepsValueWithinZeroToForty(double input, double expected) =>
        Assert.Equal(expected, PaneRoundness.Clamp(input));

    [Theory]
    [InlineData(22, 2, 20)]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 0)]
    [InlineData(40, 2, 38)]
    public void Inset_NeverGoesNegative(double outer, double inset, double expected) =>
        Assert.Equal(expected, PaneRoundness.Inset(outer, inset));

    [Theory]
    [InlineData("22", true, 22)]
    [InlineData("0", true, 0)]
    [InlineData("999", true, 40)]
    [InlineData("-5", true, 0)]
    [InlineData("", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData(null, false, 0)]
    [InlineData("NaN", false, 0)]
    [InlineData("Infinity", false, 0)]
    [InlineData("-Infinity", false, 0)]
    public void TryParse_ClampsValidNumbersAndRejectsNonNumbers(string? text, bool expectedResult, double expectedValue)
    {
        var result = PaneRoundness.TryParse(text, out var value);
        Assert.Equal(expectedResult, result);
        Assert.Equal(expectedValue, value);
    }
}
