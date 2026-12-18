using System.Runtime.InteropServices;
using TokenWidget.App.Platform;

namespace TokenWidget.Core.Tests;

/// <summary>Builds real Windows notifications without showing them.</summary>
public class WindowsToastTests
{
    [Fact]
    public void Windows_accepts_the_text_including_special_characters() =>
        WindowsToast.Check(WindowsToast.Xml("Claude Code", "95 % used <\"&'> – 5-hour limit ✓"));

    [Fact]
    public void Broken_xml_is_reported_not_ignored() =>
        Assert.ThrowsAny<Exception>(() => WindowsToast.Check("<toast><visual>"));

    [Fact]
    public void Text_is_escaped() =>
        Assert.Contains("<text>a &lt;b&gt; &amp; c</text>", WindowsToast.Xml("t", "a <b> & c"));

    [Fact]
    public void Works_again_and_on_a_window_thread()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { for (var i = 0; i < 200; i++) WindowsToast.Check(WindowsToast.Xml("t", "b")); }
            catch (Exception ex) { error = ex; }
        });
#pragma warning disable CA1416 // this is a Windows-only app
        thread.SetApartmentState(ApartmentState.STA); // the app calls this from its UI thread
#pragma warning restore CA1416
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }
}
