using TokenWidget.Core.Shell;

namespace TokenWidget.Core.Tests.Shell;

public class EdgeGeometryTests
{
    [Fact]
    public void Scale100_1920x1040()
    {
        var l = EdgeGeometry.Compute(new PxRect(0, 0, 1920, 1040), 1.0);
        Assert.Equal(new PxRect(1492, 172, 428, 696), l.Panel);
        Assert.Equal(new PxRect(1848, 659, 72, 74), l.Tab);
        Assert.Equal(new PxRect(1918, 172, 2, 696), l.EdgeZone);
    }

    [Fact]
    public void Scale150()
    {
        var l = EdgeGeometry.Compute(new PxRect(0, 0, 2880, 1560), 1.5);
        Assert.Equal(new PxRect(2238, 258, 642, 1044), l.Panel);
        Assert.Equal(new PxRect(2772, 989, 108, 111), l.Tab);
        Assert.Equal(new PxRect(2878, 258, 2, 1044), l.EdgeZone);
    }

    [Fact]
    public void TaskbarOnRight_UsesWorkAreaRight()
    {
        var l = EdgeGeometry.Compute(new PxRect(0, 0, 1872, 1080), 1.0);
        Assert.Equal(new PxRect(1444, 192, 428, 696), l.Panel);
        Assert.Equal(new PxRect(1800, 679, 72, 74), l.Tab);
        Assert.Equal(new PxRect(1870, 192, 2, 696), l.EdgeZone);
    }

    [Fact]
    public void ShortScreen_ClampsToTop()
    {
        var l = EdgeGeometry.Compute(new PxRect(0, 40, 1366, 560), 1.0);
        Assert.Equal(40, l.Panel.Y);
        Assert.Equal(600 - 74, l.Tab.Y); // the lower tab clamps to the work area bottom
    }

    [Fact]
    public void SecondaryOrigin_Offsets()
    {
        var l = EdgeGeometry.Compute(new PxRect(-1920, 0, 1920, 1040), 1.0);
        Assert.Equal(-428, l.Panel.X);
        Assert.Equal(-2, l.EdgeZone.X);
    }

    [Fact]
    public void Contains_IsHalfOpen()
    {
        var r = new PxRect(10, 10, 2, 5);
        Assert.True(r.Contains(11, 14));
        Assert.False(r.Contains(12, 10));
        Assert.False(r.Contains(10, 15));
    }

    [Fact]
    public void TabHeight_GrowsWithRows()
    {
        Assert.Equal(58, EdgeGeometry.TabHeight(0));
        Assert.Equal(124, EdgeGeometry.TabHeight(4));
    }

    [Fact]
    public void FourRows_Scale100() =>
        Assert.Equal(new PxRect(1848, 659, 72, 140), EdgeGeometry.Compute(new PxRect(0, 0, 1920, 1040), 1.0, 4).Tab);

    [Fact]
    public void TallTab_ClampsToWorkAreaBottom() =>
        Assert.Equal(260, EdgeGeometry.Compute(new PxRect(0, 0, 1366, 400), 1.0, 4).Tab.Y);
    /// <summary>The original Token Widget puts its tab at 0.44 of the panel height. This app's tab, with its three tool rows,
    /// must start below where a four-row original tab ends, so both stay clickable side by side.</summary>
    [Fact]
    public void Tab_SitsBelowOriginalWidgetTab()
    {
        var work = new PxRect(0, 0, 1920, 1040);
        var b = EdgeGeometry.Compute(work, 1.0, 3).Tab;
        int originalTop = 172 + (int)Math.Round(0.44 * 696, MidpointRounding.AwayFromZero);
        int originalBottom = originalTop + 140; // four rows, scale 100%
        Assert.True(b.Y >= originalBottom, $"tab top {b.Y} overlaps the original tab ending at {originalBottom}");
        Assert.True(b.Y + b.H <= work.Bottom);
    }
}
