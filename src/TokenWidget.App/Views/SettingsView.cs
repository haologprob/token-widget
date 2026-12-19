using TokenWidget.Core.Format;
using TokenWidget.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using TokenWidget.Core.Model;
using TokenWidget.Core.Storage;

namespace TokenWidget.App.Views;

/// <summary>Connecting Claude Code's status line to the widget: what Settings shows and does.</summary>
/// <param name="Connect">Makes the change; returns an error to show, or null.</param>
public sealed record ClaudeConnectActions(
    Func<bool> IsConnected, Func<DateTimeOffset?> LastUpdate, Func<string?> Connect, Func<string?> Disconnect);

/// <summary>Settings. Every change is saved at once through <c>save</c>.</summary>
static class SettingsView
{
    /// <param name="live">The current settings. Every save starts from it, never from a copy taken when the view was built,
    /// so changes made elsewhere meanwhile (the panel's pin button) are kept.</param>
    public static Control Build(Func<Settings> live, Action<Settings> save, Action refreshNow, Action quit, ClaudeConnectActions claude)
    {
        void Save(Settings next) => save(next);

        var v = new StackPanel();
        v.Children.Add(Ui.Text("Settings", 20, FontWeight.Bold));
        var sub = Ui.Text("Changes are saved right away", 12.5, fg: Ui.Muted);
        sub.Margin = new Thickness(0, 2, 0, 4);
        v.Children.Add(sub);

        v.Children.Add(Ui.Section("Tools"));
        foreach (var id in ToolIds.All)
        {
            var show = new ToggleSwitch { IsChecked = live().IsEnabled(id), OnContent = null, OffContent = null, MinWidth = 0 };
            var alerts = new CheckBox { Content = Ui.Text("Alerts", 12, fg: Ui.Muted), IsChecked = !live().IsMuted(id), Margin = new Thickness(0, 0, 10, 0) };
            ToolTip.SetTip(show, "Show and refresh " + ToolIds.DisplayName(id));
            show.IsCheckedChanged += (_, _) => Save(live() with { ToolEnabled = With(live().ToolEnabled, id, show.IsChecked == true) });
            alerts.IsCheckedChanged += (_, _) => Save(live() with { ToolMuted = With(live().ToolMuted, id, alerts.IsChecked != true) });
            var row = new DockPanel { Margin = new Thickness(0, 3) };
            DockPanel.SetDock(show, Dock.Right);
            DockPanel.SetDock(alerts, Dock.Right);
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Ui.Tile(id, 26), Ui.Text(ToolIds.DisplayName(id)) } };
            row.Children.Add(show);
            row.Children.Add(alerts);
            row.Children.Add(name);
            v.Children.Add(row);
            if (id == ToolIds.Antigravity)
            {
                // Antigravity's own (Gemini) models are always tracked; its Claude and GPT group is optional.
                var others = new CheckBox
                {
                    Content = Ui.Text("Also track its Claude and GPT models", 12, fg: Ui.Muted),
                    IsChecked = live().AntigravityOtherModels,
                    Margin = new Thickness(36, 0, 0, 2),
                };
                others.IsCheckedChanged += (_, _) => Save(live() with { AntigravityOtherModels = others.IsChecked == true });
                v.Children.Add(others);
            }
        }

        v.Children.Add(Ui.Section("Alerts"));
        var warn = Number(live().WarnPercent, 1, 99);
        var crit = Number(live().CritPercent, 2, 100);
        warn.ValueChanged += (_, _) =>
        {
            if (warn.Value is not { } w) return;
            var c = Math.Max((double)w + 1, live().CritPercent);
            crit.Value = (decimal)c;
            Save(live() with { WarnPercent = (double)w, CritPercent = c });
        };
        crit.ValueChanged += (_, _) =>
        {
            if (crit.Value is not { } c || (double)c <= live().WarnPercent) { crit.Value = (decimal)Math.Max(live().CritPercent, live().WarnPercent + 1); return; }
            Save(live() with { CritPercent = (double)c });
        };
        v.Children.Add(Labeled("Warn (amber) at", warn, "% used"));
        v.Children.Add(Labeled("Critical (red, notify) at", crit, "% used"));

        v.Children.Add(Ui.Section("General"));
        var minutes = Number(live().RefreshMinutes, 1, 60);
        minutes.ValueChanged += (_, _) => { if (minutes.Value is { } m) Save(live() with { RefreshMinutes = (int)m }); };
        v.Children.Add(Labeled("Refresh every", minutes, "min"));
        var startup = new ToggleSwitch { IsChecked = live().StartWithWindows, OnContent = null, OffContent = null, MinWidth = 0 };
        startup.IsCheckedChanged += (_, _) => Save(live() with { StartWithWindows = startup.IsChecked == true });
        var startRow = new DockPanel { Margin = new Thickness(0, 3) };
        DockPanel.SetDock(startup, Dock.Right);
        startRow.Children.Add(startup);
        startRow.Children.Add(Ui.Text("Start with Windows"));
        v.Children.Add(startRow);

        v.Children.Add(Ui.Section("Claude Code"));
        var check = new ToggleSwitch { IsChecked = live().ClaudeCheck == ClaudeCheck.On, OnContent = null, OffContent = null, MinWidth = 0 };
        var checkNote = Info("");
        void ShowCheck()
        {
            var stopped = live().ClaudeCheck == ClaudeCheck.Stopped;
            checkNote.Text = stopped
                ? "Stopped, because a check used some of your plan. Turn it on to try again."
                : "Asks Claude Code for its usage report. Uses none of your plan. Needs Claude Code for the terminal, signed in.";
            checkNote.Foreground = stopped ? Ui.B("#B91C1C") : Ui.Muted;
        }
        check.IsCheckedChanged += (_, _) =>
        {
            Save(live() with { ClaudeCheck = check.IsChecked == true ? ClaudeCheck.On : ClaudeCheck.Off });
            ShowCheck();
        };
        ShowCheck();
        var checkRow = new DockPanel { Margin = new Thickness(0, 3) };
        DockPanel.SetDock(check, Dock.Right);
        checkRow.Children.Add(check);
        checkRow.Children.Add(Ui.Text("Check in the background"));
        v.Children.Add(checkRow);
        v.Children.Add(checkNote);
        var feed = ClaudeConnection(claude);
        feed.Margin = new Thickness(0, 10, 0, 0);
        v.Children.Add(feed);

        v.Children.Add(Ui.Section("Widget"));
        var actions = new WrapPanel();
        actions.Children.Add(Btn("Refresh now", refreshNow));
        var q = Btn("Quit", quit);
        q.Foreground = Ui.B("#B91C1C");
        actions.Children.Add(q);
        v.Children.Add(actions);
        var note = Ui.Text(AppIdentity.DisplayName + " reads only what your tools hand you. It never reads a login, token or cookie, and never sends a prompt to an AI model.", 11.5, fg: Ui.Faint);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 14, 0, 0);
        v.Children.Add(note);
        var names = Ui.Text("Not affiliated with or endorsed by Anthropic, OpenAI or Google. Product names are trademarks of their owners.", 11.5, fg: Ui.Faint);
        names.TextWrapping = TextWrapping.Wrap;
        names.Margin = new Thickness(0, 8, 0, 0);
        v.Children.Add(names);
        return v;
    }

    /// <summary>Connect says in one sentence what it will do and asks first; Disconnect puts the old status line back.</summary>
    static Control ClaudeConnection(ClaudeConnectActions claude)
    {
        var box = new StackPanel();
        void Show(bool confirming, string? error)
        {
            box.Children.Clear();
            if (claude.IsConnected())
            {
                box.Children.Add(Info(claude.LastUpdate() is { } at
                    ? $"Status line connected · last update {at.ToLocalTime():HH:mm}"
                    : "Status line connected · updates when you use Claude Code in a terminal"));
                AddError(error);
                box.Children.Add(Row(Btn("Disconnect", () => { var err = claude.Disconnect(); Show(false, err); })));
            }
            else if (confirming)
            {
                box.Children.Add(Info(AppIdentity.DisplayName + " will add itself to Claude Code's status line to read your limits. " +
                                      "Your current status line keeps working, and Disconnect puts everything back."));
                box.Children.Add(Row(
                    Btn("Connect", () => { var err = claude.Connect(); Show(false, err); }),
                    Link("Cancel", () => Show(false, null))));
            }
            else
            {
                box.Children.Add(Info(AppIdentity.DisplayName + " can also read your limits from Claude Code's status line when you use it in a terminal. Optional."));
                AddError(error);
                box.Children.Add(Row(Btn("Connect", () => Show(true, null))));
            }
        }
        void AddError(string? error)
        {
            if (error is null) return;
            var e = Info(HomePath.Tilde(error));
            e.Foreground = Ui.B("#B91C1C");
            box.Children.Add(e);
        }
        Show(false, null);
        return box;
    }

    static TextBlock Info(string text) => new()
    {
        Text = text, FontSize = 12.5, FontFamily = Ui.Font, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap,
    };

    static WrapPanel Row(params Control[] items)
    {
        var p = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in items) p.Children.Add(c);
        return p;
    }

    static Dictionary<string, bool> With(Dictionary<string, bool> d, string key, bool value) => new(d) { [key] = value };

    static NumericUpDown Number(double value, int min, int max) => new()
    {
        Value = (decimal)value, Minimum = min, Maximum = max, Increment = 1, FormatString = "0", Width = 110,
        FontFamily = Ui.Font, FontSize = 13, ClipValueToMinMax = true,
    };

    static Control Labeled(string label, Control input, string unit)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { input, Ui.Text(unit, 12.5, fg: Ui.Muted) } };
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(Ui.Text(label));
        return row;
    }

    static Button Link(string text, Action click)
    {
        var b = new Button
        {
            Classes = { "flat" }, Content = Ui.Text(text, 12.5, fg: Ui.Accent), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 6, 0, 0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        b.Click += (_, _) => click();
        return b;
    }

    static Button Btn(string text, Action click)
    {
        var b = new Button { Classes = { "btn" }, Content = text };
        b.Click += (_, _) => click();
        return b;
    }
}
