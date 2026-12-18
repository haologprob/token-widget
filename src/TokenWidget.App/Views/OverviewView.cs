using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TokenWidget.Core.Format;
using TokenWidget.Core.Model;

namespace TokenWidget.App.Views;

/// <summary>One row per enabled tool: its closest limit.</summary>
static class OverviewView
{
    public static Control Build(IReadOnlyList<string> tools, IReadOnlyDictionary<string, ToolReading> readings, Thresholds t,
        Func<DateTimeOffset> now, Action<string> openTool, LiveText live)
    {
        var v = new StackPanel();
        v.Children.Add(Ui.Text("Overview", 20, FontWeight.Bold));
        var sub = Ui.Text("% used of the closest limit for each tool", 12.5, fg: Ui.Muted);
        sub.Margin = new Thickness(0, 2, 0, 14);
        v.Children.Add(sub);

        if (tools.Count == 0) v.Children.Add(Ui.Text("All tools are turned off in Settings.", 13, fg: Ui.Muted));
        foreach (var id in tools)
        {
            readings.TryGetValue(id, out var r);
            var row = new Button
            {
                Classes = { "flat" }, Content = Row(id, r, t, now, live), Margin = new Thickness(-10, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            row.Click += (_, _) => openTool(id);
            v.Children.Add(row);
        }

        var newest = tools.Select(id => readings.GetValueOrDefault(id)).Where(r => r is { Status: ReadingStatus.Ok }).Select(r => r!.CapturedAt).DefaultIfEmpty().Max();
        if (newest != default)
        {
            var u = live.Add(() => ResetText.Updated(newest, now()), 11.5, Ui.Faint);
            u.Margin = new Thickness(0, 18, 0, 0);
            u.HorizontalAlignment = HorizontalAlignment.Left;
            v.Children.Add(u);
        }
        return v;
    }

    static Control Row(string id, ToolReading? r, Thresholds t, Func<DateTimeOffset> now, LiveText live)
    {
        var col = new StackPanel();
        var top = new DockPanel();
        var w = r?.Windows.MaxBy(x => x.UsedPercent);
        if (w is not null)
        {
            var level = Levels.Of(w.UsedPercent, t);
            var dim = r!.Status != ReadingStatus.Ok;
            var pct = Ui.Text(UsedText.Value(w.UsedPercent), 14, FontWeight.Bold, dim ? Ui.Muted : Ui.PctFor(level));
            DockPanel.SetDock(pct, Dock.Right);
            top.Children.Add(pct);
            top.Children.Add(Ui.Text(ToolIds.DisplayName(id), 14, FontWeight.SemiBold));
            col.Children.Add(top);
            var bar = Ui.Bar(w.UsedPercent, level, 6, dim);
            bar.Margin = new Thickness(0, 6, 0, 0);
            col.Children.Add(bar);

            var meta = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var right = dim
                ? live.Add(() => ResetText.AsOf(r.CapturedAt, now()), 12, Ui.Muted)
                : live.Add(() => ResetText.Reset(w.ResetsAt, now()), 12, Ui.Muted);
            DockPanel.SetDock(right, Dock.Right);
            meta.Children.Add(right);
            meta.Children.Add(Ui.Text(dim && r.Message is { } m ? m : w.Label, 12, fg: dim ? Ui.WarnText : Ui.Muted));
            col.Children.Add(meta);
        }
        else
        {
            top.Children.Add(Ui.Text(ToolIds.DisplayName(id), 14, FontWeight.SemiBold));
            col.Children.Add(top);
            var msg = Ui.Text(r is null ? "Loading…" : r.Message ?? "No limits reported", 12, fg: r is null ? Ui.Muted : Ui.WarnText);
            msg.Margin = new Thickness(0, 6, 0, 0);
            msg.TextWrapping = TextWrapping.Wrap;
            col.Children.Add(msg);
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("34,12,*"), Margin = new Thickness(10, 12) };
        var tile = Ui.Tile(id, 34);
        tile.CornerRadius = new CornerRadius(10);
        tile.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(tile);
        Grid.SetColumn(col, 2);
        grid.Children.Add(col);
        return grid;
    }
}
