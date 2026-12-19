namespace TokenWidget.Core.Tests;

/// <summary>HaoLogProb Token Widget reads only what the tools hand it. No network client and no credential code may come back.</summary>
public class NoNetworkTests
{
    /// <summary>Code that reaches the network or a credential. The plain word "cookie" may appear: the UI promises never
    /// to read one.</summary>
    static readonly string[] Forbidden =
    [
        "HttpClient", "HttpRequestMessage", "HttpMessageHandler", "WebRequest", "Socket", "WebView",
        ".credentials.json", "auth.json", "sessionKey", "CookieContainer", "CookieProvider", "\"Cookie\"", "ProtectedData",
    ];

    [Fact]
    public void SrcHasNoHttpOrCredentialCode()
    {
        var hits = new List<string>();
        foreach (var file in IdentityTests.SourceFiles())
            foreach (var (line, n) in File.ReadLines(file).Select((l, i) => (l, i + 1)))
                foreach (var word in Forbidden)
                    if (line.Contains(word, StringComparison.OrdinalIgnoreCase))
                        hits.Add($"{Path.GetFileName(file)}:{n}: {word}");
        Assert.Empty(hits);
    }

    [Fact]
    public void NoSignInHelperProject()
    {
        var root = IdentityTests.RepoRoot();
        Assert.False(Directory.Exists(Path.Combine(root, "tools", "TokenWidget.SignIn")));
        Assert.DoesNotContain("SignIn", File.ReadAllText(Path.Combine(root, "TokenWidget.slnx")));
        Assert.DoesNotContain("SignIn", File.ReadAllText(Path.Combine(root, "tools", "publish.ps1")));
    }
}
