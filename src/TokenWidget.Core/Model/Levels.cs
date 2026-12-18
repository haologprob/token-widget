namespace TokenWidget.Core.Model;

public enum UsageLevel { Ok, Warn, Crit }

public sealed record Thresholds(double Warn = 80, double Crit = 95);

public static class Levels
{
    public static UsageLevel Of(double pct, Thresholds t) =>
        pct >= t.Crit ? UsageLevel.Crit : pct >= t.Warn ? UsageLevel.Warn : UsageLevel.Ok;
}
