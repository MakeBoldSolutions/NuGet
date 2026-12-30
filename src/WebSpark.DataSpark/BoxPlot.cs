namespace WebSpark.DataSpark;

/// <summary>
/// The numbers needed to draw a box plot. Outliers are more than 1.5 times the middle range (upper minus lower quartile) outside the box.
/// The whiskers reach the lowest and highest numbers that are not outliers.
/// </summary>
/// <param name="LowerWhisker">The lowest number that is not an outlier.</param>
/// <param name="LowerQuartile">A quarter of the numbers are at or below this one.</param>
/// <param name="Median">The middle number.</param>
/// <param name="UpperQuartile">Three quarters of the numbers are at or below this one.</param>
/// <param name="UpperWhisker">The highest number that is not an outlier.</param>
/// <param name="Outliers">Every outlier, from low to high, with repeated values kept.</param>
public sealed record BoxPlot(
    double LowerWhisker, double LowerQuartile, double Median, double UpperQuartile, double UpperWhisker, IReadOnlyList<double> Outliers)
{
    internal static BoxPlot FromSorted(double[] numbers)
    {
        var lower = Quantile(numbers, 0.25);
        var upper = Quantile(numbers, 0.75);
        var reach = 1.5 * (upper - lower);
        var inside = Array.FindAll(numbers, number => number >= lower - reach && number <= upper + reach);
        // With very few numbers, a quartile can fall between the last inside number and an outlier. The whisker then ends at the box.
        return new(Math.Min(inside[0], lower), lower, Quantile(numbers, 0.5), upper, Math.Max(inside[^1], upper),
            Array.AsReadOnly(Array.FindAll(numbers, number => number < lower - reach || number > upper + reach)));
    }

    // Interpolates between neighbors, like QUARTILE.INC in Excel and the default in NumPy.
    private static double Quantile(double[] sorted, double fraction)
    {
        var position = (sorted.Length - 1) * fraction;
        var index = (int)position;
        var rest = position - index;
        return rest == 0 ? sorted[index] : sorted[index] * (1 - rest) + sorted[index + 1] * rest;
    }
}
