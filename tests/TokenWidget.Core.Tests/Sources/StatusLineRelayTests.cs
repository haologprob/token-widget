using System.Diagnostics;
using System.Text;
using TokenWidget.Core.Sources.Claude;

namespace TokenWidget.Core.Tests.Sources;

public class StatusLineRelayTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1738400000);

    sealed class FakeShell(int exit = 0, string stdout = "") : IShellRunner
    {
        public List<(string Command, byte[] Stdin)> Calls { get; } = [];
        public ShellResult Run(string command, byte[] stdin, TimeSpan timeout)
        {
            Calls.Add((command, stdin));
            return new ShellResult(exit, Encoding.UTF8.GetBytes(stdout));
        }
    }

    static (int Exit, byte[] Out) Relay(byte[] input, string handoff, string? previous, IShellRunner shell)
    {
        using var stdout = new MemoryStream();
        int exit = StatusLineRelay.Run(new MemoryStream(input), stdout, handoff, previous, shell, () => Now);
        return (exit, stdout.ToArray());
    }

    static byte[] Full => Encoding.UTF8.GetBytes(Fixture.Read("statusline-full.json"));

    [Fact]
    public void Relay_WritesHandoff()
    {
        using var d = new TempDir();
        var path = Path.Combine(d.Path, "local", "claude-statusline.json");
        Relay(Full, path, null, new FakeShell());
        var h = StatusLine.Read(path)!;
        Assert.Equal(["five_hour", "seven_day"], h.Windows.Select(w => w.Id));
        Assert.Equal(Now, h.CapturedAt);
    }

    [Fact]
    public void Relay_ChainsStdoutAndExitCode()
    {
        using var d = new TempDir();
        var shell = new FakeShell(3, "other-tool line\n");
        var (exit, output) = Relay(Full, d.File("h.json"), """{"type":"command","command":"x","padding":2}""", shell);
        Assert.Equal(3, exit);
        Assert.Equal("other-tool line\n", Encoding.UTF8.GetString(output));
        var call = Assert.Single(shell.Calls);
        Assert.Equal("x", call.Command);
        Assert.Equal(Full, call.Stdin);
    }

    [Fact]
    public void Relay_NoPrevious_PrintsNothingExitsZero()
    {
        using var d = new TempDir();
        var shell = new FakeShell(5, "should not run");
        var (exit, output) = Relay(Full, d.File("h.json"), null, shell);
        Assert.Equal(0, exit);
        Assert.Empty(output);
        Assert.Empty(shell.Calls);
    }

    [Theory]
    [InlineData("""{"type":"static","command":"x"}""")]
    [InlineData("""{"type":"command","command":""}""")]
    [InlineData("""{"type":"command"}""")]
    [InlineData("not json")]
    public void Relay_UnusablePrevious_PrintsNothingExitsZero(string previous)
    {
        using var d = new TempDir();
        var shell = new FakeShell(5, "nope");
        var (exit, output) = Relay(Full, d.File("h.json"), previous, shell);
        Assert.Equal(0, exit);
        Assert.Empty(output);
        Assert.Empty(shell.Calls);
    }

    [Fact]
    public void Relay_PreviousIsItself_NotChained()
    {
        using var d = new TempDir();
        var shell = new FakeShell(0, "loop");
        var (exit, _) = Relay(Full, d.File("h.json"), """{"type":"command","command":"C:/old/HaoLogProbTokenWidget.exe --claude-statusline"}""", shell);
        Assert.Equal(0, exit);
        Assert.Empty(shell.Calls);
    }

    [Fact]
    public void Relay_PreviousIsFormerNameRelay_NotChained()
    {
        using var d = new TempDir();
        var shell = new FakeShell(0, "loop");
        var (exit, _) = Relay(Full, d.File("h.json"), """{"type":"command","command":"C:/old/MeowKOTokenWidget.exe --claude-statusline"}""", shell);
        Assert.Equal(0, exit);
        Assert.Empty(shell.Calls);
    }

    [Fact]
    public void Relay_HandoffWriteFails_StillChains()
    {
        using var d = new TempDir();
        File.WriteAllText(d.File("blocker"), "a file, not a folder");
        var shell = new FakeShell(7, "still here");
        var (exit, output) = Relay(Full, Path.Combine(d.File("blocker"), "claude-statusline.json"), """{"type":"command","command":"x"}""", shell);
        Assert.Equal(7, exit);
        Assert.Equal("still here", Encoding.UTF8.GetString(output));
        Assert.Single(shell.Calls);
    }

    sealed class ClosedPipe : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("The pipe has been ended.");
        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("The pipe has been ended.");
        public override void Flush() => throw new IOException("The pipe has been ended.");
    }

    [Fact]
    public void Relay_StdoutClosed_StillReturnsExitCode()
    {
        // Claude Code cancels a status line run when a new update arrives; the pipe may be gone by the time we write.
        using var d = new TempDir();
        int exit = StatusLineRelay.Run(new MemoryStream(Full), new ClosedPipe(), d.File("h.json"),
            """{"type":"command","command":"x"}""", new FakeShell(2, "line"), () => Now);
        Assert.Equal(2, exit);
        Assert.True(File.Exists(d.File("h.json")));
    }

    [Fact]
    public void Relay_GarbageStdin_StillChains()
    {
        using var d = new TempDir();
        var garbage = new byte[] { 0xff, 0x00, 0x7b };
        var shell = new FakeShell(0, "ok");
        var (exit, output) = Relay(garbage, d.File("h.json"), """{"type":"command","command":"x"}""", shell);
        Assert.Equal(0, exit);
        Assert.Equal("ok", Encoding.UTF8.GetString(output));
        Assert.Equal(garbage, Assert.Single(shell.Calls).Stdin);
        Assert.False(File.Exists(d.File("h.json")));
    }

    [Fact]
    public void Relay_EmptyPayload_KeepsStoredNumbers()
    {
        using var d = new TempDir();
        var path = d.File("h.json");
        StatusLine.Write(path, new StatusLineHandoff(Now.AddMinutes(-3), "2.1.348",
            [new HandoffWindow("five_hour", 23.5, Now.AddHours(1).ToUnixTimeSeconds())]));
        Relay(Encoding.UTF8.GetBytes(Fixture.Read("statusline-no-limits.json")), path, null, new FakeShell());
        Assert.Equal(23.5, StatusLine.Read(path)!.Windows.Single().UsedPercentage);
    }

    [Fact]
    public void ShellRunner_PassesStdinStdoutAndExitCode()
    {
        // Real child process, through the same shell Claude Code would pick (Git Bash here, else PowerShell).
        var command = ShellRunner.GitBashAvailable() ? "cat; exit 4" : "$input | Write-Output; exit 4";
        var r = new ShellRunner().Run(command, Encoding.UTF8.GetBytes("payload-bytes"), TimeSpan.FromSeconds(20));
        Assert.Equal(4, r.ExitCode);
        Assert.Equal("payload-bytes", Encoding.UTF8.GetString(r.StdOut).Trim());
    }

    [Fact]
    public void ShellRunner_KillsAtTimeout()
    {
        var command = ShellRunner.GitBashAvailable() ? "sleep 30" : "Start-Sleep 30";
        var sw = Stopwatch.StartNew();
        var r = new ShellRunner().Run(command, [], TimeSpan.FromSeconds(1));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"took {sw.Elapsed}");
        Assert.NotEqual(0, r.ExitCode);
    }

    [Fact]
    public void Relay_Speed()
    {
        using var d = new TempDir();
        var path = d.File("h.json");
        var shell = new FakeShell();
        var times = new List<double>();
        for (int i = 0; i < 200; i++)
        {
            var sw = Stopwatch.StartNew();
            Relay(Full, path, null, shell);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        Assert.True(times[189] < 50, $"p95 {times[189]:F1} ms");
    }
}
