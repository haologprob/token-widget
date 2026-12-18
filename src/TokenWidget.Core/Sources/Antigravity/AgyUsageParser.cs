using System.Text;
using System.Text.Json;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources.Antigravity;

/// <summary>Parses `agy usage --json`: groups of models, each with a 5-hour and a weekly bucket.</summary>
public static class AgyUsageParser
{
    /// <summary>
    /// Antigravity's own models are its Gemini group; the "Claude and GPT models" group is optional. If no Gemini group is
    /// reported (agy renamed it), everything is kept rather than showing nothing.
    /// </summary>
    public static IReadOnlyList<LimitWindow> Parse(string json, bool includeOtherModels)
    {
        var all = Parse(json);
        if (includeOtherModels) return all;
        var own = all.Where(w => w.Id.StartsWith("gemini", StringComparison.Ordinal)).ToList();
        return own.Count > 0 ? own : all;
    }

    public static IReadOnlyList<LimitWindow> Parse(string json)
    {
        var list = new List<LimitWindow>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("command", out var cmd) && cmd.TryGetProperty("data", out var data)) root = data;
        if (!root.TryGetProperty("groups", out var groups) || groups.ValueKind != JsonValueKind.Array) return list;

        foreach (var g in groups.EnumerateArray())
        {
            var group = Str(g, "name") ?? "Models";
            if (!g.TryGetProperty("buckets", out var buckets) || buckets.ValueKind != JsonValueKind.Array) continue;
            foreach (var b in buckets.EnumerateArray())
            {
                double? used = Num(b, "used_fraction", "usedFraction") is { } u ? u * 100
                    : Num(b, "remaining_fraction", "remainingFraction") is { } r ? (1 - r) * 100
                    : Num(b, "used_percent", "usedPercent");
                if (used is not { } pct) continue;
                var window = Str(b, "window") ?? Str(b, "name") ?? "limit";
                DateTimeOffset? reset = (Str(b, "reset_time") ?? Str(b, "resetTime")) is { } s && DateTimeOffset.TryParse(s, out var t)
                    ? t.ToLocalTime() : null;
                list.Add(new LimitWindow($"{Slug(group)}_{window}", $"{group} · {WindowLabel(window)}", pct, reset));
            }
        }
        return list;
    }

    /// <summary>True if agy says this call used tokens or ran a model turn (it must report zero for a usage read).</summary>
    public static bool ReportsModelActivity(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return false;
        if (Num(root, "num_turns", "numTurns") is > 0) return true;
        if (!root.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in u.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Number && p.Value.GetDouble() > 0) return true;
        return false;
    }

    static string WindowLabel(string w) => w switch { "5h" => "5-hour", "weekly" => "Weekly", _ => w };

    static string Slug(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '-');
        return sb.ToString().Trim('-');
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static double? Num(JsonElement e, params string[] names)
    {
        foreach (var n in names)
            if (e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number) return v.GetDouble();
        return null;
    }
}
