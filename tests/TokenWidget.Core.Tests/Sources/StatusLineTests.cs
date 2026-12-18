using System.Text.Json;
using TokenWidget.Core.Json;
using TokenWidget.Core.Sources.Claude;

namespace TokenWidget.Core.Tests.Sources;

public class StatusLineTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1738400000); // before every fixture reset

    static StatusLineHandoff Handoff(DateTimeOffset at, params HandoffWindow[] w) => new(at, "2.1.348", [.. w]);

    [Fact]
    public void Parse_Full()
    {
        var h = StatusLine.Parse(Fixture.Read("statusline-full.json"), Now)!;
        Assert.Equal("2.1.348", h.Version);
        Assert.Equal(Now, h.CapturedAt);
        Assert.Equal(
            [new HandoffWindow("five_hour", 23.5, 1738425600), new HandoffWindow("seven_day", 41.2, 1738857600)],
            h.Windows);
    }

    [Fact]
    public void Parse_CopiesNothingElse()
    {
        var h = StatusLine.Parse(Fixture.Read("statusline-full.json"), Now)!;
        var json = JsonSerializer.Serialize(h, CoreJsonContext.Default.StatusLineHandoff);
        foreach (var leak in new[] { "cwd", "session", "transcript", "cost", "model", "example", "demo" })
            Assert.DoesNotContain(leak, json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_NoRateLimits_EmptyWindows()
    {
        var h = StatusLine.Parse(Fixture.Read("statusline-no-limits.json"), Now)!;
        Assert.Empty(h.Windows);
        Assert.Equal("2.1.348", h.Version);
    }

    [Fact]
    public void Parse_SpendOver100_Kept()
    {
        var h = StatusLine.Parse(Fixture.Read("statusline-spend-over.json"), Now)!;
        Assert.Equal(new HandoffWindow("spend_limit", 112, 1740787200, 56, 50, "monthly"), h.Windows.Single(w => w.Id == "spend_limit"));
        Assert.Equal(100, h.Windows.Single(w => w.Id == "five_hour").UsedPercentage);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[1,2]")]
    public void Parse_Garbage_Null(string payload) => Assert.Null(StatusLine.Parse(payload, Now));

    [Fact]
    public void Parse_WindowWithoutPercentage_Skipped()
    {
        var h = StatusLine.Parse("""{"rate_limits":{"five_hour":{"resets_at":1738425600},"seven_day":{"used_percentage":"x"}}}""", Now)!;
        Assert.Empty(h.Windows);
    }

    [Fact]
    public void Merge_EmptyPayload_KeepsRealNumbers()
    {
        var earlier = Now.AddMinutes(-20);
        var existing = Handoff(earlier, new HandoffWindow("five_hour", 23.5, Now.AddHours(2).ToUnixTimeSeconds()));
        var merged = StatusLine.Merge(existing, Handoff(Now), Now);
        Assert.Same(existing, merged);
        Assert.Equal(earlier, merged.CapturedAt);
    }

    [Fact]
    public void Merge_EmptyPayload_ReplacesWhenAllReset()
    {
        var existing = Handoff(Now.AddHours(-6),
            new HandoffWindow("five_hour", 90, Now.AddHours(-1).ToUnixTimeSeconds()),
            new HandoffWindow("seven_day", 50, Now.AddSeconds(-1).ToUnixTimeSeconds()));
        var incoming = Handoff(Now);
        Assert.Same(incoming, StatusLine.Merge(existing, incoming, Now));
    }

    [Fact]
    public void Merge_EmptyPayload_ReplacesWhenNothingStored()
    {
        var incoming = Handoff(Now);
        Assert.Same(incoming, StatusLine.Merge(null, incoming, Now));
        Assert.Same(incoming, StatusLine.Merge(Handoff(Now.AddHours(-1)), incoming, Now));
    }

    [Fact]
    public void Merge_RealPayload_Replaces()
    {
        var existing = Handoff(Now.AddMinutes(-5), new HandoffWindow("five_hour", 10, Now.AddHours(2).ToUnixTimeSeconds()));
        var incoming = Handoff(Now, new HandoffWindow("five_hour", 11, Now.AddHours(2).ToUnixTimeSeconds()));
        Assert.Same(incoming, StatusLine.Merge(existing, incoming, Now));
    }

    [Fact]
    public void Read_CorruptFile_ReturnsNull()
    {
        using var d = new TempDir();
        File.WriteAllText(d.File("h.json"), """{"capt""");
        Assert.Null(StatusLine.Read(d.File("h.json")));
    }

    [Fact]
    public void Read_Missing_ReturnsNull()
    {
        using var d = new TempDir();
        Assert.Null(StatusLine.Read(d.File("nope.json")));
    }

    [Fact]
    public void WriteRead_RoundTrip()
    {
        using var d = new TempDir();
        var path = Path.Combine(d.Path, "nested", "claude-statusline.json");
        var h = StatusLine.Parse(Fixture.Read("statusline-spend-over.json"), Now)!;
        StatusLine.Write(path, h);
        var back = StatusLine.Read(path)!;
        Assert.Equal(h.CapturedAt, back.CapturedAt);
        Assert.Equal(h.Version, back.Version);
        Assert.Equal(h.Windows, back.Windows);
        Assert.False(File.Exists(path + ".tmp"));
    }
}
