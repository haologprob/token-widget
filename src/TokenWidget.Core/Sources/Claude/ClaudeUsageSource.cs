using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using TokenWidget.Core.Model;
using TokenWidget.Core.Sources.Antigravity;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>
/// Claude limits by asking the user's own Claude Code for its <c>/usage</c> report. Claude Code answers that command itself,
/// without a model: zero tokens, zero cost. Works while the user is in the Claude desktop app, which never runs a status line.
/// </summary>
/// <param name="find">Where Claude Code is now, or null. Asked every time, so installing it later needs no restart.</param>
/// <param name="onSpent">Called once if a check ever reports using tokens, so the stop can be saved.</param>
public sealed partial class ClaudeUsageSource(IProcessRunner runner, Func<string?> find, Func<DateTimeOffset> now, Action onSpent)
    : IUsageSource, ISourceTimeout
{
    public const string StoppedMessage = "Stopped: a check used tokens. See Settings";

    /// <summary>The report arrived with Agent SDK 0.3.273 and settled in 0.3.277; Claude Code's 2.1.x numbers run alongside.</summary>
    static readonly Version Minimum = new(2, 1, 277);

    static readonly Dictionary<string, string> Env = new() { ["DISABLE_AUTOUPDATER"] = "1" };

    /// <summary>No tools, hooks, plugins or servers, and nothing saved. The model and the cap matter only if a future version
    /// ever passed the command on to a model: then it would be the cheapest one, once, before the stop below.</summary>
    static readonly string[] Args =
    [
        "-p", "/usage", "--output-format", "stream-json", "--verbose", "--no-session-persistence",
        "--tools", "", "--strict-mcp-config", "--setting-sources", "", "--model", "haiku", "--max-budget-usd", "0.0001",
    ];

    Version? version;
    volatile bool stopped;

    public string ToolId => ToolIds.Claude;
    public TimeSpan? Timeout => TimeSpan.FromSeconds(50);

    /// <summary>The native installer's copy, else the first claude.exe on PATH.</summary>
    public static string? Find(string home, string path) =>
        path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Prepend(Path.Combine(home, ".local", "bin"))
            .Select(dir => Path.Combine(dir, "claude.exe"))
            .FirstOrDefault(File.Exists);

    /// <summary>The user turned the check back on after a stop.</summary>
    public void Resume() => stopped = false;

    public async Task<ToolReading> ReadAsync(CancellationToken ct)
    {
        var at = now();
        if (stopped) return Stopped(at);
        if (find() is not { } exe) return Fail(ReadingStatus.Unavailable, "Needs Claude Code for the terminal", at);
        try
        {
            if (version is null || version < Minimum) version = await ReadVersion(exe, ct);
            if (version is null || version < Minimum)
                return Fail(ReadingStatus.Unavailable, "Update Claude Code in a terminal: claude update", at);

            var res = await runner.RunAsync(exe, Args, Env, TimeSpan.FromSeconds(30), ct);
            // First, whatever else happened: a check must never spend tokens.
            if (ClaudeUsageParser.ReportsModelActivity(res.StdOut))
            {
                stopped = true;
                onSpent();
                return Stopped(at);
            }
            if (res.TimedOut) return Fail(ReadingStatus.Error, "Claude Code timed out", at);
            if (res.ExitCode != 0) return Fail(ReadingStatus.Error, "Claude Code couldn't get your limits", at);
            return ClaudeUsageParser.Parse(res.StdOut) switch
            {
                null => Fail(ReadingStatus.SignedOut, "Run claude in a terminal and sign in (Pro/Max)", at),
                { Count: 0 } => Fail(ReadingStatus.Unavailable, "Claude Code reports no limits for your plan", at),
                var windows => new ToolReading(ToolId, null, windows, ReadingStatus.Ok, null, at),
            };
        }
        catch (JsonException) { return Fail(ReadingStatus.Error, "Claude Code couldn't get your limits", at); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return Fail(ReadingStatus.Error, "Couldn't run Claude Code", at);
        }
    }

    ToolReading Stopped(DateTimeOffset at) => Fail(ReadingStatus.Unavailable, StoppedMessage, at);
    ToolReading Fail(ReadingStatus status, string message, DateTimeOffset at) => ToolReading.Fail(ToolId, status, message, at);

    async Task<Version?> ReadVersion(string exe, CancellationToken ct)
    {
        var res = await runner.RunAsync(exe, ["--version"], Env, TimeSpan.FromSeconds(15), ct);
        return VersionText().Match(res.StdOut) is { Success: true } m && Version.TryParse(m.Value, out var v) ? v : null;
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionText();
}
