using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using TokenWidget.App.Shell;
using TokenWidget.App.Views;
using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;
using TokenWidget.Core.Storage;

namespace TokenWidget.Shots;

/// <summary>
/// Draws the README's images from the app's own windows with made-up numbers: <c>dotnet run --project tools/TokenWidget.Shots --
/// docs/images</c>. It renders the windows straight to PNG, off-screen and without taking focus. It never captures the
/// desktop, and never reads a tool's files or your settings.
/// </summary>
static class Program
{
    static readonly DateTimeOffset Now = new(2026, 1, 14, 14, 12, 0, TimeSpan.Zero); // a Wednesday
    static readonly Thresholds Levels = new(80, 95);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 1) { Console.Error.WriteLine("usage: TokenWidget.Shots <output folder>"); return 2; }
        Directory.CreateDirectory(args[0]);
        // No desktop lifetime, so the app's host (settings, sources, refresh) never starts.
        AppBuilder.Configure<TokenWidget.App.App>().UsePlatformDetect().SetupWithoutStarting();

        var readings = Readings().ToDictionary(r => r.ToolId);
        Shoot(Panel("overview", live => OverviewView.Build(ToolIds.All, readings, Levels, () => Now, _ => { }, live)), args[0], "overview.png");
        Shoot(Panel(ToolIds.Claude, live => ToolView.Build(ToolIds.Claude, readings[ToolIds.Claude], Levels, () => Now, live)), args[0], "claude.png");
        Shoot(Panel("settings", _ => SettingsView.Build(() => Settings.Default, _ => { }, () => { }, () => { },
            new ClaudeConnectActions(() => false, () => null, () => null, () => null))), args[0], "settings.png");

        var tab = new TabWindow();
        tab.SetRows(TabSummary.Rows(ToolIds.All, readings, Levels));
        Shoot(tab, args[0], "tab.png");
        return 0;
    }

    static IEnumerable<ToolReading> Readings()
    {
        static LimitWindow W(string id, string label, double pct, double hours) => new(id, label, pct, Now.AddHours(hours));
        ToolReading Ok(string id, int secondsAgo, params LimitWindow[] w) => new(id, null, w, ReadingStatus.Ok, null, Now.AddSeconds(-secondsAgo));
        yield return Ok(ToolIds.Claude, 20, W("five_hour", "5-hour", 42, 2.3), W("seven_day", "Weekly", 28, 67));
        yield return Ok(ToolIds.Codex, 45, W("primary", "5-hour", 84, 1.1), W("secondary", "Weekly", 35, 90));
        yield return Ok(ToolIds.Antigravity, 60, W("gemini-models_weekly", "Gemini Models · Weekly", 19, 112), W("gemini-models_5h", "Gemini Models · 5-hour", 12, 4.2));
    }

    static PanelWindow Panel(string selected, Func<LiveText, Control> view)
    {
        var p = new PanelWindow();
        p.SetRail([("overview", "Overview"), .. ToolIds.All.Select(id => (id, ToolIds.DisplayName(id)))], selected);
        p.ReplaceContent(view(new LiveText()));
        return p;
    }

    static void Shoot(Window w, string folder, string name)
    {
        // Both windows keep their card hidden until it slides in; show its final state instead.
        var card = (Border)((Panel)w.Content!).Children[0];
        card.Transitions = null;
        card.Opacity = 1;
        card.RenderTransform = null;

        w.ShowActivated = false;
        w.Position = new PixelPoint(-20000, -20000);
        w.Show();
        Dispatcher.UIThread.RunJobs();

        const double scale = 2; // sharp on high-resolution screens
        using var bmp = new RenderTargetBitmap(new PixelSize((int)(w.Width * scale), (int)(w.Height * scale)), new Vector(96 * scale, 96 * scale));
        bmp.Render(w);
        bmp.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
        w.Close();
        Console.WriteLine($"{name} {bmp.PixelSize}");
    }
}
