namespace StudyForge.Domain.Statistics;

/// <summary>The one rounding rule for percentages in statistics (the same as quiz results).</summary>
public static class Percentage
{
    /// <summary>Whole-number percentage with halves rounded up; <c>null</c> when there is nothing to measure.</summary>
    /// <param name="part">Counted items, between 0 and <paramref name="whole"/>.</param>
    /// <param name="whole">All items.</param>
    public static int? Of(int part, int whole)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(part);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(part, whole);
        return whole == 0 ? null : (int)Math.Round(100m * part / whole, MidpointRounding.AwayFromZero);
    }
}
