using TokenWidget.Core;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace TokenWidget.App.Platform;

/// <summary>Windows notifications for an unpackaged app: register an AppUserModelID under HKCU, then use it.</summary>
static partial class Toasts
{
    const string Aumid = AppIdentity.Id;

    public static void EnsureRegistered()
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid))
            {
                key.SetValue("DisplayName", AppIdentity.DisplayName);
                var icon = Path.Combine(AppContext.BaseDirectory, "icon.png");
                if (File.Exists(icon)) key.SetValue("IconUri", icon);
            }
            SetCurrentProcessExplicitAppUserModelID(Aumid);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException)
        {
            Trace.WriteLine("Toast registration failed: " + ex.Message);
        }
    }

    public static void Show(string title, string body)
    {
        try
        {
            WindowsToast.Show(Aumid, WindowsToast.Xml(title, body));
        }
        catch (Exception ex)
        {
            // A notification is a nice-to-have; the tab colour already carries the alert.
            Trace.WriteLine("Toast failed: " + ex.Message);
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SetCurrentProcessExplicitAppUserModelID(string appId);
}
