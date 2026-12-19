using TokenWidget.Core.Model;
using TokenWidget.Core.Sources.Codex;

namespace TokenWidget.Core.Tests.Sources;

public class CodexTests
{
    static readonly DateTimeOffset Now = new(2026, 1, 14, 10, 0, 0, TimeSpan.Zero);

    /// <summary>The newest rate-limit line in the fixture.</summary>
    static readonly DateTimeOffset LogNewest = new(2026, 1, 14, 12, 0, 10, TimeSpan.Zero);

    /// <summary>A Codex home with a real-looking login file (which must never be read) and, optionally, a session log.</summary>
    static string Home(TempDir d, bool withLog = false)
    {
        File.WriteAllText(d.File("auth.json"), """{"auth_mode":"chatgpt","tokens":{"access_token":"secret-token","account_id":"acct-1","refresh_token":"r"}}""");
        if (withLog)
        {
            var dir = Path.Combine(d.Path, "sessions", "2026", "01", "14");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "rollout-a.jsonl"), Fixture.Read("codex-session.jsonl"));
        }
        return d.Path;
    }

    static Task<ToolReading> Read(string home, DateTimeOffset now) => new CodexSource(home, () => now).ReadAsync(CancellationToken.None);

    [Theory]
    [InlineData(18000, "5-hour")]
    [InlineData(604800, "Weekly")]
    [InlineData(2592000, "Monthly")]
    public void Label_FromWindowSeconds(int seconds, string label) => Assert.Equal(label, CodexUsageParser.Label(seconds));

    [Fact]
    public void SessionLog_ReadsLastRateLimits()
    {
        using var d = new TempDir();
        Home(d, withLog: true);
        var got = CodexSessionLogReader.ReadLatest(Path.Combine(d.Path, "sessions"), Now);
        Assert.NotNull(got);
        Assert.Equal([64.0, 22.0], got.Value.Windows.Select(x => x.UsedPercent));
        Assert.Equal(["5-hour", "Weekly"], got.Value.Windows.Select(x => x.Label));
        Assert.Equal(LogNewest, got.Value.CapturedAt);
    }

    static (IReadOnlyList<LimitWindow> Windows, DateTimeOffset CapturedAt)? ReadLog(TempDir d, string text)
    {
        Directory.CreateDirectory(Path.Combine(d.Path, "sessions"));
        File.WriteAllText(Path.Combine(d.Path, "sessions", "rollout-a.jsonl"), text);
        return CodexSessionLogReader.ReadLatest(Path.Combine(d.Path, "sessions"), Now);
    }

    static string Filler(int length) => $$"""{"type":"response_item","payload":"{{new string('x', length)}}"}""" + "\n";

    /// <summary>A busy session's log reaches tens of MB. Reading it whole took about 200 MB on every check.</summary>
    [Fact]
    public void LongLog_ReadsOnlyTheEnd()
    {
        using var d = new TempDir();
        var text = string.Concat(Enumerable.Repeat(Filler(10_000), 1_000)) + Fixture.Read("codex-session.jsonl");
        ReadLog(d, text); // the first call also pays for one-time setup
        var before = GC.GetAllocatedBytesForCurrentThread();
        var got = CodexSessionLogReader.ReadLatest(Path.Combine(d.Path, "sessions"), Now);
        var used = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal([64.0, 22.0], got!.Value.Windows.Select(x => x.UsedPercent));
        Assert.True(used < 500_000, $"allocated {used:N0} bytes for a {text.Length:N0}-byte log");
    }

    /// <summary>Limits can sit anywhere before the end, and lines and block edges fall wherever they fall.</summary>
    [Theory]
    [InlineData(1, 100)]
    [InlineData(1, 65_000)]
    [InlineData(1, 65_536)]
    [InlineData(1, 300_000)]
    [InlineData(1, 3_000_000)]
    [InlineData(40, 9_999)]
    [InlineData(500, 1_000)]
    public void LimitsFarFromTheEnd_AreFound(int lines, int length)
    {
        using var d = new TempDir();
        var filler = string.Concat(Enumerable.Repeat(Filler(length), lines));
        var got = ReadLog(d, filler + Fixture.Read("codex-session.jsonl").TrimEnd() + "\n" + filler);
        Assert.Equal([64.0, 22.0], got!.Value.Windows.Select(x => x.UsedPercent));
        Assert.Equal(LogNewest, got.Value.CapturedAt);
    }

    /// <summary>The log is read in 64 KB blocks from its end, so put the edge of the first block all over the limits line.</summary>
    [Fact]
    public void LimitsLine_FoundWhereverABlockEdgeCutsIt()
    {
        using var d = new TempDir();
        var line = Fixture.Read("codex-session.jsonl").Split('\n')[0].TrimEnd() + "\n";
        int wrapper = Filler(0).Length;
        for (int cut = -1; cut <= line.Length + 1; cut += cut is > 2 && cut < line.Length - 12 ? 9 : 1)
            Assert.Equal(61.0, ReadLog(d, line + Filler(65_536 + cut - line.Length - wrapper))!.Value.Windows[0].UsedPercent);
    }

    /// <summary>Codex may be in the middle of writing the last line.</summary>
    [Fact]
    public void HalfWrittenLastLine_UsesTheOneBefore()
    {
        using var d = new TempDir();
        var lines = Fixture.Read("codex-session.jsonl").Split('\n');
        Assert.Equal(61.0, ReadLog(d, lines[0] + "\r\n" + lines[1][..120])!.Value.Windows[0].UsedPercent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("{\"type\":\"event_msg\"}\n")]
    public void LogWithoutLimits_IsNull(string text)
    {
        using var d = new TempDir();
        Assert.Null(ReadLog(d, text));
    }

    [Fact]
    public async Task ToolId_IsCodex()
    {
        using var d = new TempDir();
        Assert.Equal(ToolIds.Codex, (await Read(Home(d), Now)).ToolId);
    }

    [Fact]
    public async Task NoLogs_Unavailable_EvenWithALogin()
    {
        using var d = new TempDir();
        var r = await Read(Home(d), Now);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Use Codex once to see your limits", r.Message);
        Assert.Empty(r.Windows);
    }

    [Fact]
    public async Task FreshSnapshot_Ok()
    {
        using var d = new TempDir();
        var r = await Read(Home(d, withLog: true), LogNewest.AddMinutes(5));
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Null(r.Message);
        Assert.Equal([64.0, 22.0], r.Windows.Select(w => w.UsedPercent));
        Assert.Equal(LogNewest, r.CapturedAt);
    }

    [Fact]
    public async Task OldSnapshot_Stale_KeepsNumbers()
    {
        using var d = new TempDir();
        var r = await Read(Home(d, withLog: true), LogNewest.AddHours(3));
        Assert.Equal(ReadingStatus.Stale, r.Status);
        Assert.Equal("Updates when you use Codex", r.Message);
        Assert.Equal([64.0, 22.0], r.Windows.Select(w => w.UsedPercent));
    }

    [Fact]
    public void DefaultHome_HonoursCodexHome()
    {
        var old = Environment.GetEnvironmentVariable("CODEX_HOME");
        try
        {
            Environment.SetEnvironmentVariable("CODEX_HOME", @"D:\x\codex");
            Assert.Equal(@"D:\x\codex", CodexSource.DefaultHome);
            Environment.SetEnvironmentVariable("CODEX_HOME", null);
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex"), CodexSource.DefaultHome);
        }
        finally { Environment.SetEnvironmentVariable("CODEX_HOME", old); }
    }
}
