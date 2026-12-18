using TokenWidget.Core.Model;

namespace TokenWidget.Core.Shell;

/// <summary>
/// When the edge watcher needs its fast (25 ms) cursor poll instead of the idle 60 ms one: only while something can change
/// soon — an open panel, or an unpinned tab that may hide. A pinned tab, or one held out by an alert, cannot hide.
/// </summary>
public static class Polling
{
    public static bool Fast(TabState state, bool pinned, UsageLevel? alert) =>
        state == TabState.Open || (state == TabState.Peek && !pinned && alert is not (UsageLevel.Warn or UsageLevel.Crit));
}
