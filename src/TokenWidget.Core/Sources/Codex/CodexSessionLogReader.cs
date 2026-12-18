using System.Globalization;
using System.Text.Json;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Codex;

/// <summary>Offline fallback: the rate-limit snapshot Codex writes into its own session logs. Read-only.</summary>
public static class CodexSessionLogReader
{
    public static (IReadOnlyList<LimitWindow> Windows, DateTimeOffset CapturedAt)? ReadLatest(string sessionsRoot, DateTimeOffset now)
    {
        if (!Directory.Exists(sessionsRoot)) return null;
        var newest = new DirectoryInfo(sessionsRoot).EnumerateFiles("*.jsonl", SearchOption.AllDirectories)
            .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
        if (newest is null) return null;

        string[] lines;
        try
        {
            using var fs = new FileStream(newest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs);
            lines = reader.ReadToEnd().Split('\n');
        }
        catch (IOException) { return null; }

        for (int i = lines.Length - 1; i >= 0; i--)
        {
            if (!lines[i].Contains("\"rate_limits\"", StringComparison.Ordinal)) continue;
            try
            {
                using var doc = JsonDocument.Parse(lines[i]);
                if (!doc.RootElement.TryGetProperty("payload", out var p) || !p.TryGetProperty("rate_limits", out var rl)) continue;
                if (rl.TryGetProperty("limit_id", out var lid) && lid.GetString() is { } id && id != "codex") continue;
                var windows = new List<LimitWindow>();
                Add(windows, rl, "primary");
                Add(windows, rl, "secondary");
                if (windows.Count == 0) continue;
                var at = doc.RootElement.TryGetProperty("timestamp", out var ts)
                         && DateTimeOffset.TryParse(ts.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t)
                    ? t : new DateTimeOffset(newest.LastWriteTimeUtc);
                return (windows, at);
            }
            catch (JsonException) { }
        }
        return null;
    }

    static void Add(List<LimitWindow> list, JsonElement rl, string key)
    {
        if (!rl.TryGetProperty(key, out var w) || w.ValueKind != JsonValueKind.Object) return;
        if (JsonFields.Number(w, "used_percent") is not { } pct) return;
        var minutes = (long)(JsonFields.Number(w, "window_minutes") ?? 0);
        DateTimeOffset? reset = JsonFields.Number(w, "resets_at") is { } at ? DateTimeOffset.FromUnixTimeSeconds((long)at).ToLocalTime() : null;
        list.Add(new LimitWindow(key, minutes > 0 ? CodexUsageParser.Label(minutes * 60) : key, pct, reset));
    }
}
