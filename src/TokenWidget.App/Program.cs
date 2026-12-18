using TokenWidget.Core;
using TokenWidget.Core.Sources.Claude;
using TokenWidget.Core.Storage;
using Avalonia;
using Avalonia.Controls;

namespace TokenWidget.App;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Claude Code's status line runs this on every update: no lock, no window, just save the numbers and chain.
        if (args.Contains(StatusLineRelay.Flag)) return RunStatusLineRelay();

        // One widget per Windows session.
        using var single = new Mutex(true, @"Local\" + AppIdentity.Id + ".SingleInstance", out var first);
        if (!first) return 0;
        return AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    static int RunStatusLineRelay()
    {
        var previous = ClaudeConnection.ReadPrevious(AppPaths.Default.ClaudeStatusLinePrevious);
        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();
        return StatusLineRelay.Run(stdin, stdout, AppPaths.Default.ClaudeStatusLineHandoff, previous,
            new ShellRunner(), () => DateTimeOffset.UtcNow);
    }
}
