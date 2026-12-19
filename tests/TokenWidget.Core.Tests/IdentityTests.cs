using System.Text.RegularExpressions;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests;

/// <summary>This app must never build a folder, lock, registry value or AUMID that belongs to the original Token Widget.</summary>
public partial class IdentityTests
{
    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TokenWidget.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    internal static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

    [GeneratedRegex(@"@?""(?:[^""\\]|\\.)*""")]
    private static partial Regex StringLiteral();

    [GeneratedRegex("(?<!HaoLogProb|MeowKO)TokenWidget")]
    private static partial Regex OldId();

    [GeneratedRegex("(?<!HaoLogProb )Token Widget")]
    private static partial Regex OldName();

    [Fact]
    public void NoOldIdentityLiterals()
    {
        var hits = new List<string>();
        foreach (var file in SourceFiles())
            foreach (var (line, n) in File.ReadLines(file).Select((l, i) => (l, i + 1)))
                foreach (Match m in StringLiteral().Matches(line))
                    if (OldId().IsMatch(m.Value) || OldName().IsMatch(m.Value))
                        hits.Add($"{Path.GetFileName(file)}:{n}: {m.Value}");
        Assert.Empty(hits);
    }

    [Fact]
    public void FormerName_OnlyInAppIdentity()
    {
        // 0.1.x was published as MeowKO Token Widget. Only the one constant that finds its data may still say so.
        var hits = SourceFiles()
            .Where(f => Path.GetFileName(f) != "AppIdentity.cs")
            .SelectMany(f => File.ReadLines(f).Where(l => l.Contains("MeowKO", StringComparison.OrdinalIgnoreCase)).Select(l => Path.GetFileName(f) + ": " + l.Trim()));
        Assert.Empty(hits);
    }

    [Fact]
    public void AppPaths_Former_AreThe01xFolders()
    {
        Assert.EndsWith(@"\MeowKOTokenWidget", AppPaths.Former.Root);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".meowkotokenwidget"), AppPaths.Former.RelayRoot);
    }

    [Fact]
    public void AppPaths_Default_UsesItsOwnFolders()
    {
        Assert.EndsWith(@"\HaoLogProbTokenWidget", AppPaths.Default.Root);
        // The relay runs inside Claude Code, which a packaged host (the Claude desktop app) may give a private copy of
        // AppData. Both files the relay shares with the widget therefore live under the user profile, like ~/.claude.
        var relay = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".haologprobtokenwidget");
        Assert.Equal(relay, AppPaths.Default.RelayRoot);
        Assert.Equal(Path.Combine(relay, "claude-statusline.json"), AppPaths.Default.ClaudeStatusLineHandoff);
        Assert.Equal(Path.Combine(relay, "statusline-previous.json"), AppPaths.Default.ClaudeStatusLinePrevious);
        Assert.DoesNotContain("AppData", AppPaths.Default.RelayRoot, StringComparison.OrdinalIgnoreCase);
    }
}
