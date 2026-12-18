using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;

namespace TokenWidget.Core.Tests.Shell;

public class TabStateMachineTests
{
    static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);
    static TabStateMachine M() => new(Ms(200));

    [Fact]
    public void EdgeEntersPeek()
    {
        var m = M();
        var seen = new List<TabState>();
        m.StateChanged += seen.Add;
        m.Edge(true, Ms(0));
        Assert.Equal(TabState.Peek, m.State);
        Assert.Equal([TabState.Peek], seen);
    }

    [Fact]
    public void LeavingEdgeAndTab_HidesAfter200ms()
    {
        var m = M();
        m.Edge(true, Ms(0));
        m.Edge(false, Ms(1000));
        Assert.Equal(Ms(1200), m.HideAt);
        m.Advance(Ms(1199));
        Assert.Equal(TabState.Peek, m.State);
        m.Advance(Ms(1200));
        Assert.Equal(TabState.Hidden, m.State);
        Assert.Null(m.HideAt);
    }

    [Fact]
    public void HoverCancelsHide()
    {
        var m = M();
        m.Edge(true, Ms(0));
        m.Edge(false, Ms(10));
        m.TabHover(true, Ms(50));
        Assert.Null(m.HideAt);
        m.Advance(Ms(1000));
        Assert.Equal(TabState.Peek, m.State);
        m.TabHover(false, Ms(1000));
        m.Advance(Ms(1200));
        Assert.Equal(TabState.Hidden, m.State);
    }

    [Fact]
    public void MenuOpenPreventsHide()
    {
        var m = M();
        m.Edge(true, Ms(0));
        m.MenuOpen(true, Ms(5));
        m.Edge(false, Ms(10));
        m.Advance(Ms(5000));
        Assert.Equal(TabState.Peek, m.State);
        m.MenuOpen(false, Ms(5000));
        m.Advance(Ms(5200));
        Assert.Equal(TabState.Hidden, m.State);
    }

    [Fact]
    public void AlertPinsPeek_ClickClears()
    {
        var m = M();
        m.RaiseAlert(UsageLevel.Warn);
        Assert.Equal((TabState.Peek, UsageLevel.Warn), (m.State, m.Alert));
        m.RaiseAlert(UsageLevel.Crit);
        m.RaiseAlert(UsageLevel.Warn);
        Assert.Equal(UsageLevel.Crit, m.Alert);
        m.Advance(Ms(10_000));
        Assert.Equal(TabState.Peek, m.State);
        m.TabClicked();
        Assert.Equal((TabState.Open, (UsageLevel?)null), (m.State, m.Alert));
        m.PanelClosed(Ms(20_000));
        Assert.Equal(TabState.Hidden, m.State);
    }

    [Fact]
    public void AlwaysShow_StaysPeek_AfterClose()
    {
        var m = M();
        m.AlwaysShow(true, Ms(0));
        Assert.Equal(TabState.Peek, m.State);
        m.TabClicked();
        m.PanelClosed(Ms(100));
        m.Advance(Ms(10_000));
        Assert.Equal(TabState.Peek, m.State);
        m.AlwaysShow(false, Ms(10_000));
        m.Advance(Ms(10_200));
        Assert.Equal(TabState.Hidden, m.State);
    }

    [Fact]
    public void Close_WithoutAlert_GoesHidden()
    {
        var m = M();
        m.Edge(true, Ms(0));
        m.TabClicked();
        m.Edge(false, Ms(10));
        Assert.Equal(TabState.Open, m.State);
        m.PanelClosed(Ms(500));
        Assert.Equal(TabState.Hidden, m.State);
    }

    [Fact]
    public void OpenPanel_IgnoresEdgeAndAdvance()
    {
        var m = M();
        m.Edge(true, Ms(0));
        m.TabClicked();
        m.Edge(false, Ms(10));
        m.Advance(Ms(10_000));
        Assert.Equal(TabState.Open, m.State);
    }
}
