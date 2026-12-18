using TokenWidget.Core;
using TokenWidget.Core.Format;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TokenWidget.App.Views;
using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;

namespace TokenWidget.App.Shell;

/// <summary>The small edge tab. Fixed window; it slides and fades inside its own bounds and is never activated.</summary>
sealed class TabWindow : Window
{
    const double W = EdgeGeometry.TabW, M = EdgeGeometry.Margin;
    readonly Border card, dot;
    readonly Panel body;
    readonly MenuItem pin;
    IDisposable? hideTimer;
    bool shown;

    public event Action? Clicked;
    public event Action<bool>? HoverChanged;
    public event Action<bool>? MenuOpenChanged;
    public event Action? MenuRefresh;
    public event Action? MenuSettings;
    public event Action? MenuQuit;
    public event Action<bool>? PinChanged;

    public TabWindow()
    {
        dot = new Border
        {
            Width = 11, Height = 11, CornerRadius = new CornerRadius(6), BorderBrush = Brushes.White, BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(4, 4, 0, 0),
            IsVisible = false,
        };
        body = new Panel { Children = { Centered(Ui.Logo(28)) } };
        card = new Border
        {
            Width = W, Height = EdgeGeometry.TabH, HorizontalAlignment = HorizontalAlignment.Right,
            Background = Brushes.White, BorderBrush = Ui.Line, BorderThickness = new Thickness(1, 1, 0, 1),
            CornerRadius = new CornerRadius(16, 0, 0, 16),
            BoxShadow = BoxShadows.Parse("0 4 16 0 #1A000000"),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new Panel { Children = { body, dot } },
            RenderTransform = Motion.T($"translateX({W + M}px)"), Opacity = 0,
        };
        card.PointerEntered += (_, _) => HoverChanged?.Invoke(true);
        card.PointerExited += (_, _) => HoverChanged?.Invoke(false);
        card.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) Clicked?.Invoke(); };

        pin = new MenuItem { Header = "Pin tab", ToggleType = MenuItemToggleType.CheckBox, IsChecked = false };
        pin.Click += (_, _) => PinChanged?.Invoke(pin.IsChecked);
        var refresh = new MenuItem { Header = "Refresh now" };
        refresh.Click += (_, _) => MenuRefresh?.Invoke();
        var settings = new MenuItem { Header = "Settings…" };
        settings.Click += (_, _) => MenuSettings?.Invoke();
        var quit = new MenuItem { Header = "Quit" };
        quit.Click += (_, _) => MenuQuit?.Invoke();
        var menu = new ContextMenu { FontFamily = Ui.Font };
        foreach (var item in new Control[] { pin, new Separator(), refresh, settings, new Separator(), quit }) menu.Items.Add(item);
        menu.Opened += (_, _) => MenuOpenChanged?.Invoke(true);
        menu.Closed += (_, _) => MenuOpenChanged?.Invoke(false);
        card.ContextMenu = menu;

        Width = W + M;
        Height = EdgeGeometry.TabH + 2 * M;
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        ShowActivated = false;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = AppIdentity.DisplayName;
        Content = new Panel { Margin = new Thickness(M, M, 0, M), Children = { card } };
    }

    public void SetPinned(bool on) => pin.IsChecked = on;

    /// <summary>One row per tool (icon + % of its closest limit); the logo when there are none. Resizes the window to fit.</summary>
    public void SetRows(IReadOnlyList<TabRow> rows)
    {
        body.Children.Clear();
        if (rows.Count == 0) body.Children.Add(Centered(Ui.Logo(28)));
        else
        {
            var list = new StackPanel { Margin = new Thickness(9, EdgeGeometry.TabPadV, 7, EdgeGeometry.TabPadV) };
            foreach (var r in rows) list.Children.Add(Row(r));
            body.Children.Add(list);
        }
        card.Height = EdgeGeometry.TabHeight(rows.Count);
        Height = card.Height + 2 * M;
    }

    static Control Row(TabRow r)
    {
        var icon = Ui.Icon(r.ToolId);
        icon.Width = icon.Height = 16;
        icon.VerticalAlignment = VerticalAlignment.Center;
        var pct = new TextBlock
        {
            Text = r.Percent is { } p ? $"{Math.Round(p):0}%" : "–", FontFamily = Ui.Font, FontSize = 12, FontWeight = FontWeight.SemiBold,
            Foreground = r.Dim ? Ui.Muted : Ui.PctFor(r.Level),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        var g = new Grid { Height = EdgeGeometry.TabRowH, ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(pct, 1);
        g.Children.Add(icon);
        g.Children.Add(pct);
        ToolTip.SetTip(g, UsedText.Tip(ToolIds.DisplayName(r.ToolId), r.Percent)); // the row itself has room only for "77%"
        return g;
    }

    static Panel Centered(Control c) => new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { c } };

    public void ShowPeek()
    {
        hideTimer?.Dispose();
        shown = true;
        if (!IsVisible) Show();
        card.Transitions = Motion.Make(220);
        Dispatcher.UIThread.Post(() => { if (!shown) return; card.Opacity = 1; card.RenderTransform = Motion.T("none"); }, DispatcherPriority.Background);
    }

    public void HidePeek()
    {
        shown = false;
        card.Transitions = Motion.Make(200, 0, Motion.Exit);
        card.Opacity = 0;
        card.RenderTransform = Motion.T($"translateX({W + M}px)");
        hideTimer?.Dispose();
        hideTimer = DispatcherTimer.RunOnce(() => { if (!shown) Hide(); }, TimeSpan.FromMilliseconds(280));
    }

    public void SetAlert(UsageLevel? level)
    {
        var on = level is UsageLevel.Warn or UsageLevel.Crit;
        dot.IsVisible = on;
        if (on) dot.Background = Ui.FillFor(level!.Value);
        card.BorderBrush = on ? Ui.FillFor(level!.Value) : Ui.Line;
    }
}
