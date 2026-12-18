using System.Diagnostics;
using System.Text;

namespace TokenWidget.Core.Sources.Antigravity;

public sealed record ProcessResult(int ExitCode, string StdOut, bool TimedOut);

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string exe, string[] args, IDictionary<string, string> env, TimeSpan timeout, CancellationToken ct);
}

/// <summary>Runs a CLI with stdin closed, in a throwaway folder, with a timeout and an output cap.</summary>
public sealed class ProcessRunner : IProcessRunner
{
    const int MaxOutput = 1 << 20;

    public async Task<ProcessResult> RunAsync(string exe, string[] args, IDictionary<string, string> env, TimeSpan timeout, CancellationToken ct)
    {
        var dir = Directory.CreateTempSubdirectory("tw-agy-").FullName;
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                WorkingDirectory = dir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            foreach (var (k, v) in env) psi.Environment[k] = v;

            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start " + exe);
            p.StandardInput.Close();
            _ = p.StandardError.ReadToEndAsync(ct);
            var output = ReadCapped(p.StandardOutput, ct);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                if (ct.IsCancellationRequested) throw;
                return new ProcessResult(-1, "", TimedOut: true);
            }
            return new ProcessResult(p.ExitCode, await output, false);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    static async Task<string> ReadCapped(StreamReader reader, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var buf = new char[8192];
        int n;
        while ((n = await reader.ReadAsync(buf, ct)) > 0)
            if (sb.Length < MaxOutput) sb.Append(buf, 0, Math.Min(n, MaxOutput - sb.Length));
        return sb.ToString();
    }
}
