using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TokenWidget.Core.Format;
using TokenWidget.Core.Model;

namespace TokenWidget.App.Views;

/// <summary>Every limit window of one tool.</summary>
static class ToolView
{
    public static Control Build(string toolId, ToolReading? r, Thresholds t, Func<DateTimeOffset> now, LiveText live)
    {
        var v = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        head.Children.Add(Ui.Tile(toolId, 30));
        head.Children.Add(Ui.Text(ToolIds.DisplayName(toolId), 20, FontWeight.Bold));
        v.Children.Add(head);

        if (r is null)
        {
            var loading = Ui.Text("Loading…", 13, fg: Ui.Muted);
            loading.Margin = new Thickness(0, 14, 0, 0);
            v.Children.Add(loading);
            return v;
        }

        var ok = r.Status == ReadingStatus.Ok;
        v.Children.Add(new Border
        {
            Background = Ui.B("#F6F7F8"), CornerRadius = new CornerRadius(999), Padding = new Thickness(8, 3), Margin = new Thickness(0, 10, 0, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { Ui.Dot(ok ? Ui.OkFill : Ui.WarnFill), Ui.Text(r.Account ?? "Current account", 12, fg: Ui.Muted) },
            },
        });

        if (!ok && r.Message is { } message)
        {
            var note = new Border
            {
                Background = Ui.B("#FFFBEB"), BorderBrush = Ui.B("#FDE68A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 8), Margin = new Thickness(0, 4, 0, 6),
                Child = new TextBlock { Text = message, FontSize = 12.5, FontFamily = Ui.Font, Foreground = Ui.B("#92400E"), TextWrapping = TextWrapping.Wrap },
            };
            v.Children.Add(note);
        }

        bool first = true;
        foreach (var w in r.Windows)
        {
            var level = Levels.Of(w.UsedPercent, t);
            var top = new DockPanel();
            var pct = Ui.Text(UsedText.Value(w.UsedPercent), 13.5, FontWeight.Bold, ok ? Ui.PctFor(level) : Ui.Muted);
            DockPanel.SetDock(pct, Dock.Right);
            top.Children.Add(pct);
            top.Children.Add(Ui.Text(w.Label, 13.5, FontWeight.SemiBold));
            var bar = Ui.Bar(w.UsedPercent, level, 8, dim: !ok);
            bar.Margin = new Thickness(0, 8, 0, 0);
            var reset = live.Add(() => ResetText.Reset(w.ResetsAt, now()), 12, Ui.Muted);
            reset.Margin = new Thickness(0, 7, 0, 0);
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            v.Children.Add(new Border
            {
                BorderBrush = Ui.B("#F1F2F4"), BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0), Padding = new Thickness(0, 14),
                Child = new StackPanel { Children = { top, bar, reset } },
            });
            first = false;
        }

        if (r.Windows.Count > 0)
        {
            var footer = live.Add(() => ok ? ResetText.Updated(r.CapturedAt, now()) : ResetText.AsOf(r.CapturedAt, now()), 11.5, Ui.Faint);
            footer.Margin = new Thickness(0, 6, 0, 0);
            footer.HorizontalAlignment = HorizontalAlignment.Left;
            v.Children.Add(footer);
        }
        return v;
    }
}
