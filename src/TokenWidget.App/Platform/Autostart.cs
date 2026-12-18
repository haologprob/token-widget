using TokenWidget.Core;
using System.Security;
using Microsoft.Win32;

namespace TokenWidget.App.Platform;

/// <summary>Start with Windows via the per-user Run key (no admin rights, no scheduled task).</summary>
static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = AppIdentity.Id;

    static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Name) is string;
    }

    public static void Set(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) key.SetValue(Name, Command);
            else if (key.GetValue(Name) is not null) key.DeleteValue(Name);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException) { }
    }
}
