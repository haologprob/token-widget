using TokenWidget.Core.Model;
using TokenWidget.Core.Sources.Antigravity;

namespace TokenWidget.Core.Tests.Sources;

public class AntigravityTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    sealed class FakeRunner(string version, ProcessResult usage) : IProcessRunner
    {
        public List<(string Exe, string[] Args, IDictionary<string, string> Env, TimeSpan Timeout)> Calls { get; } = [];
        public Task<ProcessResult> RunAsync(string exe, string[] args, IDictionary<string, string> env, TimeSpan timeout, CancellationToken ct)
        {
            Calls.Add((exe, args, env, timeout));
            return Task.FromResult(args[0] == "--version" ? new ProcessResult(0, version + "\n", false) : usage);
        }
    }

    static FakeRunner Ok(string version = "1.5.31") => new(version, new ProcessResult(0, Fixture.Read("agy-usage.json"), false));

    [Fact]
    public void Parse_Groups_ToWindows()
    {
        var w = AgyUsageParser.Parse(Fixture.Read("agy-usage.json"));
        Assert.Equal(["gemini-models_weekly", "gemini-models_5h", "claude-and-gpt-models_weekly", "claude-and-gpt-models_5h"], w.Select(x => x.Id));
        Assert.Equal(["Gemini Models · Weekly", "Gemini Models · 5-hour", "Claude and GPT models · Weekly", "Claude and GPT models · 5-hour"], w.Select(x => x.Label));
        Assert.Equal([26.5, 8.8, 54.3, 0.0], w.Select(x => Math.Round(x.UsedPercent, 1)));
        Assert.Equal(new DateTimeOffset(2026, 1, 19, 12, 0, 0, TimeSpan.Zero), w[0].ResetsAt);
        Assert.Null(w[3].ResetsAt);
    }

    [Fact]
    public void Parse_OwnModelsOnly_DropsClaudeAndGpt() =>
        Assert.Equal(["gemini-models_weekly", "gemini-models_5h"],
            AgyUsageParser.Parse(Fixture.Read("agy-usage.json"), includeOtherModels: false).Select(x => x.Id));

    [Fact]
    public void Parse_OwnModelsOnly_NoGeminiGroup_KeepsEverything() =>
        Assert.Equal(2, AgyUsageParser.Parse("""{"groups":[{"name":"Claude and GPT models","buckets":[{"window":"weekly","remaining_fraction":0.5},{"window":"5h","remaining_fraction":1}]}]}""", includeOtherModels: false).Count);

    [Fact]
    public void Parse_CamelCase()
    {
        var only = Assert.Single(AgyUsageParser.Parse(Fixture.Read("agy-usage-camel.json")));
        Assert.Equal(75.0, only.UsedPercent);
        Assert.Equal(new DateTimeOffset(2026, 1, 14, 15, 0, 0, TimeSpan.Zero), only.ResetsAt);
    }

    [Fact]
    public void Parse_NotUsageJson_ReturnsNone() => Assert.Empty(AgyUsageParser.Parse("""{"status":"ERROR"}"""));

    [Fact]
    public async Task ReadAsync_Ok()
    {
        var r = await new AntigravitySource(Ok(), "agy.exe", () => Now).ReadAsync(CancellationToken.None);
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Equal(["gemini-models_weekly", "gemini-models_5h"], r.Windows.Select(w => w.Id)); // its own models by default
    }

    [Fact]
    public async Task ReadAsync_OtherModelsOn_AddsClaudeAndGpt()
    {
        var r = await new AntigravitySource(Ok(), "agy.exe", () => Now, includeOtherModels: () => true).ReadAsync(CancellationToken.None);
        Assert.Equal(4, r.Windows.Count);
    }

    [Fact]
    public async Task OldVersion_ReturnsUnavailable()
    {
        var r = await new AntigravitySource(Ok("1.5.21"), "agy.exe", () => Now).ReadAsync(CancellationToken.None);
        Assert.Equal((ReadingStatus.Unavailable, "Update agy to v1.5.22 or later"), (r.Status, r.Message));
    }

    [Fact]
    public async Task NotFound_ReturnsUnavailable()
    {
        var r = await new AntigravitySource(Ok(), null, () => Now).ReadAsync(CancellationToken.None);
        Assert.Equal((ReadingStatus.Unavailable, "agy not found"), (r.Status, r.Message));
    }

    [Fact]
    public async Task NonZeroExit_ReturnsSignedOut()
    {
        var runner = new FakeRunner("1.5.31", new ProcessResult(1, "not signed in", false));
        var r = await new AntigravitySource(runner, "agy.exe", () => Now).ReadAsync(CancellationToken.None);
        Assert.Equal((ReadingStatus.SignedOut, "Run agy and sign in, then click Refresh"), (r.Status, r.Message));
    }

    [Fact]
    public async Task RunsWithDisableAutoUpdateEnv_AndTimeout()
    {
        var runner = Ok();
        await new AntigravitySource(runner, "agy.exe", () => Now).ReadAsync(CancellationToken.None);
        var usage = runner.Calls.Single(c => c.Args[0] == "usage");
        Assert.Equal(["usage", "--json"], usage.Args);
        Assert.Equal("true", usage.Env["AGY_CLI_DISABLE_AUTO_UPDATE"]);
        Assert.Equal(TimeSpan.FromSeconds(90), usage.Timeout);
        Assert.Equal("agy.exe", usage.Exe);
    }

    [Fact]
    public async Task VersionCheckedOncePerInstance()
    {
        var runner = Ok();
        var src = new AntigravitySource(runner, "agy.exe", () => Now);
        await src.ReadAsync(CancellationToken.None);
        await src.ReadAsync(CancellationToken.None);
        Assert.Single(runner.Calls, c => c.Args[0] == "--version");
    }

    [Fact]
    public async Task ModelActivityReported_StopsCallingAgy()
    {
        var spent = Fixture.Read("agy-usage.json").Replace("\"total_tokens\": 0", "\"total_tokens\": 12");
        var runner = new FakeRunner("1.5.31", new ProcessResult(0, spent, false));
        var src = new AntigravitySource(runner, "agy.exe", () => Now);
        var r = await src.ReadAsync(CancellationToken.None);
        Assert.Equal((ReadingStatus.Unavailable, "agy usage reported model activity — stopped"), (r.Status, r.Message));
        Assert.Empty(r.Windows);
        await src.ReadAsync(CancellationToken.None);
        Assert.Single(runner.Calls, c => c.Args[0] == "usage");
    }

    [Fact]
    public async Task TurnsReported_StopsCallingAgy()
    {
        var turns = Fixture.Read("agy-usage.json").Replace("\"num_turns\": 0", "\"num_turns\": 1");
        var r = await new AntigravitySource(new FakeRunner("1.5.31", new ProcessResult(0, turns, false)), "agy.exe", () => Now).ReadAsync(CancellationToken.None);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
    }
}
