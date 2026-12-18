using System.Runtime.InteropServices;
using System.Security;

namespace TokenWidget.App.Platform;

/// <summary>
/// Shows a Windows notification by calling Windows directly, so the app needs no extra Windows library.
/// Each number below is a method's position in the Windows interface named beside it.
/// </summary>
static unsafe partial class WindowsToast
{
    static readonly Guid XmlDocumentIO = new("6cd0e74e-ee65-4489-9ebf-ca43e87ba637");
    static readonly Guid XmlDocument = new("f7f3a506-1e87-42d6-bcfb-b8c809fa5494");
    static readonly Guid NotificationFactory = new("04124b20-82c6-4229-b109-fd9ed4662b53");
    static readonly Guid ManagerStatics = new("50ac103f-d235-4598-bbef-98fe4d1a3ad4");

    public static string Xml(string title, string body) =>
        $"<toast><visual><binding template=\"ToastGeneric\"><text>{SecurityElement.Escape(title)}</text><text>{SecurityElement.Escape(body)}</text></binding></visual></toast>";

    /// <summary>Shows the notification as the registered app <paramref name="appId"/>; throws if Windows refuses.</summary>
    public static void Show(string appId, string xml) => Run(xml, appId);

    /// <summary>Builds the notification without showing it; throws if Windows refuses the text.</summary>
    internal static void Check(string xml) => Run(xml, null);

    static void Run(string xml, string? appId)
    {
        var joined = RoInitialize(1) >= 0; // fails harmlessly on the UI thread, which Avalonia has already set up
        nint document = 0, io = 0, content = 0, factory = 0, toast = 0, manager = 0, notifier = 0;
        try
        {
            using (var name = new HString("Windows.Data.Xml.Dom.XmlDocument")) Ok(RoActivateInstance(name.Handle, out document));
            Ok(Marshal.QueryInterface(document, in XmlDocumentIO, out io));
            using (var text = new HString(xml)) Ok(((delegate* unmanaged[Stdcall]<nint, nint, int>)Method(io, 6))(io, text.Handle)); // LoadXml
            Ok(Marshal.QueryInterface(document, in XmlDocument, out content));

            using (var name = new HString("Windows.UI.Notifications.ToastNotification")) Ok(RoGetActivationFactory(name.Handle, in NotificationFactory, out factory));
            Ok(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Method(factory, 6))(factory, content, &toast)); // CreateToastNotification
            if (appId is null) return;

            using (var name = new HString("Windows.UI.Notifications.ToastNotificationManager")) Ok(RoGetActivationFactory(name.Handle, in ManagerStatics, out manager));
            using (var id = new HString(appId)) Ok(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Method(manager, 7))(manager, id.Handle, &notifier)); // CreateToastNotifier(id)
            Ok(((delegate* unmanaged[Stdcall]<nint, nint, int>)Method(notifier, 6))(notifier, toast)); // Show
        }
        finally
        {
            foreach (var p in (ReadOnlySpan<nint>)[notifier, manager, toast, factory, content, io, document])
                if (p != 0) Marshal.Release(p);
            if (joined) RoUninitialize();
        }
    }

    static nint Method(nint obj, int position) => (*(nint**)obj)[position];

    static void Ok(int result) => Marshal.ThrowExceptionForHR(result);

    /// <summary>A Windows string, freed when disposed.</summary>
    readonly ref struct HString
    {
        public readonly nint Handle;
        public HString(string text) => Ok(WindowsCreateString(text, text.Length, out Handle));
        public void Dispose() => _ = WindowsDeleteString(Handle);
    }

    [LibraryImport("combase.dll")] private static partial int RoInitialize(int type);
    [LibraryImport("combase.dll")] private static partial void RoUninitialize();
    [LibraryImport("combase.dll")] private static partial int RoActivateInstance(nint className, out nint instance);
    [LibraryImport("combase.dll")] private static partial int RoGetActivationFactory(nint className, in Guid iid, out nint factory);
    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int WindowsCreateString(string text, int length, out nint handle);
    [LibraryImport("combase.dll")] private static partial int WindowsDeleteString(nint handle);
}
