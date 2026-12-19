using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>
/// Claude limits from the hand-off file the status line relay writes. Reads nothing else: no login, token or cookie,
/// and no network.
/// </summary>
public sealed class ClaudeStatusLineSource(string handoffPath, Func<bool> isConnected, Func<DateTimeOffset> now) : IUsageSource
{
    public string ToolId => ToolIds.Claude;

    public Task<ToolReading> ReadAsync(CancellationToken ct) => Task.FromResult(Read());

    ToolReading Read()
    {
        var at = now();
        if (!isConnected()) return ToolReading.Fail(ToolId, ReadingStatus.SignedOut, "Connect Claude Code in Settings", at);
        if (StatusLine.Read(handoffPath) is not { } h)
            return ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "Use Claude Code in a terminal to see your limits", at);
        // No limits yet: Claude Code leaves them out before a session's first reply, and always for an API-key login.
        // The two look the same here, so the text has to be true for both.
        if (h.Windows.Count == 0)
            return ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "Waiting for Claude's next reply (Pro/Max only)", at);

        bool anyReset = false;
        var windows = new List<LimitWindow>();
        foreach (var w in h.Windows)
        {
            DateTimeOffset? resets = w.ResetsAt is { } s ? DateTimeOffset.FromUnixTimeSeconds(s).ToLocalTime() : null;
            if (resets is { } r && r <= at)
            {
                // The window rolled over since Claude Code last reported: usage starts again from zero.
                anyReset = true;
                windows.Add(new LimitWindow(w.Id, Label(w.Id), 0, null));
            }
            else windows.Add(new LimitWindow(w.Id, Label(w.Id), w.UsedPercentage, resets));
        }

        // The panel shows the reading's age itself, so the message leaves it out.
        if (at - h.CapturedAt > Freshness.OkWindow)
            return new ToolReading(ToolId, null, windows, ReadingStatus.Stale, "Updates when you use Claude Code in a terminal", h.CapturedAt);
        return new ToolReading(ToolId, null, windows, ReadingStatus.Ok,
            anyReset ? "Reset · updates when you use Claude Code in a terminal" : null, h.CapturedAt);
    }

    static string Label(string id) => id switch
    {
        "five_hour" => "5-hour",
        "seven_day" => "Weekly",
        "spend_limit" => "Spend",
        _ => id,
    };
}
