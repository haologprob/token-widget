using System.Runtime.InteropServices;
using Avalonia.Threading;
using TokenWidget.Core.Shell;

namespace TokenWidget.App.Shell;

/// <summary>
/// Polls the cursor to spot the right screen edge. Nothing sits on the edge itself, so scrollbars and clicks there
/// are never blocked. Polls every 25 ms while the tab is out, every 60 ms while hidden.
/// </summary>
sealed partial class EdgeWatcher
{
    readonly Func<PxRect> edgeZone;
    readonly DispatcherTimer timer;
    bool atEdge;

    public EdgeWatcher(Func<PxRect> edgeZone)
    {
        this.edgeZone = edgeZone;
        timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(60) };
        timer.Tick += (_, _) => Poll();
    }

    public event Action<bool>? EdgeChanged;
    /// <summary>Raised after every poll; the controller advances its clock here.</summary>
    public event Action? Ticked;

    public void Start() => timer.Start();
    public void Stop() => timer.Stop();
    public void SetFast(bool fast) => timer.Interval = TimeSpan.FromMilliseconds(fast ? 25 : 60);

    void Poll()
    {
        if (GetCursorPos(out var p))
        {
            var at = edgeZone().Contains(p.X, p.Y);
            if (at != atEdge)
            {
                atEdge = at;
                EdgeChanged?.Invoke(at);
            }
        }
        Ticked?.Invoke();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Point { public int X, Y; }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point p);
}
