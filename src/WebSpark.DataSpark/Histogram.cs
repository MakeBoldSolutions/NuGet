using System.Globalization;

namespace WebSpark.DataSpark;

/// <summary>One range of a <see cref="Histogram"/>.</summary>
/// <param name="From">The start of the range, which is part of it.</param>
/// <param name="To">The end of the range, which belongs to the next one.</param>
/// <param name="Count">The number of values in the range.</param>
/// <param name="Label">A label for the range, such as "0 to 9" for whole numbers or "0 to 0.5" for others.</param>
public sealed record HistogramRange(double From, double To, int Count, string Label);

/// <summary>How the numbers in a column are spread over equal ranges. The ranges start and end at round numbers and have no gaps.</summary>
/// <param name="Column">The column name.</param>
/// <param name="ValueCount">The number of values counted.</param>
/// <param name="BlankCount">The number of blank values, which are in no range.</param>
/// <param name="Ranges">The ranges, from low to high. A range with no values is included with a count of zero.</param>
public sealed record Histogram(string Column, int ValueCount, int BlankCount, IReadOnlyList<HistogramRange> Ranges)
{
    /// <summary>The most ranges a histogram can have.</summary>
    public const int MaximumRanges = 1000;

    /// <summary>Arranges the histogram for a bar chart. Each range is a label.</summary>
    /// <returns>The chart data.</returns>
    public ChartData ToChartData() =>
        new(Column, "Count", [.. Ranges.Select(range => range.Label)], [new("Count", [.. Ranges.Select(range => (double?)range.Count)])]);

    internal static Histogram Create(DatasetColumn column, int? maxRanges)
    {
        if (maxRanges is { } limit)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, 2, nameof(maxRanges));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumRanges, nameof(maxRanges));
        }
        var numbers = column.SortNumbers();
        var blank = column.Values.Count - numbers.Length;
        if (numbers.Length == 0) return new(column.Name, 0, blank, []);
        // Sturges' rule: one more range each time the number of values doubles.
        var most = maxRanges ?? Math.Max(5, (int)Math.Ceiling(Math.Log2(numbers.Length)) + 1);
        var whole = Array.TrueForAll(numbers, number => number == Math.Floor(number));
        var scale = Scale.Create(numbers[0], numbers[^1], most, whole);
        var counts = new int[scale.Count];
        foreach (var number in numbers) counts[scale.Find(number)]++;
        return new(column.Name, numbers.Length, blank, [.. counts.Select((count, index) =>
        {
            double from = scale.Edge(index), to = scale.Edge(index + 1);
            var label = !whole ? $"{Text(from)} to {Text(to)}" : to - from == 1 ? Text(from) : $"{Text(from)} to {Text(to - 1)}";
            return new HistogramRange(from, to, count, label);
        })]);
    }

    // Adding zero turns -0 into 0.
    private static string Text(double number) => (number + 0.0).ToString("G15", CultureInfo.InvariantCulture);

    /// <summary>Equal steps of 1, 2 or 5 times a power of ten.</summary>
    private readonly record struct Scale(int Digit, int Exponent, double First, int Count)
    {
        public static Scale Create(double minimum, double maximum, int most, bool whole)
        {
            var largest = Math.Max(Math.Abs(minimum), Math.Abs(maximum));
            var target = maximum > minimum ? maximum / most - minimum / most : largest / 10;
            // One whole number gets a range of its own, while a step of one still counts at this size.
            if (whole && maximum == minimum && largest < 1e14) target = 1;
            // Narrower steps than this could not be told apart at this size.
            target = Math.Max(target, largest * 1e-14);
            var exponent = target > 0 ? Math.Clamp((int)Math.Floor(Math.Log10(target)), -300, 307) : 0;
            if (whole && exponent < 0) exponent = 0;
            while (true)
            {
                foreach (var digit in (int[])[1, 2, 5])
                {
                    var scale = new Scale(digit, exponent, 0, 0);
                    var first = scale.Step(minimum);
                    var count = scale.Step(maximum) - first + 1;
                    if (count <= most && scale.Width >= target * 0.999999) return scale with { First = first, Count = (int)count };
                }
                exponent++;
            }
        }

        public double Edge(int index) => EdgeAt(First + index);

        public int Find(double number) => Math.Clamp((int)(Step(number) - First), 0, Count - 1);

        private double Width => EdgeAt(1);

        // Dividing by a whole power of ten gives exactly the same number as reading "0.3", so values on an edge are placed correctly.
        private double EdgeAt(double step)
        {
            var edge = Exponent < 0 ? step * Digit / Math.Pow(10, -Exponent) : step * Digit * Math.Pow(10, Exponent);
            return Math.Clamp(edge, -double.MaxValue, double.MaxValue);
        }

        private double Step(double number)
        {
            var step = Math.Floor(number / Width);
            if (number < EdgeAt(step)) return step - 1;
            return number >= EdgeAt(step + 1) ? step + 1 : step;
        }
    }
}
