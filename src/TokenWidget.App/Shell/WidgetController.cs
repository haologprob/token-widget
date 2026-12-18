using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;

namespace TokenWidget.App.Shell;

/// <summary>Owns the two windows, the tab state machine, the edge watcher and the layout. Views plug in through the events.</summary>
/// <summary>The primary monitor's work area in physical pixels: one cheap system call, no allocations.</summary>
static partial class NativeWorkArea
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Rect { public int Left, Top, Right, Bottom; }

    const uint SpiGetWorkArea = 0x0030;

    public static PxRect Primary() =>
        SystemParametersInfo(SpiGetWorkArea, 0, out var r, 0) ? new PxRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : default;

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint param, out Rect rect, uint winIni);
}

sealed class WidgetController
{
    readonly IClassicDesktopStyleApplicationLifetime desktop;
    readonly TabWindow tab = new();
    readonly PanelWindow panel = new();
    readonly TabStateMachine machine = new(TimeSpan.FromMilliseconds(200));
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly EdgeWatcher watcher;
    EdgeLayout layout = EdgeGeometry.Compute(new PxRect(0, 0, 1920, 1040), 1);
    (PxRect Area, double Scale, int Rows) applied;
    int tabRows;
    bool pinned;
    DispatcherTimer? workAreaWatch;

    public WidgetController(IClassicDesktopStyleApplicationLifetime desktop)
    {
        this.desktop = desktop;
        watcher = new EdgeWatcher(() => layout.EdgeZone);
        watcher.EdgeChanged += at => machine.Edge(at, Now);
        watcher.Ticked += () => machine.Advance(Now);

        tab.HoverChanged += over => machine.TabHover(over, Now);
        tab.MenuOpenChanged += open => machine.MenuOpen(open, Now);
        tab.Clicked += () => machine.TabClicked();
        tab.PinChanged += p => SetPinned(p, raise: true);
        tab.MenuRefresh += () => RefreshRequested?.Invoke();
        tab.MenuSettings += () => { SettingsRequested?.Invoke(); machine.TabClicked(); };
        tab.MenuQuit += Quit;

        panel.CloseRequested += () => machine.PanelClosed(Now);
        panel.PinChanged += p => SetPinned(p, raise: true);
        panel.RailSelected += id => RailSelected?.Invoke(id);
        machine.StateChanged += OnState;
    }

    public PanelWindow Panel => panel;
    public TabState State => machine.State;
    public event Action? PanelOpened;
    public event Action? RefreshRequested;
    public event Action? SettingsRequested;
    public event Action<string>? RailSelected;
    public event Action<bool>? PinnedChanged;

    TimeSpan Now => clock.Elapsed;

    public void Start(bool pinned = false)
    {
        ApplyLayout();
        tab.Screens.Changed += (_, _) => Dispatcher.UIThread.Post(ApplyLayout);
        // Moving or auto-hiding the taskbar changes the work area without a display change event: re-check it cheaply.
        workAreaWatch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        var lastArea = NativeWorkArea.Primary();
        workAreaWatch.Tick += (_, _) =>
        {
            var area = NativeWorkArea.Primary();
            if (area == lastArea) return;
            lastArea = area;
            ApplyLayout();
        };
        workAreaWatch.Start();
        SetPinned(pinned, raise: false);
        watcher.Start();
        if (desktop.Args?.Contains("--open") == true) Dispatcher.UIThread.Post(machine.TabClicked, DispatcherPriority.Background);
    }

    public void RaiseAlert(UsageLevel level)
    {
        machine.RaiseAlert(level);
        tab.SetAlert(machine.Alert);
        watcher.SetFast(Fast(machine.State)); // an alert during Peek raises no StateChanged
    }

    public void OpenPanel() => machine.TabClicked();

    /// <summary>New tab rows (every reading and settings change); re-docks when the number of rows changes.</summary>
    public void SetTabRows(IReadOnlyList<TabRow> rows)
    {
        tab.SetRows(rows);
        if (rows.Count == tabRows) return;
        tabRows = rows.Count;
        ApplyLayout();
    }

    /// <summary>One pinned flag for the menu tick, the panel button, the state machine and (via PinnedChanged) the saved setting.</summary>
    void SetPinned(bool on, bool raise)
    {
        pinned = on;
        tab.SetPinned(on);
        panel.SetPinned(on);
        machine.AlwaysShow(on, Now);
        watcher.SetFast(Fast(machine.State));
        if (raise) PinnedChanged?.Invoke(on);
    }

    bool Fast(TabState s) => Polling.Fast(s, pinned, machine.Alert);

    public void Quit()
    {
        watcher.Stop();
        workAreaWatch?.Stop();
        desktop.Shutdown();
    }

    void OnState(TabState s)
    {
        watcher.SetFast(Fast(s));
        tab.SetAlert(machine.Alert);
        if (s == TabState.Open)
        {
            tab.HidePeek();
            panel.OpenPanel();
            PanelOpened?.Invoke();
            return;
        }
        panel.ClosePanel();
        ApplyLayout(); // a re-dock deferred while the panel was open
        if (s == TabState.Peek) tab.ShowPeek(); else tab.HidePeek();
    }

    /// <summary>Docks both windows to the primary monitor's work area; re-run on display changes.</summary>
    void ApplyLayout()
    {
        if (tab.Screens.Primary is not { } screen) return;
        var wa = screen.WorkingArea;
        var area = new PxRect(wa.X, wa.Y, wa.Width, wa.Height);
        if (applied == (area, screen.Scaling, tabRows)) return;
        if (State == TabState.Open && applied != default) return; // never yank an open panel; re-dock once it closes
        applied = (area, screen.Scaling, tabRows);
        layout = EdgeGeometry.Compute(area, screen.Scaling, tabRows);
        panel.Position = new Avalonia.PixelPoint(layout.Panel.X, layout.Panel.Y);
        tab.Position = new Avalonia.PixelPoint(layout.Tab.X, layout.Tab.Y);
    }
}
