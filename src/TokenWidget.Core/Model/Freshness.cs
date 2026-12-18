namespace TokenWidget.Core.Model;

/// <summary>Numbers the tools handed over count as current for this long; after that they show as stale.</summary>
public static class Freshness
{
    public static readonly TimeSpan OkWindow = TimeSpan.FromMinutes(15);
}
