using TokenWidget.Core.Model;

namespace TokenWidget.Core.Sources;

/// <summary>Reads one tool's plan limits. Must never send a prompt to any model.</summary>
public interface IUsageSource
{
    string ToolId { get; }
    Task<ToolReading> ReadAsync(CancellationToken ct);
}

/// <summary>Sources that can return their raw response, for the Probe tool and fixture capture.</summary>
public interface IRawSource
{
    Task<string> FetchRawAsync(CancellationToken ct);
}

/// <summary>A source that needs longer than the scheduler's default per-source timeout (agy cold start).</summary>
public interface ISourceTimeout
{
    TimeSpan? Timeout { get; }
}
