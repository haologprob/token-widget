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
