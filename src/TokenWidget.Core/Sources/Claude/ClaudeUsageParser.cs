using System.Text.Json;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>
/// Reads Claude Code's answer to its own <c>/usage</c> command: one JSON object per line, one of which carries a
/// <c>usage_report</c> (code.claude.com/docs/en/agent-sdk/typescript, SDKUsageReport; marked experimental there).
/// Takes only the limits; the rest of the answer is ignored.
/// </summary>
public static class ClaudeUsageParser
{
    /// <summary>
    /// Null when there is no report (signed out, an API key, or an older version). Throws <see cref="JsonException"/> when
    /// there is one but Claude Code couldn't fill in the limits this time.
    /// </summary>
    public static IReadOnlyList<LimitWindow>? Parse(string output)
    {
        foreach (var line in Lines(output))
        {
            if (Object(line, "usage_report") is not { } report) continue;
            if (Object(report, "rate_limits") is not { } rates || !rates.TryGetProperty("limits", out var limits)
                || limits.ValueKind != JsonValueKind.Array)
                throw new JsonException("The report has no limits");

            var windows = new List<LimitWindow>();
            foreach (var row in limits.EnumerateArray())
                if (Text(row, "kind") is { } kind && JsonFields.Number(row, "percent") is { } percent)
                    windows.Add(Window(kind, ScopeName(row), percent, JsonFields.IsoTime(row, "resets_at")));
            if (Object(rates, "extra_usage") is { } extra && extra.TryGetProperty("is_enabled", out var on) && on.ValueKind == JsonValueKind.True
                && JsonFields.Number(extra, "used_credits") is { } used && JsonFields.Number(extra, "monthly_limit") is > 0 and { } limit)
                windows.Add(new LimitWindow("spend_limit", "Spend", used * 100 / limit, null));
            return windows;
        }
        return null;
    }

    /// <summary>True on any sign that a model answered or tokens were used. A usage report must show none.</summary>
    public static bool ReportsModelActivity(string output)
    {
        foreach (var line in Lines(output))
        {
            if (JsonFields.Number(line, "total_cost_usd") is > 0 || UsedTokens(line)) return true;
            if (Object(line, "modelUsage") is { } models && models.EnumerateObject().Any()) return true;
            if (Object(line, "message") is { } message
                && (Text(message, "model") is { } model && model != "<synthetic>" || UsedTokens(message))) return true;
        }
        return false;
    }

    static bool UsedTokens(JsonElement e) =>
        Object(e, "usage") is { } usage && usage.EnumerateObject().Any(p =>
            p.Name.EndsWith("_tokens", StringComparison.Ordinal) && p.Value.ValueKind == JsonValueKind.Number && p.Value.GetDouble() > 0);

    /// <summary>The same ids and labels as the status line feed, so alerts and history carry over between the two.</summary>
    static LimitWindow Window(string kind, string? scope, double percent, DateTimeOffset? resets)
    {
        var (id, label) = kind switch
        {
            "session" => ("five_hour", "5-hour"),
            "weekly_all" => ("seven_day", "Weekly"),
            "weekly_scoped" => (kind, "Weekly"),
            _ => (kind, kind.Length == 0 ? "Limit" : char.ToUpperInvariant(kind[0]) + kind[1..].Replace('_', ' ')),
        };
        return scope is null
            ? new LimitWindow(id, label, percent, resets)
            : new LimitWindow($"{id}_{scope.ToLowerInvariant().Replace(' ', '-')}", $"{label} · {scope}", percent, resets);
    }

    static string? ScopeName(JsonElement row) =>
        Object(row, "scope") is not { } scope ? null
        : (Object(scope, "model") ?? Object(scope, "surface")) is { } named ? Text(named, "display_name") : null;

    static IEnumerable<JsonElement> Lines(string output)
    {
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            JsonElement root;
            try
            {
                using var doc = JsonDocument.Parse(line);
                root = doc.RootElement.Clone();
            }
            catch (JsonException) { continue; }
            if (root.ValueKind == JsonValueKind.Object) yield return root;
        }
    }

    static JsonElement? Object(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
