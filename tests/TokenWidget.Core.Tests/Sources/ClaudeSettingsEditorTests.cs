using System.Text.Json.Nodes;
using TokenWidget.Core.Sources.Claude;

namespace TokenWidget.Core.Tests.Sources;

public class ClaudeSettingsEditorTests
{
    const string Relay = "C:/apps/HaoLogProbTokenWidget/HaoLogProbTokenWidget.exe --claude-statusline";
    const string OtherLine = """{"type":"command","command":"other-tool.cmd","padding":2,"refreshInterval":5}""";

    static string Settings(TempDir d) => d.File("settings.json");
    static JsonNode Json(string path) => JsonNode.Parse(File.ReadAllText(path))!;
    static string? Command(string path) => Json(path)["statusLine"]?["command"]?.GetValue<string>();

    [Fact]
    public void Connect_MissingFile_CreatesWithStatusLine()
    {
        using var d = new TempDir();
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.True(r.Ok);
        Assert.Null(r.PreviousToSave);
        Assert.Null(r.Error);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{"type":"command","command":"{{Relay}}"}"""), Json(Settings(d))["statusLine"]));
    }

    [Fact]
    public void Connect_PreservesOtherKeys()
    {
        using var d = new TempDir();
        const string original = """
            {
              "model": "opus",
              "env": { "A": "1", "PATHY": "C:\\x & y <z>" },
              "permissions": { "allow": ["Bash(git status)"], "deny": [] },
              "hooks": { "Stop": [ { "hooks": [ { "type": "command", "command": "echo done" } ] } ] },
              "statusLine": { "type": "command", "command": "other-tool.cmd" },
              "unicode": "café ☕"
            }
            """;
        File.WriteAllText(Settings(d), original);
        Assert.True(ClaudeSettingsEditor.Connect(Settings(d), Relay, null).Ok);
        var before = JsonNode.Parse(original)!;
        var after = Json(Settings(d));
        foreach (var key in new[] { "model", "env", "permissions", "hooks", "unicode" })
            Assert.True(JsonNode.DeepEquals(before[key], after[key]), key);
        Assert.Equal(Relay, Command(Settings(d)));
        Assert.Contains("café ☕", File.ReadAllText(Settings(d))); // not escaped to \u sequences
    }

    [Fact]
    public void Connect_KeepsPaddingAndRefreshInterval()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$"""{"statusLine":{{OtherLine}}}""");
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        var line = Json(Settings(d))["statusLine"]!;
        Assert.Equal(2, line["padding"]!.GetValue<int>());
        Assert.Equal(5, line["refreshInterval"]!.GetValue<int>());
        Assert.Equal("command", line["type"]!.GetValue<string>());
        Assert.Equal(Relay, line["command"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(OtherLine), JsonNode.Parse(r.PreviousToSave!)));
    }

    [Fact]
    public void Connect_WritesBackupOnce()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$"""{"statusLine":{{OtherLine}}}""");
        var backup = Settings(d) + ".haologprobtokenwidget-backup";
        ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.Equal($$"""{"statusLine":{{OtherLine}}}""", File.ReadAllText(backup));
        ClaudeSettingsEditor.Connect(Settings(d), Relay, OtherLine);
        Assert.Equal($$"""{"statusLine":{{OtherLine}}}""", File.ReadAllText(backup));
    }

    [Fact]
    public void Connect_InvalidJson_RefusesNoWrite()
    {
        using var d = new TempDir();
        var bytes = "{ \"model\": \"opus\", // a comment\n }"u8.ToArray();
        File.WriteAllBytes(Settings(d), bytes);
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.False(r.Ok);
        Assert.Equal("Claude Code's settings.json isn't valid JSON; nothing was changed.", r.Error);
        Assert.Equal(bytes, File.ReadAllBytes(Settings(d)));
        Assert.False(File.Exists(Settings(d) + ".haologprobtokenwidget-backup"));
    }

    [Fact]
    public void Connect_WhenAlreadyConnected_KeepsSavedPrevious()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$$"""{"statusLine":{"type":"command","command":"{{{Relay}}}"}}""");
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, OtherLine);
        Assert.True(r.Ok);
        Assert.Equal(OtherLine, r.PreviousToSave);
        Assert.Equal(Relay, Command(Settings(d)));
    }

    [Fact]
    public void Connect_AfterExeMoved_KeepsSavedPrevious()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), """{"statusLine":{"type":"command","command":"C:/old/HaoLogProbTokenWidget.exe --claude-statusline"}}""");
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, OtherLine);
        Assert.Equal(OtherLine, r.PreviousToSave);
        Assert.Equal(Relay, Command(Settings(d)));
    }

    const string FormerRelay = "C:/old/MeowKOTokenWidget.exe --claude-statusline";

    [Fact]
    public void Connect_OverFormerNameRelay_KeepsSavedPrevious()
    {
        // Otherwise the old program would be saved as the user's own status line, and Disconnect would bring it back.
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$$"""{"statusLine":{"type":"command","command":"{{{FormerRelay}}}"}}""");
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, OtherLine);
        Assert.Equal(OtherLine, r.PreviousToSave);
        Assert.Equal(Relay, Command(Settings(d)));
    }

    [Fact]
    public void Disconnect_FormerNameRelay_RestoresPrevious()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$$"""{"statusLine":{"type":"command","command":"{{{FormerRelay}}}"}}""");
        Assert.Equal(DisconnectOutcome.Restored, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, OtherLine));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(OtherLine), Json(Settings(d))["statusLine"]));
    }

    [Fact]
    public void Connect_FormerBackupExists_IsTheOneKept()
    {
        // The older backup is from before the very first change; a second one would hold the old program's line.
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$$"""{"statusLine":{"type":"command","command":"{{{FormerRelay}}}"}}""");
        File.WriteAllText(Settings(d) + ".meowkotokenwidget-backup", "original");
        Assert.True(ClaudeSettingsEditor.Connect(Settings(d), Relay, OtherLine).Ok);
        Assert.Equal("original", File.ReadAllText(Settings(d) + ".meowkotokenwidget-backup"));
        Assert.False(File.Exists(Settings(d) + ".haologprobtokenwidget-backup"));
    }

    [Fact]
    public void Disconnect_RestoresExactPrevious()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$"""{"model":"opus","statusLine":{{OtherLine}}}""");
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.Equal(DisconnectOutcome.Restored, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, r.PreviousToSave));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{"model":"opus","statusLine":{{OtherLine}}}"""), Json(Settings(d))));
    }

    [Fact]
    public void Disconnect_NoPrevious_RemovesKey()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), """{"model":"opus"}""");
        ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.Equal(DisconnectOutcome.Restored, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, null));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"model":"opus"}"""), Json(Settings(d))));
    }

    [Fact]
    public void Disconnect_AfterDrift_ChangesNothing()
    {
        using var d = new TempDir();
        var bytes = """{"statusLine":{"type":"command","command":"other.cmd"}}"""u8.ToArray();
        File.WriteAllBytes(Settings(d), bytes);
        Assert.Equal(DisconnectOutcome.NotConnected, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, OtherLine));
        Assert.Equal(bytes, File.ReadAllBytes(Settings(d)));
    }

    [Fact]
    public void Disconnect_MissingOrInvalidFile_ChangesNothing()
    {
        using var d = new TempDir();
        Assert.Equal(DisconnectOutcome.NotConnected, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, OtherLine));
        Assert.False(File.Exists(Settings(d)));
        File.WriteAllText(Settings(d), "{ nope");
        Assert.Equal(DisconnectOutcome.Failed, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, OtherLine));
        Assert.Equal("{ nope", File.ReadAllText(Settings(d)));
    }

    [Fact]
    public void Connect_LockedFile_ReturnsError_NoTempLeft()
    {
        using var d = new TempDir();
        File.WriteAllText(Settings(d), $$"""{"statusLine":{{OtherLine}}}""");
        ConnectResult r;
        using (new FileStream(Settings(d), FileMode.Open, FileAccess.Read, FileShare.Read)) // Claude Code or antivirus holds it
            r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.False(r.Ok);
        Assert.StartsWith("Couldn't change Claude Code's settings.json", r.Error);
        Assert.EndsWith("nothing was changed.", r.Error);
        Assert.Equal($$"""{"statusLine":{{OtherLine}}}""", File.ReadAllText(Settings(d)));
        Assert.Empty(Directory.GetFiles(d.Path, "*.tmp"));
    }

    [Fact]
    public void Disconnect_LockedFile_Failed_ChangesNothing()
    {
        using var d = new TempDir();
        ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        var bytes = File.ReadAllBytes(Settings(d));
        using (new FileStream(Settings(d), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(DisconnectOutcome.Failed, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, OtherLine));
        Assert.Equal(bytes, File.ReadAllBytes(Settings(d)));
    }

    // The file as Claude Code writes it, in the indented layout the editor also writes; only line endings, the final
    // newline and a BOM vary between machines and editors.
    static byte[] Layout(string newline, bool finalNewline, bool bom)
    {
        var text = string.Join(newline, "{", "  \"hooks\": {}," , "  \"statusLine\": {", "    \"type\": \"command\",",
            "    \"command\": \"other-tool.cmd\"", "  },", "  \"theme\": \"dark\"", "}") + (finalNewline ? newline : "");
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        return bom ? [0xEF, 0xBB, 0xBF, .. bytes] : bytes;
    }

    [Theory]
    [InlineData("\n", true, false)]   // Claude Code's own style
    [InlineData("\r\n", false, false)]
    [InlineData("\r\n", true, true)]
    public void ConnectThenDisconnect_RestoresTheFileByteForByte(string newline, bool finalNewline, bool bom)
    {
        using var d = new TempDir();
        var original = Layout(newline, finalNewline, bom);
        File.WriteAllBytes(Settings(d), original);
        var r = ClaudeSettingsEditor.Connect(Settings(d), Relay, null);
        Assert.True(r.Ok);
        var connected = File.ReadAllText(Settings(d));
        Assert.Equal(newline == "\n", !connected.Contains('\r'));
        Assert.Equal(DisconnectOutcome.Restored, ClaudeSettingsEditor.Disconnect(Settings(d), Relay, r.PreviousToSave));
        Assert.Equal(original, File.ReadAllBytes(Settings(d)));
    }

    [Fact]
    public void Connect_NoFile_WritesClaudeCodeStyle()
    {
        using var d = new TempDir();
        Assert.True(ClaudeSettingsEditor.Connect(Settings(d), Relay, null).Ok);
        var text = File.ReadAllText(Settings(d));
        Assert.DoesNotContain("\r", text);
        Assert.EndsWith("}\n", text);
    }

    [Fact]
    public void IsConnected_TrueOnlyForRelay()
    {
        using var d = new TempDir();
        Assert.False(ClaudeSettingsEditor.IsConnected(Settings(d), Relay));
        File.WriteAllText(Settings(d), $$"""{"statusLine":{{OtherLine}}}""");
        Assert.False(ClaudeSettingsEditor.IsConnected(Settings(d), Relay));
        File.WriteAllText(Settings(d), """{"statusLine":{"type":"command","command":"C:/old/HaoLogProbTokenWidget.exe --claude-statusline"}}""");
        Assert.False(ClaudeSettingsEditor.IsConnected(Settings(d), Relay)); // exe moved: Connect again rewrites it
        File.WriteAllText(Settings(d), "{ nope");
        Assert.False(ClaudeSettingsEditor.IsConnected(Settings(d), Relay));
        ClaudeSettingsEditor.Connect(d.File("fresh.json"), Relay, null);
        Assert.True(ClaudeSettingsEditor.IsConnected(d.File("fresh.json"), Relay));
    }

    [Fact]
    public void RelayCommand_Forms()
    {
        Assert.Equal("C:/a/b.exe --claude-statusline", ClaudeSettingsEditor.RelayCommand(@"C:\a\b.exe", true));
        Assert.Equal("C:/a/b.exe --claude-statusline", ClaudeSettingsEditor.RelayCommand(@"C:\a\b.exe", false));
        Assert.Equal("\"C:/Program Files/b.exe\" --claude-statusline", ClaudeSettingsEditor.RelayCommand(@"C:\Program Files\b.exe", true));
        Assert.Equal("& \"C:/Program Files/b.exe\" --claude-statusline", ClaudeSettingsEditor.RelayCommand(@"C:\Program Files\b.exe", false));
    }

    [Fact]
    public void DefaultPath_IsUserClaudeSettings() =>
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json"),
            ClaudeSettingsEditor.DefaultPath);
}
