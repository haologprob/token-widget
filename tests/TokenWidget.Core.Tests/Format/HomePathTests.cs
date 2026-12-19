using TokenWidget.Core.Format;

namespace TokenWidget.Core.Tests.Format;

public class HomePathTests
{
    const string Home = @"C:\Users\alex";

    [Theory]
    [InlineData(@"C:\Users\alex\.claude\settings.json", @"~\.claude\settings.json")]
    [InlineData("C:/Users/alex/apps/widget/HaoLogProbTokenWidget.exe --claude-statusline", "~/apps/widget/HaoLogProbTokenWidget.exe --claude-statusline")]
    [InlineData("\"C:/Users/alex/My Apps/HaoLogProbTokenWidget.exe\" --claude-statusline", "\"~/My Apps/HaoLogProbTokenWidget.exe\" --claude-statusline")]
    [InlineData("& \"C:/Users/alex/My Apps/HaoLogProbTokenWidget.exe\" --claude-statusline", "& \"~/My Apps/HaoLogProbTokenWidget.exe\" --claude-statusline")]
    [InlineData(@"c:\users\ALEX\.claude\settings.json", @"~\.claude\settings.json")]
    public void Tilde_PathUnderHome_ShowsTilde(string text, string shown) => Assert.Equal(shown, HomePath.Tilde(text, Home));

    [Theory]
    [InlineData("D:/Tools/HaoLogProbTokenWidget.exe --claude-statusline")]
    [InlineData(@"C:\Users\alexandra\.claude\settings.json")]
    public void Tilde_PathOutsideHome_IsUnchanged(string text) => Assert.Equal(text, HomePath.Tilde(text, Home));

    [Fact]
    public void Tilde_HomeWithTrailingSeparator_StillMatches() =>
        Assert.Equal(@"~\.claude\settings.json", HomePath.Tilde(@"C:\Users\alex\.claude\settings.json", @"C:\Users\alex\"));

    [Fact]
    public void Tilde_NoHome_IsUnchanged() =>
        Assert.Equal(@"C:\Users\alex\x", HomePath.Tilde(@"C:\Users\alex\x", ""));
}
