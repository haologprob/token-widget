using TokenWidget.Core.Model;
using TokenWidget.Core.Shell;

namespace TokenWidget.Core.Tests.Shell;

public class PollingTests
{
    [Fact] public void Open_IsFast() => Assert.True(Polling.Fast(TabState.Open, pinned: false, alert: null));
    [Fact] public void Hidden_IsSlow() => Assert.False(Polling.Fast(TabState.Hidden, pinned: false, alert: null));
    [Fact] public void UnpinnedPeek_IsFast() => Assert.True(Polling.Fast(TabState.Peek, pinned: false, alert: null));
    [Fact] public void PinnedPeek_IsSlow() => Assert.False(Polling.Fast(TabState.Peek, pinned: true, alert: null));
    [Fact] public void AlertHeldPeek_IsSlow() => Assert.False(Polling.Fast(TabState.Peek, pinned: false, alert: UsageLevel.Warn));
    [Fact] public void CritHeldPeek_IsSlow() => Assert.False(Polling.Fast(TabState.Peek, pinned: false, alert: UsageLevel.Crit));
}
