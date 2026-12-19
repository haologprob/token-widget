using TokenWidget.Core;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using TokenWidget.App.Platform;
using TokenWidget.App.Shell;
using TokenWidget.Core.Alerts;
using TokenWidget.App.Views;
using TokenWidget.Core.Model;
using TokenWidget.Core.Refresh;
using TokenWidget.Core.Shell;
using TokenWidget.Core.Sources;
using TokenWidget.Core.Sources.Antigravity;
using TokenWidget.Core.Sources.Claude;
using TokenWidget.Core.Sources.Codex;
using TokenWidget.Core.Storage;

namespace TokenWidget.App;

/// <summary>Composes the app: settings, the three usage sources, the refresh scheduler, the shell and the views.</summary>
sealed class AppHost
{
    readonly IClassicDesktopStyleApplicationLifetime desktop;
    readonly bool fake;
    readonly AppPaths paths;
    readonly SettingsStore store;
    readonly WidgetController controller;
    readonly LiveText live = new();
    readonly DispatcherTimer ticker;
    readonly DispatcherTimer resumeWatch;
    readonly AlertEngine alerts;
    readonly string? fakeAlert;
    readonly ClaudeConnection claude;
    readonly ClaudeUsageSource claudeCheck;
    RefreshScheduler scheduler = null!;
    Settings settings;
    string view = "overview";
    string railKey = "";
    DateTimeOffset lastWake = DateTimeOffset.Now;

    public AppHost(IClassicDesktopStyleApplicationLifetime desktop)
    {
        this.desktop = desktop;
        fake = desktop.Args?.Contains("--fake-states") == true;
        paths = fake ? new AppPaths(Path.Combine(Path.GetTempPath(), AppIdentity.Id + "-fake")) : AppPaths.Default;
        Directory.CreateDirectory(paths.Root);
        store = new SettingsStore(paths);
        settings = store.Load();
        controller = new WidgetController(desktop);
        alerts = new AlertEngine(new AlertLedger(paths.Alerts));
        var args = desktop.Args ?? [];
        var i = Array.IndexOf(args, "--fake-alert");
        fakeAlert = fake && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        // --fake-states never touches the real Claude Code settings.
        claude = new ClaudeConnection(
            fake ? Path.Combine(paths.Root, "claude-settings.json") : ClaudeSettingsEditor.DefaultPath,
            ClaudeSettingsEditor.RelayCommand(
                Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, AppIdentity.Id + ".exe"), ShellRunner.GitBashAvailable()),
            paths.ClaudeStatusLinePrevious);

        claudeCheck = new ClaudeUsageSource(new ProcessRunner(paths.ClaudeCheckFolder),
            () => ClaudeUsageSource.Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable("PATH") ?? ""),
            Now, () => Dispatcher.UIThread.Post(OnClaudeCheckSpent));

        // Countdowns tick once a second, only while the panel is open.
        ticker = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        ticker.Tick += (_, _) => { if (controller.State == Core.Shell.TabState.Open) live.Tick(); else ticker.Stop(); };

        // Sleep/resume shows up as a jump in wall-clock time between two ticks.
        resumeWatch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
        resumeWatch.Tick += (_, _) =>
        {
            var t = DateTimeOffset.Now;
            if (t - lastWake > TimeSpan.FromMinutes(2)) scheduler.OnResume();
            lastWake = t;
        };
    }

    public IReadOnlyDictionary<string, ToolReading> Current => scheduler.Current;
    public RefreshScheduler Scheduler => scheduler;
    public WidgetController Controller => controller;
    public Settings Settings => settings;
    public AppPaths Paths => paths;
    public event Action<ToolReading?, ToolReading>? ReadingChanged;

    static DateTimeOffset Now() => DateTimeOffset.Now;

    public void Start()
    {
        Toasts.EnsureRegistered();
        if (settings.StartWithWindows && !fake) Autostart.Set(true); // keeps the path current if the exe moved
        scheduler = new RefreshScheduler(fake ? FakeSources(fakeAlert) : RealSources(), new ReadingCache(paths), Now, id => settings.IsEnabled(id));
        scheduler.ReadingChanged += (prev, cur) => Dispatcher.UIThread.Post(() => OnReading(prev, cur));

        controller.PanelOpened += () =>
        {
            Render(animate: true);
            ticker.Start();
            _ = scheduler.OnPanelOpenedAsync(CancellationToken.None);
        };
        controller.RefreshRequested += RefreshNow;
        controller.SettingsRequested += () => view = "settings";
        controller.RailSelected += id => { view = id; Render(animate: true); };
        controller.PinnedChanged += p => SaveSettings(settings with { ShowTabOnlyOnHover = !p });
        controller.Start(pinned: !settings.ShowTabOnlyOnHover);
        UpdateTabRows();
        UpdateRail();

        scheduler.Start(TimeSpan.FromMinutes(Math.Max(1, settings.RefreshMinutes)));
        resumeWatch.Start();
        if (fakeAlert == "reset") DispatcherTimer.RunOnce(RefreshNow, TimeSpan.FromSeconds(3));
    }

    public void RefreshNow() => _ = scheduler.RefreshAllAsync(force: true, CancellationToken.None);

    void OnReading(ToolReading? previous, ToolReading current)
    {
        ReadingChanged?.Invoke(previous, current);
        UpdateTabRows();
        foreach (var e in alerts.Evaluate(previous, current, settings.Thresholds, settings.IsMuted(current.ToolId), Now()))
        {
            if (e.Kind == AlertKind.Warn) controller.RaiseAlert(UsageLevel.Warn);
            if (e.Kind == AlertKind.Crit) controller.RaiseAlert(UsageLevel.Crit);
            if (e.Kind is AlertKind.Crit or AlertKind.Reset) Toasts.Show(ToolIds.DisplayName(e.ToolId), e.Text);
        }
        if (controller.State == Core.Shell.TabState.Open && (view == "overview" || view == current.ToolId)) Render(animate: false);
    }

    IReadOnlyList<string> EnabledTools() => [.. ToolIds.All.Where(settings.IsEnabled)];

    void UpdateRail()
    {
        var tools = EnabledTools();
        if (view != "overview" && view != "settings" && !tools.Contains(view)) view = "overview";
        var key = string.Join(",", tools);
        if (key == railKey) { controller.Panel.Select(view); return; }
        railKey = key;
        controller.Panel.SetRail([("overview", "Overview"), .. tools.Select(id => (id, ToolIds.DisplayName(id)))], view);
    }

    void Render(bool animate)
    {
        UpdateRail();
        live.Clear();
        Control content = view switch
        {
            "overview" => OverviewView.Build(EnabledTools(), scheduler.Current, settings.Thresholds, Now, id => { view = id; Render(animate: true); }, live),
            "settings" => SettingsView.Build(() => settings, SaveSettings, RefreshNow, controller.Quit, ClaudeConnect()),
            _ => ToolView.Build(view, scheduler.Current.GetValueOrDefault(view), settings.Thresholds, Now, live),
        };
        if (animate) controller.Panel.SetContent(content); else controller.Panel.ReplaceContent(content);
    }

    void SaveSettings(Settings next)
    {
        var before = settings;
        settings = next;
        try { store.Save(next); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        if (next.StartWithWindows != before.StartWithWindows && !fake) Autostart.Set(next.StartWithWindows);
        if (next.RefreshMinutes != before.RefreshMinutes) scheduler.Start(TimeSpan.FromMinutes(Math.Max(1, next.RefreshMinutes)));
        if (next.ClaudeCheck == ClaudeCheck.On && before.ClaudeCheck != ClaudeCheck.On) claudeCheck.Resume();
        if (next.AntigravityOtherModels != before.AntigravityOtherModels || next.ClaudeCheck != before.ClaudeCheck)
            RefreshNow(); // re-read so the change shows now
        if (!EnabledTools().SequenceEqual(ToolIds.All.Where(before.IsEnabled)))
        {
            UpdateRail();
            _ = scheduler.RefreshAllAsync(force: false, CancellationToken.None);
        }
        UpdateTabRows();
        SettingsChanged?.Invoke(before, next);
    }

    /// <summary>A usage check must never cost anything. If one ever does, checks stay off until the user turns them on again.</summary>
    void OnClaudeCheckSpent()
    {
        SaveSettings(settings with { ClaudeCheck = ClaudeCheck.Stopped });
        Toasts.Show(ToolIds.DisplayName(ToolIds.Claude), "A usage check used some of your plan, so the app stopped checking. See Settings.");
        if (controller.State == Core.Shell.TabState.Open && view == "settings") Render(animate: false);
    }

    /// <summary>The tab's rows from what the scheduler already has: no extra reads.</summary>
    void UpdateTabRows() => controller.SetTabRows(TabSummary.Rows(EnabledTools(), scheduler.Current, settings.Thresholds));

    public event Action<Settings, Settings>? SettingsChanged;

    // ---------- Claude Code connection: the one setting the app changes outside its own folders ----------

    ClaudeConnectActions ClaudeConnect() => new(
        IsConnected: claude.IsConnected,
        LastUpdate: () => StatusLine.Read(paths.ClaudeStatusLineHandoff)?.CapturedAt,
        Connect: claude.Connect,
        Disconnect: claude.Disconnect);

    // ---------- sources ----------

    IReadOnlyList<IUsageSource> RealSources() =>
    [
        new ClaudeSource(claudeCheck, new ClaudeStatusLineSource(paths.ClaudeStatusLineHandoff, claude.IsConnected, Now), () => settings.ClaudeCheck, Now),
        new CodexSource(CodexSource.DefaultHome, Now),
        new AntigravitySource(new ProcessRunner(), AntigravitySource.FindAgy(), Now, includeOtherModels: () => settings.AntigravityOtherModels),
    ];

    /// <summary>--fake-states: one state per tool, for checking how each renders. Never touches other tools' files.</summary>
    static IReadOnlyList<IUsageSource> FakeSources(string? alert)
    {
        static LimitWindow W(string id, string label, double pct, double hours) => new(id, label, pct, Now().AddHours(hours));
        int claudeCalls = 0;
        // --fake-alert uses a fixed reset time (tonight 23:00) so a restart hits the same alert-ledger key.
        var tonight = new DateTimeOffset(DateTime.Today.AddHours(23));
        LimitWindow FiveHour() => alert switch
        {
            "warn" => new("five_hour", "5-hour", 84, tonight),
            "crit" => new("five_hour", "5-hour", 96, tonight),
            "reset" => claudeCalls++ == 0 ? new("five_hour", "5-hour", 85, tonight) : new("five_hour", "5-hour", 3, tonight.AddHours(5)),
            _ => W("five_hour", "5-hour", 72, 1.8),
        };
        return
        [
            new FakeSource(ToolIds.Claude, () => new(ToolIds.Claude, null,
                [FiveHour(), W("seven_day", "Weekly", 31, 60)], ReadingStatus.Ok, null, Now())),
            new FakeSource(ToolIds.Codex, () => new(ToolIds.Codex, null,
                [W("primary", "5-hour", 97, 0.5), W("secondary", "Weekly", 63, 90)], ReadingStatus.Stale, "Updates when you use Codex", Now().AddHours(-2))),
            new FakeSource(ToolIds.Antigravity, () => ToolReading.Fail(ToolIds.Antigravity, ReadingStatus.SignedOut, "Run agy and sign in, then click Refresh", Now())),
        ];
    }

    sealed class FakeSource(string id, Func<ToolReading> read) : IUsageSource
    {
        public string ToolId => id;
        public async Task<ToolReading> ReadAsync(CancellationToken ct) { await Task.Delay(300, ct); return read(); }
    }
}
