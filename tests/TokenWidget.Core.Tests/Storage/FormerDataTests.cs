using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests.Storage;

/// <summary>The app was renamed after 0.1.3. An updated copy must start with the user's old settings, and never harm them.</summary>
public class FormerDataTests
{
    static (AppPaths Former, AppPaths Now) Make(TempDir d) =>
        (new AppPaths(d.File("old"), d.File(".old")), new AppPaths(d.File("new"), d.File(".new")));

    static void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public void CopiesBothFolders_AndLeavesTheOldOnes()
    {
        using var d = new TempDir();
        var (former, now) = Make(d);
        Put(former.Settings, "s"); Put(former.Cache, "c"); Put(former.Alerts, "a");
        Put(former.ClaudeStatusLineHandoff, "h"); Put(former.ClaudeStatusLinePrevious, "p");

        FormerData.CopyOnce(former, now);

        Assert.Equal("s", File.ReadAllText(now.Settings));
        Assert.Equal("c", File.ReadAllText(now.Cache));
        Assert.Equal("a", File.ReadAllText(now.Alerts));
        Assert.Equal("h", File.ReadAllText(now.ClaudeStatusLineHandoff));
        Assert.Equal("p", File.ReadAllText(now.ClaudeStatusLinePrevious));
        Assert.Equal("s", File.ReadAllText(former.Settings));
        Assert.Equal("p", File.ReadAllText(former.ClaudeStatusLinePrevious));
    }

    [Fact]
    public void NeverOverwrites_WhenTheNewFolderExists()
    {
        using var d = new TempDir();
        var (former, now) = Make(d);
        Put(former.Settings, "old"); Put(now.Settings, "new");
        Put(former.ClaudeStatusLinePrevious, "stale"); Directory.CreateDirectory(now.RelayRoot); // disconnected since
        FormerData.CopyOnce(former, now);
        Assert.Equal("new", File.ReadAllText(now.Settings));
        Assert.False(File.Exists(now.ClaudeStatusLinePrevious));
    }

    [Fact]
    public void NewUser_NothingHappens()
    {
        using var d = new TempDir();
        var (former, now) = Make(d);
        FormerData.CopyOnce(former, now);
        Assert.False(Directory.Exists(now.Root));
        Assert.False(Directory.Exists(now.RelayRoot));
    }

    [Fact]
    public void UnreadableFile_IsSkipped_OthersStillCopied()
    {
        using var d = new TempDir();
        var (former, now) = Make(d);
        Put(former.Settings, "s"); Put(former.Cache, "c");
        using (new FileStream(former.Cache, FileMode.Open, FileAccess.Read, FileShare.None))
            FormerData.CopyOnce(former, now);
        Assert.Equal("s", File.ReadAllText(now.Settings));
        Assert.False(File.Exists(now.Cache));
    }

    [Fact]
    public void OnlyKnownFiles_AreCopied()
    {
        using var d = new TempDir();
        var (former, now) = Make(d);
        Put(former.Settings, "s"); Put(Path.Combine(former.Root, "other.tmp"), "x");
        FormerData.CopyOnce(former, now);
        Assert.Equal([now.Settings], Directory.GetFiles(now.Root));
    }
}
