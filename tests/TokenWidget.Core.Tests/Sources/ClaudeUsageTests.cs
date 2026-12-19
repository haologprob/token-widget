using TokenWidget.Core.Model;
using TokenWidget.Core.Sources;
using TokenWidget.Core.Sources.Antigravity;
using TokenWidget.Core.Sources.Claude;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests.Sources;

public class ClaudeUsageTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
    static string Good => Fixture.Read("claude-usage.jsonl");

    sealed class FakeRunner(string version, ProcessResult usage) : IProcessRunner
    {
        public string Version { get; set; } = version;
        public List<string[]> Calls { get; } = [];
        public IDictionary<string, string>? Env { get; private set; }
        public int Checks => Calls.Count(a => a[0] == "-p");
        public Task<ProcessResult> RunAsync(string exe, string[] args, IDictionary<string, string> env, TimeSpan timeout, CancellationToken ct)
        {
            Calls.Add(args);
            Env = env;
            return Task.FromResult(args[0] == "--version" ? new ProcessResult(0, Version + " (Claude Code)\n", false) : usage);
        }
    }

    static FakeRunner Runner(string? output = null, string version = "2.1.352", int exit = 0, bool timedOut = false) =>
        new(version, new ProcessResult(exit, output ?? Good, timedOut));

    static Task<ToolReading> Check(FakeRunner r, Action? onSpent = null, string? exe = "claude.exe") =>
        new ClaudeUsageSource(r, () => exe, () => Now, onSpent ?? (() => { })).ReadAsync(CancellationToken.None);

    // ---------- the report ----------

    [Fact]
    public void Parse_LimitsToWindows_SameIdsAsTheStatusLine()
    {
        var w = ClaudeUsageParser.Parse(Good)!;
        Assert.Equal(["five_hour", "seven_day", "weekly_scoped_opus"], w.Select(x => x.Id));
        Assert.Equal(["5-hour", "Weekly", "Weekly · Opus"], w.Select(x => x.Label));
        Assert.Equal([42, 17, 5], w.Select(x => x.UsedPercent));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 14, 20, 0, TimeSpan.Zero), w[0].ResetsAt);
        Assert.Null(w[2].ResetsAt);
    }

    [Fact]
    public void Parse_UnknownKind_KeptWithReadableLabel()
    {
        var w = Assert.Single(ClaudeUsageParser.Parse(Report("""[{"kind":"monthly_all","percent":9}]"""))!);
        Assert.Equal("monthly_all", w.Id);
        Assert.Equal("Monthly all", w.Label);
    }

    [Fact]
    public void Parse_UsageCreditsOn_AddsSpend()
    {
        var w = ClaudeUsageParser.Parse(Report("[]", """{"is_enabled":true,"monthly_limit":50,"used_credits":56}"""))!;
        Assert.Equal(("spend_limit", "Spend", 112.0), (Assert.Single(w).Id, w[0].Label, w[0].UsedPercent));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1]\n\"x\"\nnull")]
    [InlineData("""{"type":"assistant","message":{"model":"<synthetic>","content":[]}}""")]
    public void Parse_NoReport_ReturnsNull(string output) => Assert.Null(ClaudeUsageParser.Parse(output));

    static string Report(string limits, string extra = "null") =>
        """{"type":"assistant","message":{"model":"<synthetic>"},"usage_report":{"rate_limits":""" + "{\"limits\":" + limits + ",\"extra_usage\":" + extra + "}}}";

    // ---------- did it spend anything? ----------

    [Fact]
    public void Activity_FreeReport_None() => Assert.False(ClaudeUsageParser.ReportsModelActivity(Good));

    [Theory]
    [InlineData("""{"type":"assistant","message":{"model":"claude-haiku-5-5"}}""")]
    [InlineData("""{"type":"assistant","message":{"model":"<synthetic>","usage":{"output_tokens":3}}}""")]
    [InlineData("""{"type":"result","total_cost_usd":0.0297}""")]
    [InlineData("""{"type":"result","usage":{"cache_read_input_tokens":649}}""")]
    [InlineData("""{"type":"result","modelUsage":{"claude-haiku-5-5":{}}}""")]
    public void Activity_AnySign_IsReported(string line) => Assert.True(ClaudeUsageParser.ReportsModelActivity("{}\n" + line));

    // ---------- the check ----------

    [Fact]
    public async Task Check_Ok()
    {
        var r = await Check(Runner());
        Assert.Equal(ReadingStatus.Ok, r.Status);
        Assert.Null(r.Message);
        Assert.Equal(Now, r.CapturedAt);
        Assert.Equal(42, r.Windows[0].UsedPercent);
    }

    [Fact]
    public async Task Check_AsksOnlyForTheReport_WithNothingElseLoaded_AndACap()
    {
        var run = Runner();
        await Check(run);
        var a = run.Calls.Single(x => x[0] == "-p");
        Assert.Equal("/usage", a[1]);
        string After(string flag) => a[Array.IndexOf(a, flag) + 1];
        Assert.Equal("stream-json", After("--output-format"));
        Assert.Equal("", After("--tools"));
        Assert.Equal("", After("--setting-sources")); // none of the user's hooks or plugins run
        Assert.Equal("0.0001", After("--max-budget-usd"));
        Assert.Equal("haiku", After("--model")); // if it ever did reach a model, the cheapest one
        Assert.Contains("--strict-mcp-config", a);
        Assert.Contains("--no-session-persistence", a);
        Assert.Equal("1", run.Env!["DISABLE_AUTOUPDATER"]);
    }

    [Theory]
    [InlineData("2.1.276")]
    [InlineData("1.0.0")]
    [InlineData("garbage")]
    public async Task Check_OldVersion_NeverAsks(string version)
    {
        var run = Runner(version: version);
        var r = await Check(run);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Update Claude Code in a terminal: claude update", r.Message);
        Assert.Equal(0, run.Checks);
    }

    [Fact]
    public async Task Check_UpdatedLater_WorksWithoutRestart()
    {
        var run = Runner(version: "2.0.0");
        var s = new ClaudeUsageSource(run, () => "claude.exe", () => Now, () => { });
        await s.ReadAsync(CancellationToken.None);
        run.Version = "2.1.352";
        Assert.Equal(ReadingStatus.Ok, (await s.ReadAsync(CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Check_NotInstalled()
    {
        var r = await Check(Runner(), exe: null);
        Assert.Equal(ReadingStatus.Unavailable, r.Status);
        Assert.Equal("Needs Claude Code for the terminal", r.Message);
    }

    [Fact]
    public async Task Check_NoReport_AsksToSignIn()
    {
        var r = await Check(Runner("""{"type":"assistant","message":{"model":"<synthetic>"}}"""));
        Assert.Equal(ReadingStatus.SignedOut, r.Status);
        Assert.Equal("Run claude in a terminal and sign in (Pro/Max)", r.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"limits":null}""")]
    public async Task Check_LimitsMissingForNow_IsAnError(string limits)
    {
        var r = await Check(Runner("""{"type":"assistant","message":{"model":"<synthetic>"},"usage_report":{"rate_limits":""" + limits + "}}"));
        Assert.Equal(ReadingStatus.Error, r.Status);
        Assert.Equal("Claude Code couldn't get your limits", r.Message);
    }

    [Fact]
    public async Task Check_TimedOut() => Assert.Equal("Claude Code timed out", (await Check(Runner("", timedOut: true))).Message);

    [Fact]
    public async Task Check_Failed() => Assert.Equal(ReadingStatus.Error, (await Check(Runner("", exit: 1))).Status);

    [Fact]
    public async Task Check_ThatSpent_StopsForGood_EvenWhenItAlsoFailed()
    {
        var spent = 0;
        var run = Runner("""{"type":"result","total_cost_usd":0.03}""", exit: 1);
        var s = new ClaudeUsageSource(run, () => "claude.exe", () => Now, () => spent++);
        var first = await s.ReadAsync(CancellationToken.None);
        await s.ReadAsync(CancellationToken.None);
        Assert.Equal(ReadingStatus.Unavailable, first.Status);
        Assert.Equal(ClaudeUsageSource.StoppedMessage, first.Message);
        Assert.Equal(1, spent);
        Assert.Equal(1, run.Checks);
    }

    [Fact]
    public async Task Check_TurnedBackOn_ChecksAgain()
    {
        var run = Runner("""{"type":"result","total_cost_usd":0.03}""");
        var s = new ClaudeUsageSource(run, () => "claude.exe", () => Now, () => { });
        await s.ReadAsync(CancellationToken.None);
        s.Resume();
        await s.ReadAsync(CancellationToken.None);
        Assert.Equal(2, run.Checks);
    }

    // ---------- check and status line together ----------

    sealed class Fixed(ToolReading r) : IUsageSource
    {
        public int Reads { get; private set; }
        public string ToolId => ToolIds.Claude;
        public Task<ToolReading> ReadAsync(CancellationToken ct) { Reads++; return Task.FromResult(r); }
    }

    static ToolReading Reading(ReadingStatus s, string? message, params double[] pct) =>
        new(ToolIds.Claude, null, [.. pct.Select(p => new LimitWindow("five_hour", "5-hour", p, null))], s, message, Now);

    static async Task<(ToolReading Reading, int Checks)> Both(ClaudeCheck state, ToolReading check, ToolReading line)
    {
        var c = new Fixed(check);
        var r = await new ClaudeSource(c, new Fixed(line), () => state, () => Now).ReadAsync(CancellationToken.None);
        return (r, c.Reads);
    }

    [Fact]
    public async Task Both_CheckWins_WhenItWorks() =>
        Assert.Equal(42, (await Both(ClaudeCheck.On, Reading(ReadingStatus.Ok, null, 42), Reading(ReadingStatus.Ok, null, 30))).Reading.Windows[0].UsedPercent);

    [Fact]
    public async Task Both_CheckFails_FreshStatusLineIsUsed() =>
        Assert.Equal(30, (await Both(ClaudeCheck.On, Reading(ReadingStatus.Error, "x"), Reading(ReadingStatus.Ok, null, 30))).Reading.Windows[0].UsedPercent);

    [Fact]
    public async Task Both_CheckCantRun_OldStatusLineStillShows() =>
        Assert.Equal(30, (await Both(ClaudeCheck.On, Reading(ReadingStatus.Unavailable, "x"), Reading(ReadingStatus.Stale, "y", 30))).Reading.Windows[0].UsedPercent);

    [Fact]
    public async Task Both_CheckFailsOnce_OldStatusLineDoesNotReplaceNewerNumbers() =>
        Assert.Empty((await Both(ClaudeCheck.On, Reading(ReadingStatus.Error, "x"), Reading(ReadingStatus.Stale, "y", 30))).Reading.Windows);

    [Fact]
    public async Task Both_NeitherWorks_SaysWhatTheCheckNeeds() =>
        Assert.Equal("install it", (await Both(ClaudeCheck.On, Reading(ReadingStatus.Unavailable, "install it"), Reading(ReadingStatus.SignedOut, "connect"))).Reading.Message);

    [Fact]
    public async Task Both_Off_OnlyTheStatusLine()
    {
        var (r, checks) = await Both(ClaudeCheck.Off, Reading(ReadingStatus.Ok, null, 42), Reading(ReadingStatus.SignedOut, "connect"));
        Assert.Equal("connect", r.Message);
        Assert.Equal(0, checks);
    }

    [Fact]
    public async Task Both_Stopped_NeverChecks_AndSaysSo()
    {
        var (r, checks) = await Both(ClaudeCheck.Stopped, Reading(ReadingStatus.Ok, null, 42), Reading(ReadingStatus.SignedOut, "connect"));
        Assert.Equal(ClaudeUsageSource.StoppedMessage, r.Message);
        Assert.Equal(0, checks);
    }

    // ---------- finding it, and where it runs ----------

    [Fact]
    public void Find_OwnInstallFirst_ThenPath()
    {
        using var d = new TempDir();
        string Exe(string dir) { Directory.CreateDirectory(d.File(dir)); var p = Path.Combine(d.File(dir), "claude.exe"); File.WriteAllText(p, ""); return p; }
        Assert.Null(ClaudeUsageSource.Find(d.File("home"), d.File("tools")));
        var onPath = Exe("tools");
        Assert.Equal(onPath, ClaudeUsageSource.Find(d.File("home"), "  ;" + d.File("tools")));
        var own = Exe(Path.Combine("home", ".local", "bin"));
        Assert.Equal(own, ClaudeUsageSource.Find(d.File("home"), d.File("tools")));
    }

    /// <summary>Otherwise a check that hung after reaching a model would look harmless.</summary>
    [Fact]
    public async Task Runner_TimedOut_KeepsWhatWasSaid()
    {
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var r = await new ProcessRunner().RunAsync(cmd, ["/c", "echo", "said", "&", "ping", "-n", "20", "127.0.0.1", ">nul"],
            new Dictionary<string, string>(), TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.True(r.TimedOut);
        Assert.Equal("said", r.StdOut.Trim());
    }

    /// <summary>Claude Code remembers every folder it runs in, so a throwaway folder per check would pile up in its data.</summary>
    [Fact]
    public async Task Runner_WithAFolder_AlwaysRunsThere_AndKeepsIt()
    {
        using var d = new TempDir();
        var folder = d.File("claude-check");
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        for (var i = 0; i < 2; i++)
        {
            var r = await new ProcessRunner(folder).RunAsync(cmd, ["/c", "cd"], new Dictionary<string, string>(), TimeSpan.FromSeconds(10), CancellationToken.None);
            Assert.Equal(folder, r.StdOut.Trim(), ignoreCase: true);
        }
        Assert.True(Directory.Exists(folder));
    }
}
