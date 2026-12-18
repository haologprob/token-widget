using TokenWidget.Core.Format;

namespace TokenWidget.Core.Tests.Format;

public class UsedTextTests
{
    [Theory]
    [InlineData(77.4, "77% used")]
    [InlineData(0, "0% used")]
    [InlineData(99.6, "100% used")]
    public void Value_SaysUsed(double pct, string expected) => Assert.Equal(expected, UsedText.Value(pct));

    [Fact]
    public void Tip_NamesToolAndSaysUsed()
    {
        Assert.Equal("Claude Code: 77% used", UsedText.Tip("Claude Code", 77.4));
        Assert.Equal("Antigravity: no numbers yet", UsedText.Tip("Antigravity", null));
    }
}
