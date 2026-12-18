namespace TokenWidget.Core.Model;

public enum ReadingStatus { Ok, Stale, SignedOut, Unavailable, Error }

/// <summary>One limit window of a tool, e.g. Claude's 5-hour session.</summary>
public sealed record LimitWindow(string Id, string Label, double UsedPercent, DateTimeOffset? ResetsAt);

/// <summary>What one source reported at one moment.</summary>
public sealed record ToolReading(
    string ToolId,
    string? Account,
    IReadOnlyList<LimitWindow> Windows,
    ReadingStatus Status,
    string? Message,
    DateTimeOffset CapturedAt)
{
    public static ToolReading Fail(string toolId, ReadingStatus status, string message, DateTimeOffset now) =>
        new(toolId, null, Array.Empty<LimitWindow>(), status, message, now);
}

public static class ToolIds
{
    public const string Claude = "claude", Codex = "codex", Antigravity = "antigravity";

    public static readonly IReadOnlyList<string> All = [Claude, Codex, Antigravity];

    public static string DisplayName(string id) => id switch
    {
        Claude => "Claude Code",
        Codex => "Codex",
        Antigravity => "Antigravity",
        _ => id,
    };
}
