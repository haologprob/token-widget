using TokenWidget.Core.Model;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests.Storage;

public class ReadingCacheTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    static ToolReading Ok(string tool, string? account, double pct, DateTimeOffset at) =>
        new(tool, account, [new LimitWindow("five_hour", "5-hour", pct, at.AddHours(2))], ReadingStatus.Ok, null, at);

    [Fact]
    public void Cache_RoundTrip()
    {
        using var d = new TempDir();
        var cache = new ReadingCache(new AppPaths(d.Path));
        cache.Upsert(Ok("claude", "me@x", 72, T0));
        var back = new ReadingCache(new AppPaths(d.Path)).Load();
        var r = Assert.Single(back);
        Assert.Equal("claude", r.ToolId);
        Assert.Equal("me@x", r.Account);
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Equal(72, r.Windows[0].UsedPercent);
        Assert.Equal(T0.AddHours(2), r.Windows[0].ResetsAt);
        Assert.Equal(T0, r.CapturedAt);
    }

    [Fact]
    public void Cache_KeepsReadingsPerAccount()
    {
        using var d = new TempDir();
        var cache = new ReadingCache(new AppPaths(d.Path));
        cache.Upsert(Ok("claude", "personal", 10, T0));
        cache.Upsert(Ok("claude", "work", 20, T0.AddMinutes(5)));
        cache.Upsert(Ok("claude", "personal", 30, T0.AddMinutes(1)));
        var all = new ReadingCache(new AppPaths(d.Path)).Load();
        Assert.Equal(2, all.Count);
        Assert.Equal(30, all.Single(r => r.Account == "personal").Windows[0].UsedPercent);
        Assert.Equal("work", ReadingCache.Latest(all, "claude")!.Account);
    }

    [Fact]
    public void Merge_FreshOk_WinsOutright()
    {
        var prev = Ok("codex", "a", 10, T0);
        var fresh = Ok("codex", "a", 50, T0.AddMinutes(5));
        Assert.Same(fresh, ReadingCache.Merge(prev, fresh));
    }

    [Fact]
    public void Merge_FreshStale_KeepsPreviousWindowsAndTime()
    {
        var prev = Ok("codex", "a", 10, T0);
        var fresh = ToolReading.Fail("codex", ReadingStatus.Stale, "Open Codex to refresh its login", T0.AddMinutes(5));
        var m = ReadingCache.Merge(prev, fresh);
        Assert.Equal(ReadingStatus.Stale, m.Status);
        Assert.Equal("Open Codex to refresh its login", m.Message);
        Assert.Equal(prev.Windows, m.Windows);
        Assert.Equal(T0, m.CapturedAt);
        Assert.Equal("a", m.Account);
    }

    [Fact]
    public void Merge_NoPrevious_ReturnsFresh()
    {
        var fresh = ToolReading.Fail("codex", ReadingStatus.Error, "x", T0);
        Assert.Same(fresh, ReadingCache.Merge(null, fresh));
    }

    [Fact]
    public void Merge_NewerStaleReadingWithNumbers_KeepsItsNumbers()
    {
        var t0 = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        var prev = new ToolReading("codex", "me", [new LimitWindow("primary", "5-hour", 40, null)], ReadingStatus.Ok, null, t0);
        var fromLog = new ToolReading("codex", null, [new LimitWindow("primary", "5-hour", 99, null)], ReadingStatus.Stale, "Open Codex to refresh its login", t0.AddMinutes(30));
        var m = ReadingCache.Merge(prev, fromLog);
        Assert.Equal((99.0, ReadingStatus.Stale, "me"), (m.Windows[0].UsedPercent, m.Status, m.Account));

        var olderLog = fromLog with { CapturedAt = t0.AddMinutes(-30) };
        Assert.Equal(40.0, ReadingCache.Merge(prev, olderLog).Windows[0].UsedPercent);
    }

    [Fact]
    public void Load_LockedFile_ReturnsEmpty()
    {
        using var d = new TempDir();
        var paths = new AppPaths(d.Path);
        File.WriteAllText(paths.Cache, "[]");
        using var hold = new FileStream(paths.Cache, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Empty(new ReadingCache(paths).Load());
    }
}
