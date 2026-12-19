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

        try
        {
            using var fs = new FileStream(newest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
            foreach (var line in LinesFromEnd(fs))
                if (line.Span.IndexOf("\"rate_limits\""u8) >= 0 && Parse(line, newest.LastWriteTimeUtc) is { } found) return found;
        }
        catch (IOException) { }
        return null;
    }

    /// <summary>The limits in one log line, or null when it has none of the plan's own.</summary>
    static (IReadOnlyList<LimitWindow> Windows, DateTimeOffset CapturedAt)? Parse(ReadOnlyMemory<byte> line, DateTime written)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("payload", out var p) || !p.TryGetProperty("rate_limits", out var rl)) return null;
            if (rl.TryGetProperty("limit_id", out var lid) && lid.GetString() is { } id && id != "codex") return null;
            var windows = new List<LimitWindow>();
            Add(windows, rl, "primary");
            Add(windows, rl, "secondary");
            if (windows.Count == 0) return null;
            var at = doc.RootElement.TryGetProperty("timestamp", out var ts)
                     && DateTimeOffset.TryParse(ts.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t)
                ? t : new DateTimeOffset(written);
            return (windows, at);
        }
        catch (JsonException) { return null; }
    }

    const int Block = 64 * 1024, LongestLine = 1024 * 1024;

    /// <summary>
    /// The file's lines, last one first, read in blocks from the end. A busy session's log reaches tens of MB and the limits
    /// are near its end, so it is never loaded whole. Lines over 1 MB are left out: a limits line is about 1 KB. Each line is
    /// only valid until the next one is asked for.
    /// </summary>
    static IEnumerable<ReadOnlyMemory<byte>> LinesFromEnd(FileStream fs)
    {
        var buf = new byte[Block];
        long unread = fs.Length;
        int held = 0; // bytes at the front of buf whose line starts further back in the file
        bool skipping = false; // inside a line that is too long
        while (unread > 0)
        {
            int size = (int)Math.Min(Block, unread);
            if (size + held > buf.Length)
            {
                var larger = new byte[Math.Max(size + held, buf.Length * 2)];
                Array.Copy(buf, 0, larger, size, held);
                buf = larger;
            }
            else Array.Copy(buf, 0, buf, size, held);
            unread -= size;
            fs.Position = unread;
            fs.ReadExactly(buf, 0, size);

            int end = size + held, newline;
            while ((newline = buf.AsSpan(0, Math.Min(size, end)).LastIndexOf((byte)'\n')) >= 0)
            {
                if (!skipping) yield return buf.AsMemory(newline + 1, end - newline - 1);
                skipping = false;
                end = newline;
            }
            held = end;
            if (skipping || held > LongestLine) { skipping = true; held = 0; }
        }
        if (held > 0) yield return buf.AsMemory(0, held);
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
