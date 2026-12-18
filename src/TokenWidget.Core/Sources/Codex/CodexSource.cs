using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Codex;

/// <summary>
/// Codex plan limits from the rate-limit snapshots Codex writes into its own session logs. Never reads its login file
/// and makes no network requests.
/// </summary>
public sealed class CodexSource(string codexHome, Func<DateTimeOffset> now) : IUsageSource
{
    /// <summary><c>CODEX_HOME</c> if set, else <c>~/.codex</c>.</summary>
    public static string DefaultHome =>
        Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } h
            ? h
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");

    public string ToolId => ToolIds.Codex;

    public Task<ToolReading> ReadAsync(CancellationToken ct)
    {
        var at = now();
        if (CodexSessionLogReader.ReadLatest(Path.Combine(codexHome, "sessions"), at) is not { } log)
            return Task.FromResult(ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "Use Codex once to see your limits", at));

        return Task.FromResult(at - log.CapturedAt > Freshness.OkWindow
            ? new ToolReading(ToolId, null, log.Windows, ReadingStatus.Stale, "Updates when you use Codex", log.CapturedAt)
            : new ToolReading(ToolId, null, log.Windows, ReadingStatus.Ok, null, log.CapturedAt));
    }
}
