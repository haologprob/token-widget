using TokenWidget.Core.Alerts;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Tests.Alerts;

public class AlertEngineTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
    static readonly Thresholds T = new();
    static readonly DateTimeOffset Reset1 = Now.AddMinutes(40);

    static ToolReading R(double pct, DateTimeOffset? resets = null, ReadingStatus status = ReadingStatus.Ok, string tool = ToolIds.Claude, string label = "5-hour") =>
        new(tool, "me", [new LimitWindow("five_hour", label, pct, resets ?? Reset1)], status, null, Now);

    static AlertEngine Engine(TempDir d) => new(new AlertLedger(d.File("alerts.json")));

    [Fact]
    public void Warn_At80_Once()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var first = e.Evaluate(null, R(82), T, muted: false, Now);
        var second = e.Evaluate(R(82), R(82), T, muted: false, Now);
        Assert.Equal([AlertKind.Warn], first.Select(x => x.Kind));
        Assert.Empty(second);
    }

    [Fact]
    public void Crit_After_Warn_BothFire()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var a = e.Evaluate(null, R(80), T, false, Now);
        var b = e.Evaluate(R(80), R(96), T, false, Now);
        Assert.Equal([AlertKind.Warn, AlertKind.Crit], a.Concat(b).Select(x => x.Kind));
    }

    [Fact]
    public void Reset_AfterWarn_FiresOnce()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var next = Reset1.AddHours(5);
        var a = e.Evaluate(R(85), R(3, next), T, false, Now);
        var b = e.Evaluate(R(85), R(3, next), T, false, Now);
        var ev = Assert.Single(a);
        Assert.Equal((AlertKind.Reset, "Claude Code 5-hour limit reset"), (ev.Kind, ev.Text));
        Assert.Empty(b);
    }

    [Fact]
    public void Reset_Text_Lowercases_Window()
    {
        using var d = new TempDir();
        var ev = Assert.Single(Engine(d).Evaluate(R(90, tool: ToolIds.Codex, label: "Weekly"), R(1, Reset1.AddDays(7), tool: ToolIds.Codex, label: "Weekly"), T, false, Now));
        Assert.Equal("Codex weekly limit reset", ev.Text);
    }

    [Fact]
    public void Reset_WithoutWarn_NoEvent()
    {
        using var d = new TempDir();
        Assert.Empty(Engine(d).Evaluate(R(50), R(3, Reset1.AddHours(5)), T, false, Now));
    }

    [Fact]
    public void Muted_NoEvents()
    {
        using var d = new TempDir();
        Assert.Empty(Engine(d).Evaluate(null, R(99), T, muted: true, Now));
    }

    [Fact]
    public void Ledger_PersistsAcrossInstances()
    {
        using var d = new TempDir();
        Assert.NotEmpty(Engine(d).Evaluate(null, R(82), T, false, Now));
        Assert.Empty(Engine(d).Evaluate(null, R(82), T, false, Now));
    }

    [Fact]
    public void Ledger_PrunesKeysOlderThan30Days()
    {
        using var d = new TempDir();
        var path = d.File("alerts.json");
        Assert.True(new AlertLedger(path).TryRecord("old", Now.AddDays(-31)));
        Assert.True(new AlertLedger(path).TryRecord("old", Now));
    }

    [Fact]
    public void StaleReading_NoEvents()
    {
        using var d = new TempDir();
        Assert.Empty(Engine(d).Evaluate(null, R(99, status: ReadingStatus.Stale), T, false, Now));
    }

    [Fact]
    public void CritText_Exact()
    {
        using var d = new TempDir();
        var crit = Engine(d).Evaluate(null, R(95), T, false, Now).Single(x => x.Kind == AlertKind.Crit);
        Assert.Equal("Claude Code: 5-hour limit 95% used — resets in 40m", crit.Text);
        Assert.Equal(("me", "five_hour"), (crit.Account, crit.WindowId));
    }

    [Fact]
    public void NewPeriod_CanWarnAgain()
    {
        using var d = new TempDir();
        var e = Engine(d);
        Assert.NotEmpty(e.Evaluate(null, R(82), T, false, Now));
        Assert.Contains(e.Evaluate(R(82), R(82, Reset1.AddHours(5)), T, false, Now), x => x.Kind == AlertKind.Warn);
    }

    [Fact]
    public void ResetTimeDrift_WithoutUsageDrop_NoResetEvent()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var events = e.Evaluate(R(84), R(84, Reset1.AddSeconds(30)), T, false, Now)
            .Concat(e.Evaluate(R(84, Reset1.AddSeconds(30)), R(85, Reset1.AddMinutes(1)), T, false, Now));
        Assert.DoesNotContain(events, x => x.Kind == AlertKind.Reset);
    }

    [Fact]
    public void Warn_ResetTimeJitterOfSeconds_StillOnce()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var a = e.Evaluate(null, R(82, Reset1.AddSeconds(3)), T, false, Now);
        var b = e.Evaluate(R(82, Reset1.AddSeconds(3)), R(82, Reset1.AddSeconds(9)), T, false, Now);
        Assert.Single(a);
        Assert.Empty(b);
    }

    [Fact]
    public void Warn_ResetJitterAcrossMinuteBoundary_StillOnce()
    {
        using var d = new TempDir();
        var e = Engine(d);
        var hour = new DateTimeOffset(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);
        Assert.Single(e.Evaluate(null, R(82, hour.AddMilliseconds(-100)), T, false, Now));
        Assert.Empty(e.Evaluate(R(82, hour.AddMilliseconds(-100)), R(82, hour.AddMilliseconds(100)), T, false, Now));
    }
}
