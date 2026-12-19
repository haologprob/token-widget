using TokenWidget.Core.Model;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>Claude limits from the background check when it is on and works, else from the status line feed.</summary>
public sealed class ClaudeSource(IUsageSource check, IUsageSource statusLine, Func<ClaudeCheck> state, Func<DateTimeOffset> now)
    : IUsageSource, ISourceTimeout
{
    public string ToolId => ToolIds.Claude;
    public TimeSpan? Timeout => (check as ISourceTimeout)?.Timeout;

    public async Task<ToolReading> ReadAsync(CancellationToken ct)
    {
        var mode = state();
        if (mode == ClaudeCheck.Off) return await statusLine.ReadAsync(ct);

        var asked = mode == ClaudeCheck.Stopped
            ? ToolReading.Fail(ToolId, ReadingStatus.Unavailable, ClaudeUsageSource.StoppedMessage, now())
            : await check.ReadAsync(ct);
        if (asked.Status == ReadingStatus.Ok) return asked;

        // An Error is a passing hiccup: the scheduler keeps the last numbers, which are newer than an old feed.
        var fed = await statusLine.ReadAsync(ct);
        return fed.Status == ReadingStatus.Ok || (asked.Status != ReadingStatus.Error && fed.Windows.Count > 0) ? fed : asked;
    }
}
