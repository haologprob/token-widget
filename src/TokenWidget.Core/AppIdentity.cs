namespace TokenWidget.Core;

/// <summary>
/// Who this build is. Every folder, lock, registry value and notification ID derives from <see cref="Id"/>, so the app can run
/// beside the original Token Widget without touching anything of its.
/// </summary>
public static class AppIdentity
{
    public const string Id = "MeowKOTokenWidget";
    public const string DisplayName = "MeowKO Token Widget";
}
