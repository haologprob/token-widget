namespace TokenWidget.Core.Format;

/// <summary>Shows paths in the user's home folder as <c>~</c>, so a screenshot of the app doesn't carry their Windows user
/// name. Display only: settings files always get the full path.</summary>
public static class HomePath
{
    public static string Tilde(string text) =>
        Tilde(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static string Tilde(string text, string home)
    {
        home = home.TrimEnd('\\', '/');
        if (home.Length == 0) return text;
        foreach (var (form, sep) in new[] { (home.Replace('/', '\\'), '\\'), (home.Replace('\\', '/'), '/') })
        {
            var start = 0;
            while ((start = text.IndexOf(form + sep, start, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                text = string.Concat(text.AsSpan(0, start), "~", text.AsSpan(start + form.Length));
                start++;
            }
        }
        return text;
    }
}
