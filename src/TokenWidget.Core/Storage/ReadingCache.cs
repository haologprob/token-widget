using System.Text.Json;
using TokenWidget.Core.Json;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Storage;

/// <summary>Last readings on disk, one per (tool, account), so the panel opens instantly.</summary>
public sealed class ReadingCache(AppPaths paths)
{
    readonly object gate = new();
    List<ToolReading>? items;

    public IReadOnlyList<ToolReading> Load()
    {
        lock (gate) return [.. Items()];
    }

    public void Upsert(ToolReading r)
    {
        lock (gate)
        {
            var list = Items();
            list.RemoveAll(x => x.ToolId == r.ToolId && x.Account == r.Account);
            list.Add(r);
            AtomicFile.WriteAllText(paths.Cache, JsonSerializer.Serialize(list, CoreJsonContext.Default.ListToolReading));
        }
    }

    public static ToolReading? Latest(IEnumerable<ToolReading> all, string toolId) =>
        all.Where(r => r.ToolId == toolId).MaxBy(r => r.CapturedAt);

    /// <summary>A fresh Ok reading wins; otherwise keep the last known numbers under the new status.</summary>
    public static ToolReading Merge(ToolReading? previous, ToolReading fresh)
    {
        if (fresh.Status == ReadingStatus.Ok || previous is null || previous.Windows.Count == 0) return fresh;
        // A non-Ok reading that still carries numbers (e.g. Codex's own session log) wins when it is newer.
        if (fresh.Windows.Count > 0 && fresh.CapturedAt > previous.CapturedAt) return fresh with { Account = fresh.Account ?? previous.Account };
        return previous with { Status = fresh.Status, Message = fresh.Message };
    }

    List<ToolReading> Items()
    {
        if (items is not null) return items;
        try
        {
            items = File.Exists(paths.Cache)
                ? JsonSerializer.Deserialize(File.ReadAllText(paths.Cache), CoreJsonContext.Default.ListToolReading) ?? []
                : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { items = []; }
        return items;
    }
}
