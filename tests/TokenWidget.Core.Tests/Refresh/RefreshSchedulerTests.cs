using TokenWidget.Core.Model;
using TokenWidget.Core.Refresh;
using TokenWidget.Core.Sources;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests.Refresh;

public class RefreshSchedulerTests
{
    static DateTimeOffset now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    sealed class FakeSource(string id, Func<CancellationToken, Task<ToolReading>> read) : IUsageSource
    {
        public int Calls;
        public string ToolId => id;
        public Task<ToolReading> ReadAsync(CancellationToken ct) { Interlocked.Increment(ref Calls); return read(ct); }
    }

    static ToolReading Ok(string id, double pct) =>
        new(id, "me", [new LimitWindow("w", "5-hour", pct, now.AddHours(1))], ReadingStatus.Ok, null, now);

    static FakeSource Fixed(string id, double pct = 10) => new(id, _ => Task.FromResult(Ok(id, pct)));

    static (RefreshScheduler S, ReadingCache Cache) Make(TempDir d, IReadOnlyList<IUsageSource> sources, Func<string, bool>? enabled = null, int timeoutMs = 15000)
    {
        var cache = new ReadingCache(new AppPaths(d.Path));
        return (new RefreshScheduler(sources, cache, () => now, enabled, TimeSpan.FromMilliseconds(timeoutMs)), cache);
    }

    [Fact]
    public async Task RefreshAll_UpdatesEveryEnabledSource()
    {
        using var d = new TempDir();
        var (s, cache) = Make(d, [Fixed(ToolIds.Claude), Fixed(ToolIds.Codex)]);
        var changed = new List<string>();
        s.ReadingChanged += (_, cur) => { lock (changed) changed.Add(cur.ToolId); };
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal([ToolIds.Claude, ToolIds.Codex], changed.Order());
        Assert.Equal(2, s.Current.Count);
        Assert.Equal(2, cache.Load().Count);
    }

    [Fact]
    public async Task HungSource_DoesNotDelayOthers()
    {
        using var d = new TempDir();
        var hung = new FakeSource(ToolIds.Antigravity, _ => new TaskCompletionSource<ToolReading>().Task); // never completes, ignores the token
        var (s, _) = Make(d, [hung, Fixed(ToolIds.Claude), Fixed(ToolIds.Codex)], timeoutMs: 1500);
        var othersDone = new TaskCompletionSource();
        var seen = 0;
        s.ReadingChanged += (_, cur) => { if (cur.ToolId != ToolIds.Antigravity && Interlocked.Increment(ref seen) == 2) othersDone.TrySetResult(); };

        var all = s.RefreshAllAsync(force: true, CancellationToken.None);
        await othersDone.Task.WaitAsync(TimeSpan.FromMilliseconds(1000));
        Assert.False(all.IsCompleted);
        await all.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((ReadingStatus.Error, "Timed out"), (s.Current[ToolIds.Antigravity].Status, s.Current[ToolIds.Antigravity].Message));
    }

    [Fact]
    public async Task PanelOpen_SkipsToolsRefreshedWithin60s()
    {
        using var d = new TempDir();
        var claude = Fixed(ToolIds.Claude);
        var (s, _) = Make(d, [claude]);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        now = now.AddSeconds(30);
        await s.OnPanelOpenedAsync(CancellationToken.None);
        Assert.Equal(1, claude.Calls);
        now = now.AddSeconds(31);
        await s.OnPanelOpenedAsync(CancellationToken.None);
        Assert.Equal(2, claude.Calls);
    }

    [Fact]
    public async Task Force_RefreshesAll()
    {
        using var d = new TempDir();
        var claude = Fixed(ToolIds.Claude);
        var (s, _) = Make(d, [claude]);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal(2, claude.Calls);
    }

    [Fact]
    public async Task Resume_TriggersImmediateRefresh()
    {
        using var d = new TempDir();
        var claude = Fixed(ToolIds.Claude);
        var (s, _) = Make(d, [claude]);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        var again = new TaskCompletionSource();
        s.ReadingChanged += (_, _) => again.TrySetResult();
        s.OnResume();
        await again.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(2, claude.Calls);
    }

    [Fact]
    public async Task FailedRefresh_KeepsLastValues()
    {
        using var d = new TempDir();
        var fail = false;
        var claude = new FakeSource(ToolIds.Claude, _ => Task.FromResult(fail
            ? ToolReading.Fail(ToolIds.Claude, ReadingStatus.Error, "Couldn't reach Claude", now)
            : Ok(ToolIds.Claude, 72)));
        var (s, _) = Make(d, [claude]);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        fail = true;
        ToolReading? prev = null;
        s.ReadingChanged += (p, _) => prev = p;
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        var cur = s.Current[ToolIds.Claude];
        Assert.Equal((ReadingStatus.Error, 72.0, "me"), (cur.Status, cur.Windows[0].UsedPercent, cur.Account));
        Assert.Equal(ReadingStatus.Ok, prev!.Status);
    }

    [Fact]
    public async Task ThrowingSource_BecomesError()
    {
        using var d = new TempDir();
        var bad = new FakeSource(ToolIds.Codex, _ => throw new InvalidOperationException("boom"));
        var (s, _) = Make(d, [bad, Fixed(ToolIds.Claude)]);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal(ReadingStatus.Error, s.Current[ToolIds.Codex].Status);
        Assert.Equal(ReadingStatus.Ok, s.Current[ToolIds.Claude].Status);
    }

    [Fact]
    public async Task DisabledTool_NotQueried()
    {
        using var d = new TempDir();
        var codex = Fixed(ToolIds.Codex);
        var (s, _) = Make(d, [Fixed(ToolIds.Claude), codex], enabled: id => id != ToolIds.Codex);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal(0, codex.Calls);
        Assert.False(s.Current.ContainsKey(ToolIds.Codex));
    }

    [Fact]
    public async Task Construction_LoadsCache_ForInstantFirstPaint()
    {
        using var d = new TempDir();
        new ReadingCache(new AppPaths(d.Path)).Upsert(Ok(ToolIds.Claude, 55));
        var (s, _) = Make(d, [Fixed(ToolIds.Claude)]);
        Assert.Equal(55.0, s.Current[ToolIds.Claude].Windows[0].UsedPercent);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SynchronousSource_KeepsRefreshing()
    {
        using var d = new TempDir();
        var sync = new FakeSource(ToolIds.Claude, _ => Task.FromResult(ToolReading.Fail(ToolIds.Claude, ReadingStatus.Stale, "x", now)));
        var (s, _) = Make(d, [sync]);
        for (int i = 0; i < 300; i++) await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal(300, sync.Calls);
    }

    sealed class SlowSource(string id, TimeSpan delay, TimeSpan? timeout) : IUsageSource, ISourceTimeout
    {
        public string ToolId => id;
        public TimeSpan? Timeout => timeout;
        public async Task<ToolReading> ReadAsync(CancellationToken ct) { await Task.Delay(delay, ct); return Ok(id, 5); }
    }

    [Fact]
    public async Task SourceTimeoutOverride_Wins()
    {
        using var d = new TempDir();
        var (s, _) = Make(d, [new SlowSource(ToolIds.Antigravity, TimeSpan.FromMilliseconds(400), TimeSpan.FromSeconds(5))], timeoutMs: 100);
        await s.RefreshAllAsync(force: true, CancellationToken.None);
        Assert.Equal(ReadingStatus.Ok, s.Current[ToolIds.Antigravity].Status);
    }
}
