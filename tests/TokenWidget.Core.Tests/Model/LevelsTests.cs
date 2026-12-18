using TokenWidget.Core.Model;

namespace TokenWidget.Core.Tests.Model;

public class LevelsTests
{
    [Theory]
    [InlineData(79.9, UsageLevel.Ok)]
    [InlineData(80, UsageLevel.Warn)]
    [InlineData(94.9, UsageLevel.Warn)]
    [InlineData(95, UsageLevel.Crit)]
    [InlineData(100, UsageLevel.Crit)]
    public void Levels_DefaultThresholds(double pct, UsageLevel expected) => Assert.Equal(expected, Levels.Of(pct, new Thresholds()));

    [Fact]
    public void ToolIds_DisplayNames()
    {
        Assert.Equal("Claude Code", ToolIds.DisplayName(ToolIds.Claude));
        Assert.Equal("Codex", ToolIds.DisplayName(ToolIds.Codex));
        Assert.Equal("Antigravity", ToolIds.DisplayName(ToolIds.Antigravity));
        Assert.Equal([ToolIds.Claude, ToolIds.Codex, ToolIds.Antigravity], ToolIds.All);
    }

    [Fact]
    public void Fail_HasNoWindows()
    {
        var now = DateTimeOffset.UnixEpoch;
        var r = ToolReading.Fail(ToolIds.Codex, ReadingStatus.SignedOut, "x", now);
        Assert.Empty(r.Windows);
        Assert.Equal(ReadingStatus.SignedOut, r.Status);
        Assert.Equal("x", r.Message);
    }
}
