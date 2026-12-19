namespace TokenWidget.Core.Storage;

/// <summary>Where the widget keeps its own files. Never another tool's folder.</summary>
/// <param name="root">Roaming data: settings, cache, alert history.</param>
/// <param name="relayRoot">Files the status line relay shares with the widget. The relay runs inside Claude Code, and a
/// packaged host (the Claude desktop app) can give that a private copy of AppData, so by default these live under the
/// user profile (<c>~/.haologprobtokenwidget</c>, beside <c>~/.claude</c>). Defaults to a "relay" folder under
/// <paramref name="root"/>, which keeps test fixtures self-contained.</param>
public sealed class AppPaths(string root, string? relayRoot = null)
{
    public static AppPaths Default { get; } = For(AppIdentity.Id);

    /// <summary>Where the app kept its files under its former name.</summary>
    public static AppPaths Former { get; } = For(AppIdentity.FormerId);

    static AppPaths For(string id) => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), id),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "." + id.ToLowerInvariant()));

    public string Root { get; } = root;
    public string RelayRoot { get; } = relayRoot ?? Path.Combine(root, "relay");
    /// <summary>The limit windows the relay saves for the widget.</summary>
    public string ClaudeStatusLineHandoff => Path.Combine(RelayRoot, "claude-statusline.json");
    /// <summary>The user's status line from before Connect (its JSON), which the relay chains and Disconnect restores.</summary>
    public string ClaudeStatusLinePrevious => Path.Combine(RelayRoot, "statusline-previous.json");
    /// <summary>The one empty folder the Claude usage check runs in: Claude Code remembers every folder it has run in.</summary>
    public string ClaudeCheckFolder => Path.Combine(RelayRoot, "claude-check");
    public string Settings => Path.Combine(Root, "settings.json");
    public string Cache => Path.Combine(Root, "cache.json");
    public string Alerts => Path.Combine(Root, "alerts.json");
}

static class AtomicFile
{
    public static void WriteAllText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, overwrite: true);
    }
}
