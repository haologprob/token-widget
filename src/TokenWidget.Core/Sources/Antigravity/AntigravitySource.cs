using System.Text.Json;
using System.Text.RegularExpressions;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Antigravity;

/// <summary>
/// Antigravity quota through Google's documented `agy usage --json` only (Google's terms forbid
/// third-party use of Antigravity credentials). It reports zero tokens and zero turns.
/// </summary>
public sealed partial class AntigravitySource(IProcessRunner runner, string? agyPath, Func<DateTimeOffset> now, Func<bool>? includeOtherModels = null) : IUsageSource, IRawSource, ISourceTimeout
{
    static readonly Version Minimum = new(1, 5, 22);
    static readonly Dictionary<string, string> Env = new() { ["AGY_CLI_DISABLE_AUTO_UPDATE"] = "true" };
    Version? version;
    bool stopped;

    public string ToolId => ToolIds.Antigravity;

    /// <summary>agy can take a while on a cold start; give it 90 s instead of the scheduler's 15 s.</summary>
    public TimeSpan? Timeout => TimeSpan.FromSeconds(95);

    public static string? FindAgy()
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var exe = Path.Combine(dir.Trim(), "agy.exe");
            if (File.Exists(exe)) return exe;
        }
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "agy", "bin", "agy.exe");
        return File.Exists(local) ? local : null;
    }

    public async Task<ToolReading> ReadAsync(CancellationToken ct)
    {
        var at = now();
        if (agyPath is null) return ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "agy not found", at);
        if (stopped) return Stopped(at);
        try
        {
            version ??= await ReadVersion(ct);
            if (version is null || version < Minimum)
                return ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "Update agy to v1.5.22 or later", at);

            var res = await runner.RunAsync(agyPath, ["usage", "--json"], Env, TimeSpan.FromSeconds(90), ct);
            if (res.TimedOut) return ToolReading.Fail(ToolId, ReadingStatus.Error, "agy timed out", at);
            if (res.ExitCode != 0) return SignedOut(at);
            // Safety latch for the widget's first rule: a usage read must never spend tokens.
            if (AgyUsageParser.ReportsModelActivity(res.StdOut)) { stopped = true; return Stopped(at); }
            var windows = AgyUsageParser.Parse(res.StdOut, includeOtherModels?.Invoke() == true);
            return windows.Count == 0 ? SignedOut(at) : new ToolReading(ToolId, null, windows, ReadingStatus.Ok, null, at);
        }
        catch (Exception ex) when (ex is JsonException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return ToolReading.Fail(ToolId, ReadingStatus.Error, "Couldn't run agy", at);
        }
    }

    public async Task<string> FetchRawAsync(CancellationToken ct) =>
        (await runner.RunAsync(agyPath ?? throw new InvalidOperationException("agy not found"), ["usage", "--json"], Env, TimeSpan.FromSeconds(90), ct)).StdOut;

    ToolReading Stopped(DateTimeOffset at) =>
        ToolReading.Fail(ToolId, ReadingStatus.Unavailable, "agy usage reported model activity — stopped", at);

    ToolReading SignedOut(DateTimeOffset at) =>
        ToolReading.Fail(ToolId, ReadingStatus.SignedOut, "Run agy and sign in, then click Refresh", at);

    async Task<Version?> ReadVersion(CancellationToken ct)
    {
        var res = await runner.RunAsync(agyPath!, ["--version"], Env, TimeSpan.FromSeconds(30), ct);
        return VersionText().Match(res.StdOut) is { Success: true } m && Version.TryParse(m.Value, out var v) ? v : null;
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionText();
}
