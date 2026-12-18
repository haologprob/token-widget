namespace TokenWidget.Core.Sources.Codex;

public static class CodexUsageParser
{
    /// <summary>A readable name for a Codex limit window of this length.</summary>
    public static string Label(long windowSeconds) => windowSeconds switch
    {
        18000 => "5-hour",
        604800 => "Weekly",
        2592000 => "Monthly",
        _ => $"{windowSeconds / 3600}-hour",
    };
}
