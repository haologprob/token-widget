using System.Text.Json;
using TokenWidget.Core.Format;
using TokenWidget.Core.Json;
using TokenWidget.Core.Model;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Alerts;

public enum AlertKind { Warn, Crit, Reset }

public sealed record AlertEvent(string ToolId, string? Account, string WindowId, AlertKind Kind, string Text);

/// <summary>Alerts already raised, so each fires once per level per tool, account, window and reset period. Persisted.</summary>
public sealed class AlertLedger
{
    static readonly TimeSpan Keep = TimeSpan.FromDays(30);
    readonly string path;
    readonly Dictionary<string, DateTimeOffset> keys;
    readonly object gate = new();

    public AlertLedger(string path)
    {
        this.path = path;
        try
        {
            keys = File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllText(path), CoreJsonContext.Default.DictionaryStringDateTimeOffset) ?? []
                : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException) { keys = []; }
    }

    /// <summary>True the first time a key is seen (within 30 days); records it.</summary>
    public bool TryRecord(string key, DateTimeOffset? at = null)
    {
        var when = at ?? DateTimeOffset.UtcNow;
        lock (gate)
        {
            foreach (var old in keys.Where(k => when - k.Value > Keep).Select(k => k.Key).ToList()) keys.Remove(old);
            if (keys.ContainsKey(key)) return false;
            keys[key] = when;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                AtomicFile.WriteAllText(path, JsonSerializer.Serialize(keys, CoreJsonContext.Default.DictionaryStringDateTimeOffset));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return true;
        }
    }
}

public sealed class AlertEngine(AlertLedger ledger)
{
    public IReadOnlyList<AlertEvent> Evaluate(ToolReading? previous, ToolReading current, Thresholds t, bool muted, DateTimeOffset now)
    {
        var events = new List<AlertEvent>();
        if (muted || current.Status != ReadingStatus.Ok) return events;
        var tool = ToolIds.DisplayName(current.ToolId);

        foreach (var w in current.Windows)
        {
            var prev = previous?.Windows.FirstOrDefault(p => p.Id == w.Id);
            // A real reset moves the reset time later AND brings usage back under the warn line
            // (a reset time that merely drifts by seconds is not a reset).
            if (prev is { ResetsAt: { } before } && w.ResetsAt is { } after && after > before
                && prev.UsedPercent >= t.Warn && w.UsedPercent < t.Warn
                && Record(current, w.Id, before, AlertKind.Reset, now))
                events.Add(new(current.ToolId, current.Account, w.Id, AlertKind.Reset, $"{tool} {w.Label.ToLowerInvariant()} limit reset"));

            var level = Levels.Of(w.UsedPercent, t);
            var used = $"{tool}: {w.Label} limit {Math.Round(w.UsedPercent):0}% used";
            var reset = ResetText.Reset(w.ResetsAt, now);
            var text = reset.Length > 0 ? $"{used} — {reset}" : used;
            if (level >= UsageLevel.Warn && Record(current, w.Id, w.ResetsAt, AlertKind.Warn, now))
                events.Add(new(current.ToolId, current.Account, w.Id, AlertKind.Warn, text));
            if (level >= UsageLevel.Crit && Record(current, w.Id, w.ResetsAt, AlertKind.Crit, now))
                events.Add(new(current.ToolId, current.Account, w.Id, AlertKind.Crit, text));
        }
        return events;
    }

    bool Record(ToolReading r, string windowId, DateTimeOffset? resetsAt, AlertKind kind, DateTimeOffset now) =>
        ledger.TryRecord($"{r.ToolId}|{r.Account}|{windowId}|{Minute(resetsAt):O}|{kind}", now);

    /// <summary>
    /// Reset times jitter by a few seconds between reads (computed from "seconds until reset", or sub-second noise
    /// around a whole hour); key on the nearest minute.
    /// </summary>
    static DateTimeOffset? Minute(DateTimeOffset? t)
    {
        if (t is not { } v) return null;
        var ticks = v.UtcTicks + TimeSpan.TicksPerMinute / 2;
        return new DateTimeOffset(ticks - ticks % TimeSpan.TicksPerMinute, TimeSpan.Zero);
    }
}
