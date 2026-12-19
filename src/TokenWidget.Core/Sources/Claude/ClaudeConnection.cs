namespace TokenWidget.Core.Sources.Claude;

/// <summary>Connect and Disconnect as one step each. The widget's copy of the user's previous status line lives in its own file
/// beside the hand-off, where the relay reads it. Order matters, because Claude Code runs the relay the moment its
/// settings change: the copy is written before Claude's settings, and forgotten only once the relay is gone from them.</summary>
public sealed class ClaudeConnection(string claudeSettingsPath, string relayCommand, string previousPath)
{
    const string SaveError = AppIdentity.DisplayName + " couldn't save its copy of your status line; nothing was changed.";

    public string SettingsPath => claudeSettingsPath;
    public string RelayCommand => relayCommand;

    public bool IsConnected() => ClaudeSettingsEditor.IsConnected(claudeSettingsPath, relayCommand);

    /// <summary>The saved previous status line (its JSON), or null when there is none or it can't be read now.</summary>
    public static string? ReadPrevious(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var r = new StreamReader(fs);
            var text = r.ReadToEnd();
            return text.Length == 0 ? null : text;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Null on success, else the message to show. On failure nothing has changed.</summary>
    public string? Connect()
    {
        var saved = ReadPrevious(previousPath);
        var preview = ClaudeSettingsEditor.Preview(claudeSettingsPath, saved);
        if (!preview.Ok) return preview.Error;

        var hadFile = File.Exists(previousPath);
        try { WritePrevious(preview.PreviousToSave); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return SaveError; }

        var r = ClaudeSettingsEditor.Connect(claudeSettingsPath, relayCommand, saved);
        if (r.Ok) return null;
        try { if (hadFile) WritePrevious(saved); else File.Delete(previousPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return r.Error;
    }

    /// <summary>Null on success, else the message to show. The saved copy is kept until the relay is out of Claude's
    /// settings, so a Disconnect that fails can simply be tried again.</summary>
    public string? Disconnect()
    {
        switch (ClaudeSettingsEditor.Disconnect(claudeSettingsPath, relayCommand, ReadPrevious(previousPath)))
        {
            case DisconnectOutcome.Failed:
                return "Couldn't change Claude Code's settings.json right now; nothing was changed. Try again in a moment.";
            default:
                try { File.Delete(previousPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                return null;
        }
    }

    void WritePrevious(string? json)
    {
        if (json is null) { File.Delete(previousPath); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(previousPath)!);
        var tmp = $"{previousPath}.{Environment.ProcessId}.tmp";
        try
        {
            File.WriteAllText(tmp, json);
            File.Move(tmp, previousPath, overwrite: true);
        }
        finally { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
