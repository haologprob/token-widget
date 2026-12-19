// Probe: run one usage source live and print what it read.
//   probe <claude|codex|antigravity>   parsed reading as JSON (claude: the background check)
//   probe claude --status-line          the status line hand-off file
//   probe antigravity --raw            raw agy output, secrets redacted (for test fixtures)
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TokenWidget.Core.Json;
using TokenWidget.Core.Sources;
using TokenWidget.Core.Sources.Claude;
using TokenWidget.Core.Sources.Codex;
using TokenWidget.Core.Sources.Antigravity;
using TokenWidget.Core.Storage;

if (args.Length == 0) { Console.Error.WriteLine("usage: probe <claude|codex|antigravity> [--raw]"); return 2; }
Func<DateTimeOffset> now = () => DateTimeOffset.Now;
if (args[0] == "claude" && args.Contains("--status-line"))
{
    var handoff = StatusLine.Read(AppPaths.Default.ClaudeStatusLineHandoff);
    Console.WriteLine(handoff is null
        ? "no hand-off yet: connect Claude Code in Settings, then use it once (" + AppPaths.Default.ClaudeStatusLineHandoff + ")"
        : JsonSerializer.Serialize(handoff, CoreJsonContext.Default.StatusLineHandoff));
    return 0;
}
IUsageSource source = args[0] switch
{
    "claude" => new ClaudeUsageSource(new ProcessRunner(AppPaths.Default.ClaudeCheckFolder),
        () => ClaudeUsageSource.Find(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable("PATH") ?? ""),
        now, () => Console.Error.WriteLine("this check used tokens")),
    "codex" => new CodexSource(CodexSource.DefaultHome, now),
    "antigravity" => new AntigravitySource(new ProcessRunner(), AntigravitySource.FindAgy(), now),
    _ => throw new ArgumentException("unknown tool " + args[0]),
};

if (args.Contains("--raw"))
{
    if (source is not IRawSource rawSource) { Console.Error.WriteLine(args[0] + " has no raw mode"); return 2; }
    Console.WriteLine(Redact(await rawSource.FetchRawAsync(CancellationToken.None)));
}
else
{
    var reading = await source.ReadAsync(CancellationToken.None);
    Console.WriteLine(JsonSerializer.Serialize(reading, CoreJsonContext.Default.ToolReading));
}
return 0;

static string Redact(string raw)
{
    var secret = new Regex("token|email|account|id$|uuid", RegexOptions.IgnoreCase);
    // Some sources return several JSON chunks; redact each line that parses.
    return string.Join('\n', raw.Split('\n').Select(line =>
    {
        try { var n = JsonNode.Parse(line); Walk(n); return n?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? line; }
        catch (JsonException) { return line; }
    }));

    void Walk(JsonNode? n)
    {
        if (n is JsonObject o)
            foreach (var key in o.Select(p => p.Key).ToList())
                if (secret.IsMatch(key) && o[key] is JsonValue) o[key] = "<redacted>";
                else Walk(o[key]);
        else if (n is JsonArray a) foreach (var x in a) Walk(x);
    }
}
