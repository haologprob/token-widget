using TokenWidget.Core.Model;
using TokenWidget.Core.Sources.Claude;

namespace TokenWidget.Core.Tests.Sources;

public class ClaudeStatusLineSourceTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    static long In(TimeSpan t) => Now.Add(t).ToUnixTimeSeconds();

    static Task<ToolReading> Read(TempDir d, bool connected, StatusLineHandoff? h = null)
    {
        var path = d.File("claude-statusline.json");
        if (h is not null) StatusLine.Write(path, h);
        return new ClaudeStatusLineSource(path, () => connected, () => Now).ReadAsync(CancellationToken.None);
    }

    static StatusLineHandoff At(TimeSpan ago, params HandoffWindow[] w) => new(Now - ago, "2.1.348", [.. w]);

    [Fact]
    public async Task ToolId_IsClaude()
    {
        using var d = new TempDir();
        Assert.Equal(ToolIds.Claude, new ClaudeStatusLineSource(d.File("x"), () => true, () => Now).ToolId);
        Assert.Equal(ToolIds.Claude, (await Read(d, true)).ToolId);
    }

    [Fact]
    public async Task NotConnected_NoFile_SignedOut()
    {
        using var d = new TempDir();
        var r = await Read(d, connected: false);
        Assert.Equal(ReadingStatus.SignedOut, r.Status);
        Assert.Equal("Connect Claude Code in Settings", r.Message);
        Assert.Empty(r.Windows);
    }

    [Fact]
    public async Task NotConnected_WithOldFile_StillAsksToConnect()
    {
        using var d = new TempDir();
        var r = await Read(d, connected: false, At(TimeSpan.FromMinutes(1), new HandoffWindow("five_hour", 10, In(TimeSpan.FromHours(1)))));
        Assert.Equal(ReadingStatus.SignedOut, r.Status);
        Assert.Equal("Connect Claude Code in Settings", r.Message);
    }

    [Fact]
    public async Task Connected_NoFile_Unavailable()
    {
        using var d = new TempDir();
        var r = await Read(d, connected: true);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Use Claude Code in a terminal to see your limits", r.Message);
    }

    [Fact]
    public async Task EmptyWindows_SaysItIsWaiting()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromMinutes(1)));
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Waiting for Claude's next reply (Pro/Max only)", r.Message);
    }

    [Fact]
    public async Task Fresh_Ok_WithLabelsAndResets()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromMinutes(10),
            new HandoffWindow("five_hour", 23.5, In(TimeSpan.FromHours(2))),
            new HandoffWindow("seven_day", 41.2, In(TimeSpan.FromDays(3)))));
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Null(r.Message);
        Assert.Equal(["5-hour", "Weekly"], r.Windows.Select(w => w.Label));
        Assert.Equal([23.5, 41.2], r.Windows.Select(w => w.UsedPercent));
        Assert.Equal(Now.AddHours(2), r.Windows[0].ResetsAt);
        Assert.Equal(Now.AddMinutes(-10), r.CapturedAt);
    }

    [Fact]
    public async Task Exactly15Minutes_StillOk()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromMinutes(15), new HandoffWindow("five_hour", 5, In(TimeSpan.FromHours(2)))));
        Assert.Equal(ReadingStatus.Ok, r.Status);
    }

    [Fact]
    public async Task Old_Stale_KeepsNumbers()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromHours(2), new HandoffWindow("five_hour", 23.5, In(TimeSpan.FromHours(2)))));
        Assert.Equal(ReadingStatus.Stale, r.Status);
        Assert.Equal("Updates when you use Claude Code in a terminal", r.Message);
        Assert.Equal(23.5, Assert.Single(r.Windows).UsedPercent);
    }

    [Fact]
    public async Task PassedReset_ShowsZeroAndUnknownReset()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromMinutes(5),
            new HandoffWindow("five_hour", 88, In(TimeSpan.FromMinutes(-1))),
            new HandoffWindow("seven_day", 40, In(TimeSpan.FromDays(2)))));
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Equal("Reset · updates when you use Claude Code in a terminal", r.Message);
        Assert.Equal(0, r.Windows[0].UsedPercent);
        Assert.Null(r.Windows[0].ResetsAt);
        Assert.Equal(40, r.Windows[1].UsedPercent);
    }

    [Fact]
    public async Task SpendWindow_LabelledSpend_Over100Kept()
    {
        using var d = new TempDir();
        var r = await Read(d, true, At(TimeSpan.FromMinutes(1), new HandoffWindow("spend_limit", 112, In(TimeSpan.FromDays(9)), 56, 50, "monthly")));
        var w = Assert.Single(r.Windows);
        Assert.Equal("Spend", w.Label);
        Assert.Equal(112, w.UsedPercent);
    }

    [Fact]
    public async Task CorruptFile_ReadsAsNoFile()
    {
        using var d = new TempDir();
        File.WriteAllText(d.File("claude-statusline.json"), "{\"capt");
        var r = await Read(d, connected: true);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Use Claude Code in a terminal to see your limits", r.Message);
    }
}
