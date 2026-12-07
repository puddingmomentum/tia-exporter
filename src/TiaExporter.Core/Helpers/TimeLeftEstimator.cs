namespace TiaExporter.Core.Helpers;

/// <summary>
/// Estimates the time left for a loop over items from the average time per finished item.
/// </summary>
public static class TimeLeftEstimator
{
    /// <summary>Estimated time left, or null before the first item has finished.</summary>
    public static TimeSpan? Estimate(TimeSpan elapsed, int done, int total)
    {
        if (done <= 0 || total <= done) return done >= total && total > 0 ? TimeSpan.Zero : null;
        return TimeSpan.FromTicks(elapsed.Ticks / done * (total - done));
    }

    /// <summary>"about 3 min 20 s left", "about 40 s left", or "" when unknown.</summary>
    public static string Format(TimeSpan? left)
    {
        if (left == null) return "";
        var seconds = (int)Math.Round(left.Value.TotalSeconds);
        if (seconds < 60) return $"about {seconds} s left";
        var minutes = seconds / 60;
        if (minutes < 10) return $"about {minutes} min {seconds % 60} s left";
        return $"about {minutes} min left";
    }
}
