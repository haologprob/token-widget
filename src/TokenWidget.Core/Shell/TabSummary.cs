using TokenWidget.Core.Model;

namespace TokenWidget.Core.Shell;

/// <summary>One line on the edge tab: a tool and the % used of its closest limit (null when it has no numbers).</summary>
public sealed record TabRow(string ToolId, double? Percent, UsageLevel Level, bool Dim);

public static class TabSummary
{
    /// <summary>One row per given tool, in order; the closest limit is the window with the highest % used, as in the Overview.</summary>
    public static IReadOnlyList<TabRow> Rows(IReadOnlyList<string> tools, IReadOnlyDictionary<string, ToolReading> readings, Thresholds t) =>
        tools.Select(id =>
        {
            readings.TryGetValue(id, out var r);
            var w = r?.Windows.MaxBy(x => x.UsedPercent);
            if (w is null) return new TabRow(id, null, UsageLevel.Ok, true);
            return new TabRow(id, w.UsedPercent, Levels.Of(w.UsedPercent, t), r!.Status != ReadingStatus.Ok);
        }).ToList();
}
