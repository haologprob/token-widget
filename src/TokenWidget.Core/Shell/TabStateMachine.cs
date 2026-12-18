using TokenWidget.Core.Model;

namespace TokenWidget.Core.Shell;

public enum TabState { Hidden, Peek, Open }

/// <summary>
/// When the edge tab shows, stays and hides. Pure: the app feeds it cursor facts and a clock and animates whatever state it reports.
/// </summary>
public sealed class TabStateMachine(TimeSpan hideDelay)
{
    bool edge, hover, menu, always;

    public TabState State { get; private set; } = TabState.Hidden;
    public UsageLevel? Alert { get; private set; }
    public TimeSpan? HideAt { get; private set; }
    public event Action<TabState>? StateChanged;

    bool Held => edge || hover || menu || always || Alert is UsageLevel.Warn or UsageLevel.Crit;

    public void Edge(bool at, TimeSpan now) { edge = at; Update(now); }
    public void TabHover(bool over, TimeSpan now) { hover = over; Update(now); }
    public void MenuOpen(bool open, TimeSpan now) { menu = open; Update(now); }
    public void AlwaysShow(bool on, TimeSpan now) { always = on; Update(now); }

    public void TabClicked()
    {
        Alert = null;
        HideAt = null;
        Set(TabState.Open);
    }

    public void PanelClosed(TimeSpan now)
    {
        if (State != TabState.Open) return;
        HideAt = null;
        if (Held) Set(TabState.Peek);
        else Set(TabState.Hidden);
    }

    public void RaiseAlert(UsageLevel level)
    {
        if (level == UsageLevel.Ok) return;
        if (Alert is not UsageLevel.Crit) Alert = level;
        if (State == TabState.Open) return;
        HideAt = null;
        Set(TabState.Peek);
    }

    public void Advance(TimeSpan now)
    {
        if (State == TabState.Peek && HideAt is { } due && now >= due)
        {
            HideAt = null;
            Set(TabState.Hidden);
        }
    }

    void Update(TimeSpan now)
    {
        if (State == TabState.Open) return;
        if (Held)
        {
            HideAt = null;
            Set(TabState.Peek);
        }
        else if (State == TabState.Peek)
        {
            HideAt ??= now + hideDelay;
        }
    }

    void Set(TabState s)
    {
        if (State == s) return;
        State = s;
        StateChanged?.Invoke(s);
    }
}
