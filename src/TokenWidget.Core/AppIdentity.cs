namespace TokenWidget.Core;

/// <summary>
/// Who this build is. Every folder, lock, registry value and notification ID derives from <see cref="Id"/>, so the app can run
/// beside the original Token Widget without touching anything of its.
/// </summary>
public static class AppIdentity
{
    public const string Id = "HaoLogProbTokenWidget";

    /// <summary>The ID of 0.1.0 to 0.1.3. Kept only to find the data, status line and Start with Windows entry they left.</summary>
    public const string FormerId = "MeowKOTokenWidget";

    public const string DisplayName = "HaoLogProb Token Widget";
}
