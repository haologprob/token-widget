using System.Globalization;

namespace TokenWidget.Core.Format;

public static class ResetText
{
    /// <summary>"resets in 1h 48m" under 24 h, "resets Fri 9:00 AM" beyond (in resetsAt's own offset).</summary>
    public static string Reset(DateTimeOffset? resetsAt, DateTimeOffset now)
    {
        if (resetsAt is not { } at) return "";
        var left = at - now;
        if (left <= TimeSpan.Zero) return "resetting…";
        if (left < TimeSpan.FromHours(24))
        {
            int h = (int)left.TotalHours, m = left.Minutes;
            return h > 0 ? $"resets in {h}h {m}m" : $"resets in {m}m";
        }
        return "resets " + at.ToString("ddd h:mm tt", CultureInfo.InvariantCulture);
    }

    public static string Updated(DateTimeOffset capturedAt, DateTimeOffset now) => "Updated " + Ago(now - capturedAt, seconds: true);

    public static string AsOf(DateTimeOffset capturedAt, DateTimeOffset now) => "as of " + Ago(now - capturedAt, seconds: false);

    static string Ago(TimeSpan age, bool seconds)
    {
        if (age < TimeSpan.Zero) age = TimeSpan.Zero;
        if (seconds && age.TotalSeconds < 60) return $"{(int)age.TotalSeconds}s ago";
        if (age.TotalMinutes < 60) return $"{(int)age.TotalMinutes}m ago";
        if (age.TotalHours < 48) return $"{(int)age.TotalHours}h ago";
        return $"{(int)age.TotalDays}d ago";
    }
}
