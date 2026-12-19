using TokenWidget.Core.Storage;

namespace TokenWidget.Core.Tests.Storage;

public class SettingsStoreTests
{
    [Fact]
    public void Settings_MissingFile_ReturnsDefault()
    {
        using var d = new TempDir();
        var s = new SettingsStore(new AppPaths(d.Path)).Load();
        Assert.Equal(80, s.WarnPercent);
        Assert.Equal(95, s.CritPercent);
        Assert.Equal(5, s.RefreshMinutes);
        Assert.True(s.ShowTabOnlyOnHover);
        Assert.All(TokenWidget.Core.Model.ToolIds.All, id => Assert.True(s.ToolEnabled[id]));
    }

    [Fact]
    public void AntigravityOtherModels_OffByDefault_AndKept()
    {
        using var d = new TempDir();
        var store = new SettingsStore(new AppPaths(d.Path));
        Assert.False(Settings.Default.AntigravityOtherModels);
        store.Save(Settings.Default with { AntigravityOtherModels = true });
        Assert.True(store.Load().AntigravityOtherModels);
    }

    [Fact]
    public void ClaudeCheck_OnByDefault_AlsoForOlderSettings_AndKept()
    {
        using var d = new TempDir();
        var paths = new AppPaths(d.Path);
        var store = new SettingsStore(paths);
        Assert.Equal(ClaudeCheck.On, Settings.Default.ClaudeCheck);
        File.WriteAllText(paths.Settings, """{"toolEnabled":{},"toolMuted":{},"refreshMinutes":7}""");
        Assert.Equal(ClaudeCheck.On, store.Load().ClaudeCheck);
        store.Save(Settings.Default with { ClaudeCheck = ClaudeCheck.Stopped });
        Assert.Equal(ClaudeCheck.Stopped, store.Load().ClaudeCheck);
    }

    [Fact]
    public void Settings_RoundTrip()
    {
        using var d = new TempDir();
        var store = new SettingsStore(new AppPaths(d.Path));
        var s = Settings.Default with { WarnPercent = 70, StartWithWindows = true };
        s.ToolEnabled["codex"] = false;
        store.Save(s);
        var back = store.Load();
        Assert.Equal(70, back.WarnPercent);
        Assert.True(back.StartWithWindows);
        Assert.False(back.ToolEnabled["codex"]);
    }

    [Fact]
    public void Settings_CorruptFile_ReturnsDefault_AndKeepsBadCopy()
    {
        using var d = new TempDir();
        var paths = new AppPaths(d.Path);
        File.WriteAllText(paths.Settings, "{not json");
        var s = new SettingsStore(paths).Load();
        Assert.Equal(80, s.WarnPercent);
        Assert.True(File.Exists(paths.Settings + ".bad"));
    }
}
