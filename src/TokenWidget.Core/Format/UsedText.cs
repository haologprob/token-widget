using System.Globalization;

namespace TokenWidget.Core.Format;

/// <summary>Every percentage the widget shows is how much of the limit is used (not what's left).</summary>
public static class UsedText
{
    public static string Value(double usedPercent) => Number(usedPercent) + "% used";

    public static string Tip(string tool, double? usedPercent) =>
        usedPercent is { } p ? $"{tool}: {Value(p)}" : $"{tool}: no numbers yet";

    static string Number(double p) => Math.Round(p).ToString("0", CultureInfo.InvariantCulture);
}
