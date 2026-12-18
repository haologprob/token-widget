using TokenWidget.Core;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using TokenWidget.App.Views;
using TokenWidget.Core.Shell;

namespace TokenWidget.App.Shell;

/// <summary>The slide-out panel: title bar, scrolling content, icon rail with hover labels. Fixed window; motion is inside it.</summary>
sealed class PanelWindow : Window
{
    const double M = EdgeGeometry.Margin;
    readonly Border card, labelFade;
    readonly ScrollViewer content;
    readonly StackPanel railTop, labelsTop;
    readonly Panel railBottomHost, labelBottomHost;
    readonly List<Button> railButtons = [];
    readonly List<Control> railLabels = [];
    IDisposable? hideTimer;

    public bool IsOpen { get; private set; }
    public event Action<string>? RailSelected;
    /// <summary>Click outside, Esc, or the × button.</summary>
    public event Action? CloseRequested;
    public event Action<bool>? PinChanged;
    readonly Button pinButton;
    readonly TextBlock pinGlyph;
    bool pinned;

    public PanelWindow()
    {
        var close = new Button
        {
            Classes = { "flat" }, Width = 30, Height = 30, CornerRadius = new CornerRadius(8),
            Content = new TextBlock { Text = "", FontFamily = Ui.Glyphs, FontSize = 12, Foreground = Ui.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        ToolTip.SetTip(close, "Close");
        close.Click += (_, _) => CloseRequested?.Invoke();

        pinGlyph = new TextBlock { FontFamily = Ui.Glyphs, FontSize = 13, Foreground = Ui.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        pinButton = new Button { Classes = { "flat" }, Width = 30, Height = 30, CornerRadius = new CornerRadius(8), Content = pinGlyph };
        pinButton.Click += (_, _) => PinChanged?.Invoke(!pinned);
        SetPinned(false);

        var bar = new DockPanel { Height = 40, Margin = new Thickness(14, 0, 8, 0), LastChildFill = false };
        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children = { Ui.Logo(18), Ui.Text(AppIdentity.DisplayName, 13, FontWeight.SemiBold) },
        };
        DockPanel.SetDock(title, Dock.Left);
        DockPanel.SetDock(close, Dock.Right);
        DockPanel.SetDock(pinButton, Dock.Right);
        bar.Children.Add(title);
        bar.Children.Add(close);
        bar.Children.Add(pinButton);

        content = new ScrollViewer { Padding = new Thickness(18, 18, 18, 14), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        railTop = new StackPanel { Spacing = 6, Margin = new Thickness(0, 12, 0, 0) };
        labelsTop = new StackPanel { Spacing = 6, Margin = new Thickness(0, 12, 0, 0) };
        railBottomHost = new Panel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12) };
        labelBottomHost = new Panel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Right };

        var rail = new Panel { Width = 60, Background = Brushes.White, Children = { railTop, railBottomHost } };
        var railBorder = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1, 0, 0, 0), Child = rail };
        labelFade = new Border
        {
            Width = 190, HorizontalAlignment = HorizontalAlignment.Right, IsHitTestVisible = false, Opacity = 0,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#00FFFFFF"), 0), new GradientStop(Colors.White, 0.4) },
            },
            Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(140) }],
        };
        var labels = new Panel { IsHitTestVisible = false, Margin = new Thickness(0, 0, 10, 0), Children = { labelsTop, labelBottomHost } };
        railBorder.PointerEntered += (_, _) => ShowLabels(true);
        railBorder.PointerExited += (_, _) => ShowLabels(false);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        body.Children.Add(content);
        body.Children.Add(labelFade);
        body.Children.Add(labels);
        Grid.SetColumn(railBorder, 1);
        body.Children.Add(railBorder);

        var root = new DockPanel();
        var barWrap = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = bar };
        DockPanel.SetDock(barWrap, Dock.Top);
        root.Children.Add(barWrap);
        root.Children.Add(body);

        card = new Border
        {
            Background = Brushes.White, BorderBrush = Ui.Line, BorderThickness = new Thickness(1, 1, 0, 1),
            CornerRadius = new CornerRadius(14, 0, 0, 14), ClipToBounds = true,
            BoxShadow = BoxShadows.Parse("0 10 40 0 #24000000"),
            Child = root,
            Opacity = 0, RenderTransform = Motion.T("translateX(28px)"),
        };

        Width = EdgeGeometry.PanelW + M;
        Height = EdgeGeometry.PanelH + 2 * M;
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = Ui.Font;
        Title = AppIdentity.DisplayName;
        Content = new Panel { Margin = new Thickness(M, M, 0, M), Children = { card } };

        Deactivated += (_, _) => { if (IsOpen) CloseRequested?.Invoke(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) CloseRequested?.Invoke(); };
    }

    /// <summary>Pin glyph and tooltip for the current state; the click asks for the opposite.</summary>
    public void SetPinned(bool on)
    {
        pinned = on;
        pinGlyph.Text = on ? "\uE77A" : "\uE718";
        pinGlyph.Foreground = on ? Ui.Accent : Ui.Muted;
        ToolTip.SetTip(pinButton, on ? "Unpin tab" : "Pin tab");
    }

    public void OpenPanel()
    {
        hideTimer?.Dispose();
        IsOpen = true;
        card.Transitions = null;
        card.Opacity = 0;
        card.RenderTransform = Motion.T("translateX(28px)");
        card.Transitions = Motion.Make(200);
        if (!IsVisible) Show();
        Activate();
        Dispatcher.UIThread.Post(() => { if (!IsOpen) return; card.Opacity = 1; card.RenderTransform = Motion.T("none"); }, DispatcherPriority.Background);
    }

    public void ClosePanel()
    {
        if (!IsOpen) return;
        IsOpen = false;
        ShowLabels(false);
        card.Transitions = Motion.Make(180, 0, Motion.Exit);
        card.Opacity = 0;
        card.RenderTransform = Motion.T("translateX(28px)");
        hideTimer?.Dispose();
        hideTimer = DispatcherTimer.RunOnce(() => { if (!IsOpen) Hide(); }, TimeSpan.FromMilliseconds(250));
    }

    /// <summary>Swaps the content with a short fade-up.</summary>
    public void SetContent(Control view)
    {
        view.Opacity = 0;
        view.RenderTransform = Motion.T("translateY(4px)");
        view.Transitions = Motion.Make(180);
        content.Content = view;
        Dispatcher.UIThread.Post(() => { view.Opacity = 1; view.RenderTransform = Motion.T("none"); }, DispatcherPriority.Background);
    }

    /// <summary>Replaces the content without animating (live updates of the view already shown).</summary>
    public void ReplaceContent(Control view)
    {
        var offset = content.Offset;
        content.Content = view;
        Dispatcher.UIThread.Post(() => content.Offset = offset, DispatcherPriority.Background);
    }

    /// <summary>Top items in order; "settings" always sits at the bottom of the rail.</summary>
    public void SetRail(IReadOnlyList<(string id, string label)> items, string selected)
    {
        railTop.Children.Clear();
        labelsTop.Children.Clear();
        railBottomHost.Children.Clear();
        labelBottomHost.Children.Clear();
        railButtons.Clear();
        railLabels.Clear();
        int i = 0;
        foreach (var (id, label) in items)
        {
            railTop.Children.Add(RailButton(id, label));
            labelsTop.Children.Add(RailLabel(label, i++));
        }
        railBottomHost.Children.Add(RailButton("settings", "Settings"));
        labelBottomHost.Children.Add(RailLabel("Settings", i));
        Select(selected);
    }

    public void Select(string id)
    {
        foreach (var b in railButtons) b.Classes.Set("sel", (string)b.Tag! == id);
    }

    Button RailButton(string id, string label)
    {
        var b = new Button
        {
            Classes = { "flat" }, Width = 40, Height = 40, CornerRadius = new CornerRadius(11), Tag = id,
            HorizontalAlignment = HorizontalAlignment.Center,
            Content = new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { Ui.Tile(id) } },
        };
        AutomationProperties.SetName(b, label);
        b.Click += (_, _) => RailSelected?.Invoke(id);
        railButtons.Add(b);
        return b;
    }

    Control RailLabel(string label, int i)
    {
        var row = new Panel
        {
            Height = 40, HorizontalAlignment = HorizontalAlignment.Right, Children = { Ui.Text(label, 13, fg: Ui.B("#374151")) },
            Opacity = 0, RenderTransform = Motion.T("translateX(8px)"), Transitions = Motion.Make(160, 40 + i * 14),
        };
        railLabels.Add(row);
        return row;
    }

    void ShowLabels(bool on)
    {
        labelFade.Opacity = on ? 1 : 0;
        foreach (var l in railLabels)
        {
            l.Opacity = on ? 1 : 0;
            l.RenderTransform = Motion.T(on ? "none" : "translateX(8px)");
        }
    }
}
