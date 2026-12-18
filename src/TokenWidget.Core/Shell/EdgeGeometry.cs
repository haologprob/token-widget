namespace TokenWidget.Core.Shell;

/// <summary>A rectangle in physical pixels; Contains is half-open.</summary>
public readonly record struct PxRect(int X, int Y, int W, int H)
{
    public int Right => X + W;
    public int Bottom => Y + H;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public sealed record EdgeLayout(PxRect Panel, PxRect Tab, PxRect EdgeZone);

/// <summary>Where the two windows and the hover strip go on the primary monitor's work area.</summary>
public static class EdgeGeometry
{
    public const double Margin = 8;                       // shadow margin, DIP (top/left/bottom)
    public const double PanelW = 420, PanelH = 680;       // panel content, DIP
    public const double TabW = 64, TabH = 58;             // tab content, DIP (TabH: logo only, no rows)
    public const double TabRowH = 26, TabPadV = 10;       // one tool row on the tab, and the padding above/below the rows
    public const double TabTopFraction = 0.70;   // below the original Token Widget's tab (0.44), so both fit on one edge

    /// <summary>Tab content height: the logo square with no rows, else one row per tool plus padding.</summary>
    public static double TabHeight(int rows) => rows <= 0 ? TabH : rows * TabRowH + 2 * TabPadV;

    public static EdgeLayout Compute(PxRect workArea, double scaling, int tabRows = 0)
    {
        int Px(double dip) => (int)Math.Round(dip * scaling, MidpointRounding.AwayFromZero);

        int pw = Px(PanelW + Margin), ph = Px(PanelH + 2 * Margin);
        int py = ph > workArea.H ? workArea.Y : workArea.Y + (workArea.H - ph) / 2;
        var panel = new PxRect(workArea.Right - pw, py, pw, ph);

        int tw = Px(TabW + Margin), th = Px(TabHeight(tabRows) + 2 * Margin);
        int anchor = panel.Y + (int)Math.Round(TabTopFraction * ph, MidpointRounding.AwayFromZero);
        var tab = new PxRect(workArea.Right - tw, Math.Min(anchor, workArea.Bottom - th), tw, th); // a tall tab never runs off the bottom

        var zone = new PxRect(workArea.Right - 2, panel.Y, 2, ph);
        return new EdgeLayout(panel, tab, zone);
    }
}
