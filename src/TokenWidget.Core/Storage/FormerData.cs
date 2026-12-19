namespace TokenWidget.Core.Storage;

/// <summary>Carries settings over from the app's former name. Each folder is copied once, only while the new one doesn't
/// exist yet, and the old files stay where they are, so going back to the old version still works.</summary>
public static class FormerData
{
    public static void CopyOnce(AppPaths former, AppPaths now)
    {
        CopyFolder(now.RelayRoot, (former.ClaudeStatusLinePrevious, now.ClaudeStatusLinePrevious), (former.ClaudeStatusLineHandoff, now.ClaudeStatusLineHandoff));
        CopyFolder(now.Root, (former.Settings, now.Settings), (former.Alerts, now.Alerts), (former.Cache, now.Cache));
    }

    static void CopyFolder(string target, params (string From, string To)[] files)
    {
        if (Directory.Exists(target)) return;
        foreach (var (from, to) in files)
            try
            {
                if (!File.Exists(from)) continue;
                Directory.CreateDirectory(target);
                File.Copy(from, to);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // start with defaults instead
    }
}
