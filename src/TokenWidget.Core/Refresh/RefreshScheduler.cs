using System.Collections.Concurrent;
using TokenWidget.Core.Model;
using TokenWidget.Core.Sources;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Refresh;

/// <summary>
/// Runs every usage source on its own task with its own timeout, so one slow or hung source never delays the others.
/// Last readings come from the cache at construction (instant first paint) and are saved after every change.
/// </summary>
public sealed class RefreshScheduler
{
    static readonly TimeSpan MinPanelGap = TimeSpan.FromSeconds(60);

    readonly IReadOnlyList<IUsageSource> sources;
    readonly ReadingCache cache;
    readonly Func<DateTimeOffset> now;
    readonly Func<string, bool> isEnabled;
    readonly TimeSpan timeout;
    readonly ConcurrentDictionary<string, ToolReading> current = new();
    readonly ConcurrentDictionary<string, DateTimeOffset> lastAttempt = new();
    readonly Dictionary<string, Task> inFlight = new();
    CancellationTokenSource? loop;

    public RefreshScheduler(IReadOnlyList<IUsageSource> sources, ReadingCache cache, Func<DateTimeOffset> now,
        Func<string, bool>? isEnabled = null, TimeSpan? sourceTimeout = null)
    {
        this.sources = sources;
        this.cache = cache;
        this.now = now;
        this.isEnabled = isEnabled ?? (_ => true);
        timeout = sourceTimeout ?? TimeSpan.FromSeconds(15);
        var cached = cache.Load();
        foreach (var s in sources)
            if (ReadingCache.Latest(cached, s.ToolId) is { } r) current[s.ToolId] = r;
    }

    public IReadOnlyDictionary<string, ToolReading> Current => current;

    /// <summary>(previous, current) — previous is null the first time a tool reports.</summary>
    public event Action<ToolReading?, ToolReading>? ReadingChanged;

    public Task RefreshAllAsync(bool force, CancellationToken ct)
    {
        var at = now();
        var due = sources.Where(s => isEnabled(s.ToolId)
            && (force || !lastAttempt.TryGetValue(s.ToolId, out var last) || at - last >= MinPanelGap));
        return Task.WhenAll(due.Select(s => RefreshOne(s, ct)));
    }

    public Task OnPanelOpenedAsync(CancellationToken ct) => RefreshAllAsync(force: false, ct);

    public void OnResume() => _ = RefreshAllAsync(force: true, CancellationToken.None);

    public void Start(TimeSpan interval)
    {
        Stop();
        var cts = loop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(interval);
            try
            {
                await RefreshAllAsync(force: true, cts.Token);
                while (await timer.WaitForNextTickAsync(cts.Token))
                    await RefreshAllAsync(force: true, cts.Token);
            }
            catch (OperationCanceledException) { }
        });
    }

    public void Stop()
    {
        loop?.Cancel();
        loop?.Dispose();
        loop = null;
    }

    /// <summary>Joins a refresh already running for this tool instead of starting a second one.</summary>
    Task RefreshOne(IUsageSource source, CancellationToken ct)
    {
        lastAttempt[source.ToolId] = now();
        lock (inFlight)
        {
            if (inFlight.TryGetValue(source.ToolId, out var running)) return running;
            // Registered before it can finish, and only ever removes its own entry, so a source that
            // completes synchronously can never leave a finished task behind that blocks future refreshes.
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var task = Task.Run(async () =>
            {
                await gate.Task;
                try { await Run(source, ct); }
                finally { lock (inFlight) inFlight.Remove(source.ToolId); }
            }, CancellationToken.None);
            inFlight[source.ToolId] = task;
            gate.SetResult();
            return task;
        }
    }

    async Task Run(IUsageSource source, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var limit = (source as ISourceTimeout)?.Timeout ?? timeout;
        cts.CancelAfter(limit);
        ToolReading fresh;
        try
        {
            var read = source.ReadAsync(cts.Token);
            // WaitAsync gives up even on a source that ignores its cancellation token.
            fresh = await read.WaitAsync(limit, ct);
        }
        catch (TimeoutException) { fresh = ToolReading.Fail(source.ToolId, ReadingStatus.Error, "Timed out", now()); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { fresh = ToolReading.Fail(source.ToolId, ReadingStatus.Error, "Timed out", now()); }
        catch (OperationCanceledException) { return; }
        catch (Exception) { fresh = ToolReading.Fail(source.ToolId, ReadingStatus.Error, "Couldn't read usage", now()); }

        current.TryGetValue(source.ToolId, out var previous);
        var merged = ReadingCache.Merge(previous, fresh);
        current[source.ToolId] = merged;
        try { cache.Upsert(merged); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        ReadingChanged?.Invoke(previous, merged);
    }
}
