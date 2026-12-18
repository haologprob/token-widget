using System.Diagnostics;

namespace TokenWidget.Core.Sources.Claude;

public sealed record ShellResult(int ExitCode, byte[] StdOut);

public interface IShellRunner
{
    /// <summary>Runs <paramref name="command"/> through a shell, feeding it <paramref name="stdin"/>; stderr is
    /// inherited, stdout is captured.</summary>
    ShellResult Run(string command, byte[] stdin, TimeSpan timeout);
}

/// <summary>
/// Runs a status line command the way Claude Code does on Windows: through Git Bash when it's installed, otherwise
/// PowerShell. The child inherits this process's environment (so <c>COLUMNS</c>, <c>LINES</c> and other tools' variables
/// reach it).
/// </summary>
public sealed class ShellRunner : IShellRunner
{
    public const int TimedOutExitCode = 124;

    public static bool GitBashAvailable() => FindGitBash() is not null;

    /// <summary><c>CLAUDE_CODE_GIT_BASH_PATH</c>, else the bash.exe beside the git.exe on PATH, else the default install.</summary>
    public static string? FindGitBash()
    {
        var configured = Environment.GetEnvironmentVariable("CLAUDE_CODE_GIT_BASH_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;

        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string git;
            try { git = Path.Combine(dir.Trim('"'), "git.exe"); } catch (ArgumentException) { continue; }
            if (!File.Exists(git)) continue;
            foreach (var up in new[] { "..", Path.Combine("..", "..") })
            {
                var bash = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(git)!, up, "bin", "bash.exe"));
                if (File.Exists(bash)) return bash;
            }
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var fallback = Path.Combine(programFiles, "Git", "bin", "bash.exe");
        return File.Exists(fallback) ? fallback : null;
    }

    public ShellResult Run(string command, byte[] stdin, TimeSpan timeout)
    {
        var bash = FindGitBash();
        var psi = new ProcessStartInfo(bash ?? "powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        if (bash is not null) { psi.ArgumentList.Add("-c"); psi.ArgumentList.Add(command); }
        else { psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-Command"); psi.ArgumentList.Add(command); }

        using var p = Process.Start(psi) ?? throw new InvalidOperationException("shell did not start");
        var output = new MemoryStream();
        var copy = p.StandardOutput.BaseStream.CopyToAsync(output);
        try
        {
            p.StandardInput.BaseStream.Write(stdin);
            p.StandardInput.Close();
        }
        catch (IOException) { } // the command exited without reading its input

        if (!p.WaitForExit(timeout))
        {
            try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            p.WaitForExit(2000);
            return new ShellResult(TimedOutExitCode, []);
        }
        copy.Wait(TimeSpan.FromSeconds(2));
        return new ShellResult(p.ExitCode, output.ToArray());
    }
}
