using System.Text.Json;
using TokenWidget.Core.Json;
using TokenWidget.Core.Model;

namespace TokenWidget.Core.Storage;

/// <summary>The background usage check. Stopped: it once reported spending tokens, so it stays off until the user turns it on.</summary>
public enum ClaudeCheck { On, Off, Stopped }

public sealed record Settings(
    Dictionary<string, bool> ToolEnabled,
    Dictionary<string, bool> ToolMuted,
    double WarnPercent = 80,
    double CritPercent = 95,
    int RefreshMinutes = 5,
    bool StartWithWindows = false,
    bool ShowTabOnlyOnHover = true,
    bool AntigravityOtherModels = false,
    ClaudeCheck ClaudeCheck = ClaudeCheck.On)
{
    /// <summary>A fresh default instance each call (the dictionaries are mutable).</summary>
    public static Settings Default => new(
        ToolIds.All.ToDictionary(id => id, _ => true),
        ToolIds.All.ToDictionary(id => id, _ => false));

    public Thresholds Thresholds => new(WarnPercent, CritPercent);
    public bool IsEnabled(string toolId) => !ToolEnabled.TryGetValue(toolId, out var on) || on;
    public bool IsMuted(string toolId) => ToolMuted.TryGetValue(toolId, out var m) && m;
}

public sealed class SettingsStore(AppPaths paths)
{
    public Settings Load()
    {
        if (!File.Exists(paths.Settings)) return Settings.Default;
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(paths.Settings), CoreJsonContext.Default.Settings)
                   ?? Settings.Default;
        }
        catch (JsonException)
        {
            File.Copy(paths.Settings, paths.Settings + ".bad", overwrite: true);
            return Settings.Default;
        }
    }

    public void Save(Settings s) =>
        AtomicFile.WriteAllText(paths.Settings, JsonSerializer.Serialize(s, CoreJsonContext.Default.Settings));
}
