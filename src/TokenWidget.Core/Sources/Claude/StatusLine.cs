using System.Text.Json;
using TokenWidget.Core.Json;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>One plan-limit window as Claude Code reported it: <c>five_hour</c>, <c>seven_day</c> or <c>spend_limit</c>.</summary>
/// <param name="UsedPercentage">0–100 for the time windows; a spend limit may exceed 100.</param>
/// <param name="ResetsAt">Unix seconds, or null when Claude Code didn't say.</param>
public sealed record HandoffWindow(string Id, double UsedPercentage, long? ResetsAt,
    double? UsedUsd = null, double? LimitUsd = null, string? Period = null);

/// <summary>What the status line relay leaves for the widget: the limit windows and nothing else from the payload.</summary>
public sealed record StatusLineHandoff(DateTimeOffset CapturedAt, string? Version, List<HandoffWindow> Windows);

/// <summary>
/// Claude Code pipes a JSON payload to its status line command. Only <c>version</c> and the <c>rate_limits</c> windows are
/// copied out of it: never paths, session ids, model, cost or anything else.
/// </summary>
public static class StatusLine
{
    static readonly string[] WindowIds = ["five_hour", "seven_day", "spend_limit"];

    public static StatusLineHandoff? Parse(string payloadJson, DateTimeOffset now)
    {
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            string? version = root.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            var windows = new List<HandoffWindow>();
            if (root.TryGetProperty("rate_limits", out var limits) && limits.ValueKind == JsonValueKind.Object)
                foreach (var id in WindowIds)
                    if (limits.TryGetProperty(id, out var w) && w.ValueKind == JsonValueKind.Object
                        && Number(w, "used_percentage") is { } used)
                        windows.Add(new HandoffWindow(id, used, Integer(w, "resets_at"),
                            Number(w, "used_usd"), Number(w, "limit_usd"), Text(w, "period")));
            return new StatusLineHandoff(now, version, windows);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Claude Code sends payloads without <c>rate_limits</c> before its first reply in a session. Such a payload must
    /// not blank numbers that are still current: it replaces the stored hand-off only when that holds no windows, or
    /// every stored window has passed its reset time. A payload with windows always replaces.
    /// </summary>
    public static StatusLineHandoff Merge(StatusLineHandoff? existing, StatusLineHandoff incoming, DateTimeOffset now)
    {
        if (incoming.Windows.Count > 0 || existing is null || existing.Windows.Count == 0) return incoming;
        long nowSec = now.ToUnixTimeSeconds();
        bool anyCurrent = existing.Windows.Any(w => w.ResetsAt is null || w.ResetsAt > nowSec);
        return anyCurrent ? existing : incoming;
    }

    /// <summary>The stored hand-off, or null when it is missing, half-written or unreadable this moment.</summary>
    public static StatusLineHandoff? Read(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonSerializer.Deserialize(fs, CoreJsonContext.Default.StatusLineHandoff) is { Windows: not null } h ? h : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>Atomic: a reader sees the old file or the new one, never half of one. Each writer uses its own temp
    /// file, so two Claude Code windows writing at once can't corrupt each other; the last rename wins.</summary>
    public static void Write(string path, StatusLineHandoff h)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(h, CoreJsonContext.Default.StatusLineHandoff));
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    static double? Number(JsonElement o, string name) =>
        o.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number ? p.GetDouble() : null;

    static long? Integer(JsonElement o, string name) =>
        o.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number
            ? (p.TryGetInt64(out var l) ? l : (long)p.GetDouble())
            : null;

    static string? Text(JsonElement o, string name) =>
        o.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}
