using System.Text.Json.Nodes;
using TokenWidget.Core.Sources.Claude;

namespace TokenWidget.Core.Tests.Sources;

/// <summary>Connect and Disconnect as the widget runs them: its saved copy of the old status line and Claude Code's
/// settings must never get out of step, whatever fails.</summary>
public class ClaudeConnectionTests
{
    const string Relay = "C:/apps/HaoLogProbTokenWidget/HaoLogProbTokenWidget.exe --claude-statusline";
    const string OtherLine = """{"type":"command","command":"other-tool.cmd","padding":2}""";

    sealed record Paths(string Claude, string Previous);

    static (ClaudeConnection C, Paths P) Make(TempDir d, string? claudeJson = null, string? previousPath = null)
    {
        var p = new Paths(d.File("settings.json"), previousPath ?? Path.Combine(d.Path, "relay", "statusline-previous.json"));
        if (claudeJson is not null) File.WriteAllText(p.Claude, claudeJson);
        return (new ClaudeConnection(p.Claude, Relay, p.Previous), p);
    }

    static string? Command(string path) => JsonNode.Parse(File.ReadAllText(path))!["statusLine"]?["command"]?.GetValue<string>();

    [Fact]
    public void Connect_SavesPrevious_ForTheRelay()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""");
        Assert.Null(c.Connect());
        Assert.True(c.IsConnected());
        Assert.Equal(Relay, Command(p.Claude));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(OtherLine), JsonNode.Parse(ClaudeConnection.ReadPrevious(p.Previous)!)));
    }

    [Fact]
    public void Connect_PreviousCantBeSaved_ClaudeUntouched()
    {
        // The widget's copy is written first: if that fails, Claude Code's settings must not change at all.
        using var d = new TempDir();
        File.WriteAllText(d.File("blocker"), "a file, not a folder");
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""", Path.Combine(d.File("blocker"), "statusline-previous.json"));
        var bytes = File.ReadAllBytes(p.Claude);
        var error = c.Connect();
        Assert.NotNull(error);
        Assert.EndsWith("nothing was changed.", error);
        Assert.Equal(bytes, File.ReadAllBytes(p.Claude));
        Assert.False(c.IsConnected());
    }

    [Fact]
    public void Connect_ClaudeWriteFails_PreviousRolledBack()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""");
        string? error;
        using (new FileStream(p.Claude, FileMode.Open, FileAccess.Read, FileShare.Read))
            error = c.Connect();
        Assert.NotNull(error);
        Assert.False(File.Exists(p.Previous));
        Assert.False(c.IsConnected());
    }

    [Fact]
    public void Connect_InvalidJson_ChangesNothing()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, "{ nope");
        Assert.Equal(ClaudeSettingsEditor.InvalidJsonError, c.Connect());
        Assert.False(File.Exists(p.Previous));
        Assert.Equal("{ nope", File.ReadAllText(p.Claude));
    }

    [Fact]
    public void Disconnect_Restores_AndForgetsPrevious()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""");
        c.Connect();
        Assert.Null(c.Disconnect());
        Assert.Equal("other-tool.cmd", Command(p.Claude));
        Assert.Null(ClaudeConnection.ReadPrevious(p.Previous));
    }

    [Fact]
    public void Disconnect_UnreadableSettings_KeepsPrevious()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""");
        c.Connect();
        string? error;
        using (new FileStream(p.Claude, FileMode.Open, FileAccess.Read, FileShare.None))
            error = c.Disconnect();
        Assert.NotNull(error);
        Assert.Equal(OtherLine.Replace(" ", ""), ClaudeConnection.ReadPrevious(p.Previous)!.Replace(" ", ""));
        Assert.Null(c.Disconnect()); // once readable again, it restores the line
        Assert.Equal("other-tool.cmd", Command(p.Claude));
    }

    [Fact]
    public void Disconnect_AfterDrift_LeavesOtherTool_ForgetsPrevious()
    {
        using var d = new TempDir();
        var (c, p) = Make(d, $$"""{"statusLine":{{OtherLine}}}""");
        c.Connect();
        File.WriteAllText(p.Claude, """{"statusLine":{"type":"command","command":"other.cmd"}}""");
        Assert.Null(c.Disconnect());
        Assert.Equal("other.cmd", Command(p.Claude));
        Assert.Null(ClaudeConnection.ReadPrevious(p.Previous));
    }

    [Fact]
    public void ReadPrevious_MissingOrUnreadable_Null()
    {
        using var d = new TempDir();
        Assert.Null(ClaudeConnection.ReadPrevious(d.File("none.json")));
    }
}
