using TokenWidget.Core.Format;

namespace TokenWidget.Core.Tests.Format;

public class ResetTextTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Fact] public void ResetText_Under24h() => Assert.Equal("resets in 1h 48m", ResetText.Reset(Now.AddMinutes(108), Now));
    [Fact] public void ResetText_UnderOneHour_OmitsHours() => Assert.Equal("resets in 40m", ResetText.Reset(Now.AddMinutes(40), Now));
    [Fact] public void ResetText_24hOrMore() => Assert.Equal("resets Fri 9:00 AM", ResetText.Reset(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero), Now));
    [Fact] public void ResetText_PastTime_ShowsResetting() => Assert.Equal("resetting…", ResetText.Reset(Now.AddSeconds(-5), Now));
    [Fact] public void ResetText_Null_IsEmpty() => Assert.Equal("", ResetText.Reset(null, Now));

    [Fact]
    public void Updated_Seconds_And_Minutes()
    {
        Assert.Equal("Updated 30s ago", ResetText.Updated(Now.AddSeconds(-30), Now));
        Assert.Equal("Updated 4m ago", ResetText.Updated(Now.AddMinutes(-4), Now));
    }

    [Theory]
    [InlineData(47, "as of 47h ago")]
    [InlineData(48, "as of 2d ago")]
    [InlineData(77, "as of 3d ago")]
    public void AsOf_TwoDaysOrMore_ShowsDays(int hours, string text) =>
        Assert.Equal(text, ResetText.AsOf(Now.AddHours(-hours), Now));

    [Fact]
    public void AsOf_Hours()
    {
        Assert.Equal("as of 2h ago", ResetText.AsOf(Now.AddHours(-2), Now));
        Assert.Equal("as of 15m ago", ResetText.AsOf(Now.AddMinutes(-15), Now));
    }
}
