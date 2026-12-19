using System.Text;
using System.Text.Json;

namespace TokenWidget.Core.Sources.Claude;

/// <summary>
/// <c>HaoLogProbTokenWidget.exe --claude-statusline</c>: what Claude Code runs as its status line once the user clicks Connect.
/// It saves the limit windows for the widget, then runs the user's previous status line with the same input and passes
/// its output and exit code back, so the status line the user sees doesn't change.
/// </summary>
public static class StatusLineRelay
{
    public const string Flag = "--claude-statusline";
    public static readonly TimeSpan ChainTimeout = TimeSpan.FromSeconds(10);

    public static int Run(Stream stdin, Stream stdout, string handoffPath, string? previousStatusLineJson,
        IShellRunner shell, Func<DateTimeOffset> now)
    {
        byte[] input;
        try
        {
            using var buffer = new MemoryStream();
            stdin.CopyTo(buffer);
            input = buffer.ToArray();
        }
        catch (IOException) { input = []; }

        // Saving the numbers must never cost the user their status line: every failure here is swallowed.
        try
        {
            var at = now();
            if (StatusLine.Parse(Encoding.UTF8.GetString(input), at) is { } incoming)
                StatusLine.Write(handoffPath, StatusLine.Merge(StatusLine.Read(handoffPath), incoming, at));
        }
        catch (Exception) { }

        if (PreviousCommand(previousStatusLineJson) is not { } command) return 0;
        ShellResult result;
        try { result = shell.Run(command, input, ChainTimeout); }
        catch (Exception) { return 1; }
        try
        {
            stdout.Write(result.StdOut);
            stdout.Flush();
        }
        catch (IOException) { } // Claude Code cancelled this run and closed the pipe; nobody is reading
        return result.ExitCode;
    }

    /// <summary>True for any of this app's relay commands, wherever its exe lives and under its former name too.</summary>
    public static bool IsRelayCommand(string? command) =>
        command is not null
        && (command.Contains(AppIdentity.Id + ".exe", StringComparison.OrdinalIgnoreCase)
            || command.Contains(AppIdentity.FormerId + ".exe", StringComparison.OrdinalIgnoreCase))
        && command.TrimEnd().EndsWith(Flag, StringComparison.Ordinal);

    /// <summary>The saved status line's command, when it is a command status line and not the relay itself.</summary>
    static string? PreviousCommand(string? previousStatusLineJson)
    {
        if (string.IsNullOrWhiteSpace(previousStatusLineJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(previousStatusLineJson);
            var o = doc.RootElement;
            if (o.ValueKind != JsonValueKind.Object
                || !o.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() != "command"
                || !o.TryGetProperty("command", out var cmd) || cmd.ValueKind != JsonValueKind.String)
                return null;
            var command = cmd.GetString();
            return string.IsNullOrWhiteSpace(command) || IsRelayCommand(command) ? null : command;
        }
        catch (JsonException) { return null; }
    }
}
