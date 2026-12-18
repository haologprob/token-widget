using System.Globalization;
using System.Text.Json;

namespace TokenWidget.Core.Sources;

/// <summary>Small helpers for reading values out of the JSON the tools hand over.</summary>
public static class JsonFields
{
    internal static double? Number(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;

    internal static DateTimeOffset? IsoTime(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t.ToLocalTime() : null;

    /// <summary>First string value of any of the given property names, searched depth-first.</summary>
    internal static string? FindString(JsonElement e, params string[] names)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject())
                    if (names.Contains(p.Name) && p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString();
                foreach (var p in e.EnumerateObject())
                    if (FindString(p.Value, names) is { } s) return s;
                break;
            case JsonValueKind.Array:
                foreach (var x in e.EnumerateArray())
                    if (FindString(x, names) is { } s) return s;
                break;
        }
        return null;
    }
}
