using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;

namespace TokenWidget.Core.Tests.Shell;

public class TabSummaryTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    static readonly Thresholds T = new();

    static ToolReading R(string id, ReadingStatus status, params double[] pcts) =>
        new(id, "me", pcts.Select((p, i) => new LimitWindow($"w{i}", $"W{i}", p, Now.AddHours(1))).ToList(), status, null, Now);

    static Dictionary<string, ToolReading> Map(params ToolReading[] rs) => rs.ToDictionary(r => r.ToolId);

    [Fact]
    public void ClosestLimit_IsHighestWindow()
    {
        var row = Assert.Single(TabSummary.Rows([ToolIds.Claude], Map(R(ToolIds.Claude, ReadingStatus.Ok, 36, 82)), T));
        Assert.Equal((82d, UsageLevel.Warn, false), (row.Percent!.Value, row.Level, row.Dim));
    }

    [Fact]
    public void Crit_AtThreshold() =>
        Assert.Equal(UsageLevel.Crit, TabSummary.Rows([ToolIds.Codex], Map(R(ToolIds.Codex, ReadingStatus.Ok, 95)), T)[0].Level);

    [Fact]
    public void StaleWithNumbers_IsDim()
    {
        var row = TabSummary.Rows([ToolIds.Claude], Map(R(ToolIds.Claude, ReadingStatus.Stale, 40)), T)[0];
        Assert.Equal((40d, true), (row.Percent!.Value, row.Dim));
    }

    [Fact]
    public void SignedOut_NoNumbers()
    {
        var row = TabSummary.Rows([ToolIds.Antigravity], Map(R(ToolIds.Antigravity, ReadingStatus.SignedOut)), T)[0];
        Assert.Null(row.Percent);
        Assert.True(row.Dim);
    }

    [Fact]
    public void NoReadingYet_NoNumbers()
    {
        var row = TabSummary.Rows([ToolIds.Antigravity], Map(), T)[0];
        Assert.Null(row.Percent);
        Assert.True(row.Dim);
    }

    [Fact]
    public void KeepsToolOrder()
    {
        var rows = TabSummary.Rows([ToolIds.Codex, ToolIds.Claude],
            Map(R(ToolIds.Claude, ReadingStatus.Ok, 10), R(ToolIds.Codex, ReadingStatus.Ok, 20), R(ToolIds.Antigravity, ReadingStatus.Ok, 30)), T);
        Assert.Equal([ToolIds.Codex, ToolIds.Claude], rows.Select(r => r.ToolId));
    }

    [Fact]
    public void OverLimit_KeepsValue()
    {
        var row = TabSummary.Rows([ToolIds.Codex], Map(R(ToolIds.Codex, ReadingStatus.Ok, 104)), T)[0];
        Assert.Equal((104d, UsageLevel.Crit), (row.Percent!.Value, row.Level));
    }
}
