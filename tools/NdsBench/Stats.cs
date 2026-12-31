namespace Unsga3.Tools.NdsBench;

internal static class Stats
{
    public static double Median(IReadOnlyList<double> sorted)
    {
        int n = sorted.Count;
        if (n == 0) throw new ArgumentException("Need at least one sample.", nameof(sorted));
        if ((n & 1) == 1) return sorted[n / 2];
        return 0.5 * (sorted[n / 2 - 1] + sorted[n / 2]);
    }

    /// <summary>Linear percentile matching the Blood bench helper.</summary>
    public static double Percentile(IReadOnlyList<double> sorted, double p)
    {
        if (sorted.Count == 0) return double.NaN;
        if (sorted.Count == 1) return sorted[0];
        double k = (sorted.Count - 1) * p;
        int lo = (int)k;
        int hi = Math.Min(lo + 1, sorted.Count - 1);
        double frac = k - lo;
        return sorted[lo] * (1.0 - frac) + sorted[hi] * frac;
    }
}
