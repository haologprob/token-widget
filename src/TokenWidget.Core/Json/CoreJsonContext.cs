using System.Text.Json.Serialization;
using TokenWidget.Core.Model;
using TokenWidget.Core.Sources.Claude;
using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Json;

/// <summary>Source-generated JSON for everything the widget persists (Native AOT: no reflection).</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(List<ToolReading>))]
[JsonSerializable(typeof(ToolReading))]
[JsonSerializable(typeof(Dictionary<string, DateTimeOffset>))]
[JsonSerializable(typeof(StatusLineHandoff))]
public sealed partial class CoreJsonContext : JsonSerializerContext;
