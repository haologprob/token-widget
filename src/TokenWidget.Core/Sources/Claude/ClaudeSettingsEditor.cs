using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TokenWidget.Core.Sources.Claude;

/// <param name="PreviousToSave">The <c>statusLine</c> object that was there before (JSON), to keep in the widget's own
/// settings for chaining and for Disconnect; null when there was none.</param>
public sealed record ConnectResult(bool Ok, string? Error, string? PreviousToSave);

/// <summary>What Disconnect did. <see cref="NotConnected"/>: the status line doesn't run this app's relay (never connected, or the
/// user or another tool replaced it), so it was left alone. <see cref="Failed"/>: the file couldn't be read, parsed or
/// written right now; nothing changed.</summary>
public enum DisconnectOutcome { Restored, NotConnected, Failed }

/// <summary>
/// The one change HaoLogProb Token Widget ever makes to Claude Code's settings: point <c>statusLine</c> at the relay (Connect) and
/// put it back exactly (Disconnect). Only the <c>statusLine</c> key is touched, through a JSON DOM, written atomically.
/// </summary>
public static class ClaudeSettingsEditor
{
    public const string InvalidJsonError = "Claude Code's settings.json isn't valid JSON; nothing was changed.";

    static string WriteError(Exception ex) => $"Couldn't change Claude Code's settings.json ({ex.Message.TrimEnd('.')}); nothing was changed.";

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json");

    static string BackupPath(string settingsPath, string id) => settingsPath + "." + id.ToLowerInvariant() + "-backup";

    /// <summary>A backup made under the former name is the older one, from before any change, so it counts.</summary>
    static bool HasBackup(string settingsPath) =>
        File.Exists(BackupPath(settingsPath, AppIdentity.Id)) || File.Exists(BackupPath(settingsPath, AppIdentity.FormerId));

    /// <summary>
    /// A command line that runs in both shells Claude Code may use. A bare forward-slash path works in Git Bash and in
    /// PowerShell; a path with spaces must be quoted, and PowerShell then needs the call operator.
    /// </summary>
    public static string RelayCommand(string exePath, bool gitBashAvailable)
    {
        var path = exePath.Replace('\\', '/');
        if (!path.Contains(' ')) return $"{path} {StatusLineRelay.Flag}";
        return gitBashAvailable ? $"\"{path}\" {StatusLineRelay.Flag}" : $"& \"{path}\" {StatusLineRelay.Flag}";
    }

    /// <summary>True only when the status line runs exactly this relay command. Anything else (another tool's line, an
    /// older relay path, an unreadable file) shows as not connected, and the app doesn't fight it.</summary>
    public static bool IsConnected(string settingsPath, string relayCommand) =>
        TryLoad(settingsPath, out var root) && root is not null && CommandOf(root) == relayCommand;

    /// <summary>What Connect would save as the previous status line, without changing anything. Lets the caller save
    /// its own copy first, so the relay never runs without it.</summary>
    public static ConnectResult Preview(string settingsPath, string? alreadySavedPrevious)
    {
        if (!TryLoad(settingsPath, out var root) || root is null) return new ConnectResult(false, InvalidJsonError, null);
        return new ConnectResult(true, null, PreviousOf(root, alreadySavedPrevious));
    }

    static string? PreviousOf(JsonObject root, string? alreadySavedPrevious) =>
        root["statusLine"] is not { } current ? null
        : StatusLineRelay.IsRelayCommand(CommandOf(root)) ? alreadySavedPrevious
        : current.ToJsonString();

    public static ConnectResult Connect(string settingsPath, string relayCommand, string? alreadySavedPrevious)
    {
        if (!TryLoad(settingsPath, out var root) || root is null) return new ConnectResult(false, InvalidJsonError, null);

        // Re-Connect, or Connect after the exe moved: the saved previous stays; the relay is never saved as "previous".
        var previous = PreviousOf(root, alreadySavedPrevious);

        var line = root["statusLine"] is JsonObject obj ? (JsonObject)obj.DeepClone() : new JsonObject();
        line["type"] = "command";
        line["command"] = relayCommand;
        root["statusLine"] = line;

        try
        {
            if (File.Exists(settingsPath) && !HasBackup(settingsPath))
                File.Copy(settingsPath, BackupPath(settingsPath, AppIdentity.Id));
            Save(settingsPath, root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new ConnectResult(false, WriteError(ex), null); }
        return new ConnectResult(true, null, previous);
    }

    /// <summary>Puts the saved status line back exactly, or removes the key when there was none. Changes nothing when
    /// the status line no longer runs this app's relay (the user or another tool replaced it).</summary>
    public static DisconnectOutcome Disconnect(string settingsPath, string relayCommand, string? previous)
    {
        if (!File.Exists(settingsPath)) return DisconnectOutcome.NotConnected;
        if (!TryLoad(settingsPath, out var root) || root is null) return DisconnectOutcome.Failed;
        var command = CommandOf(root);
        if (command != relayCommand && !StatusLineRelay.IsRelayCommand(command)) return DisconnectOutcome.NotConnected;

        JsonNode? restored = null;
        if (previous is not null)
            try { restored = JsonNode.Parse(previous); } catch (JsonException) { }
        if (restored is null) root.Remove("statusLine");
        else root["statusLine"] = restored;
        try { Save(settingsPath, root); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return DisconnectOutcome.Failed; }
        return DisconnectOutcome.Restored;
    }

    static string? CommandOf(JsonObject root) =>
        root["statusLine"] is JsonObject line && line["command"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>False when the file can't be read or isn't a JSON object; a missing file reads as an empty object.</summary>
    static bool TryLoad(string path, out JsonObject? root)
    {
        root = null;
        try
        {
            if (!File.Exists(path)) { root = new JsonObject(); return true; }
            root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            return root is not null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return false; }
    }

    static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>How the file is laid out on disk: kept as found, so Disconnect leaves it byte for byte as it was. A new
    /// file gets Claude Code's own style (LF, final newline, no BOM).</summary>
    sealed record FileLayout(string NewLine, bool FinalNewline, bool Bom)
    {
        public static FileLayout Of(string path)
        {
            if (!File.Exists(path)) return new("\n", true, false);
            var bytes = File.ReadAllBytes(path);
            var bom = bytes.AsSpan().StartsWith(Utf8Bom);
            var text = System.Text.Encoding.UTF8.GetString(bom ? bytes[3..] : bytes);
            var newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return new(newline, text.EndsWith('\n'), bom);
        }
    }

    static void Save(string path, JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var layout = FileLayout.Of(path);
        var tmp = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            using (var fs = File.Create(tmp))
            {
                if (layout.Bom) fs.Write(Utf8Bom);
                using (var w = new Utf8JsonWriter(fs, new JsonWriterOptions
                {
                    Indented = true, NewLine = layout.NewLine, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }))
                    root.WriteTo(w);
                if (layout.FinalNewline) fs.Write(System.Text.Encoding.UTF8.GetBytes(layout.NewLine));
            }
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
