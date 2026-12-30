using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class ColumnChartTests
{
    [TestMethod]
    public void ProfilesIncludeQuartilesOutliersAndTopValues()
    {
        var profile = CsvLoader.Parse("N\n1\n2\n3\n4\n100").Profile().Columns[0];
        Assert.AreEqual(2, profile.Numbers!.LowerQuartile);
        Assert.AreEqual(4, profile.Numbers.UpperQuartile);
        Assert.AreEqual(1, profile.Numbers.OutlierCount);

        var text = CsvLoader.Parse("Id,T\n" + string.Join('\n', "b,a,a,c,c,,d,e,f,g,h,i,j,k".Split(',').Select(value => "x," + value))).Profile().Columns[1];
        Assert.AreEqual(ColumnProfile.TopValueCount, text.TopValues.Count);
        CollectionAssert.AreEqual(new ValueCount[] { new("a", 2), new("c", 2), new("b", 1) }, text.TopValues.Take(3).ToArray());
        Assert.AreEqual(text.MostCommon, text.TopValues[0]);
    }

    [TestMethod]
    public void QuartilesFallBetweenNumbersLikeExcel()
    {
        var numbers = Column("1", "2", "3", "4").ToBoxPlot()!;
        Assert.AreEqual(1.75, numbers.LowerQuartile);
        Assert.AreEqual(2.5, numbers.Median);
        Assert.AreEqual(3.25, numbers.UpperQuartile);
    }

    [TestMethod]
    public void CountsEveryValueUnlessLimited()
    {
        var column = CsvLoader.Parse("T,U\nb,\na,\na,\n,").Columns[0];
        CollectionAssert.AreEqual(new ValueCount[] { new("a", 2), new("b", 1) }, column.CountValues().ToArray());
        Assert.AreEqual(1, column.CountValues(1).Count);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => column.CountValues(0));
    }

    [TestMethod]
    public void BoxPlotWhiskersStopBeforeOutliers()
    {
        var box = Column("-50", "1", "2", "3", "4", "5", "6", "7", "8", "9", "60", "60").ToBoxPlot()!;
        Assert.AreEqual(1, box.LowerWhisker);
        Assert.AreEqual(9, box.UpperWhisker);
        CollectionAssert.AreEqual(new double[] { -50, 60, 60 }, box.Outliers.ToArray());

        // The quartile falls between the outlier and the rest, so the whisker must not end inside the box.
        var small = Column("0", "100", "100", "100").ToBoxPlot()!;
        Assert.AreEqual(75, small.LowerWhisker);
        CollectionAssert.AreEqual(new double[] { 0 }, small.Outliers.ToArray());
    }

    [TestMethod]
    public void HistogramCountsEveryNumberOnce()
    {
        var random = new Random(7);
        foreach (var (scale, shift) in new[] { (1.0, 0.0), (0.001, -5), (1e6, 1e6), (1e-9, 3), (1e200, 0) })
            foreach (int? most in new int?[] { null, 2, 7, 50, Histogram.MaximumRanges })
            {
                var numbers = Enumerable.Range(0, 300).Select(_ => (random.NextDouble() - 0.3) * scale + shift).ToArray();
                var histogram = Column([.. numbers.Select(number => number.ToString("R", CultureInfo.InvariantCulture))]).ToHistogram(most);
                Assert.IsTrue(histogram.Ranges.Count <= (most ?? 10), $"{scale} {most}: {histogram.Ranges.Count}");
                Assert.AreEqual(300, histogram.Ranges.Sum(range => range.Count));
                Assert.IsTrue(histogram.Ranges[0].Count > 0 && histogram.Ranges[^1].Count > 0);
                for (var index = 0; index < histogram.Ranges.Count; index++)
                {
                    var range = histogram.Ranges[index];
                    Assert.AreEqual(numbers.Count(number => number >= range.From && number < range.To), range.Count);
                    if (index > 0) Assert.AreEqual(histogram.Ranges[index - 1].To, range.From);
                }
            }
    }

    [TestMethod]
    public void HistogramPlacesNumbersOnAnEdgeInTheNextRange()
    {
        // 0.3 / 0.1 is just under 3 in floating point.
        var ranges = Column("0", "0.1", "0.2", "0.3", "0.4", "0.45").ToHistogram(5).Ranges;
        CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 2 }, ranges.Select(range => range.Count).ToArray());
        Assert.AreEqual("0.3 to 0.4", ranges[3].Label);
        Assert.AreEqual(0.3, ranges[3].From);
    }

    [TestMethod]
    public void HistogramKeepsWholeNumbersReadable()
    {
        CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5" }, Labels(Column("1", "5", "5", "3")));
        CollectionAssert.AreEqual(new[] { "0 to 9", "10 to 19", "20 to 29" }, Labels(Column("0", "11", "25"), 3));
        CollectionAssert.AreEqual(new[] { "-1", "0", "1" }, Labels(Column("-1", "1")));
        CollectionAssert.AreEqual(new[] { "7" }, Labels(Column("7", "7")));
        CollectionAssert.AreEqual(new[] { "0" }, Labels(Column("0", "0")));
        var chart = Column("1", "3", "").ToHistogram().ToChartData();
        CollectionAssert.AreEqual(new double?[] { 1, 0, 1 }, chart.Series[0].Values.ToArray());
    }

    [TestMethod]
    [DataRow("2.5", "2.5")]
    [DataRow("1e300", "1e300")]
    [DataRow("-1.7e308", "1.7e308")]
    [DataRow("1.7e308", "1.7e308")]
    [DataRow("5e-324", "1e-320")]
    [DataRow("100000000.00000001", "100000000.00000003")]
    [DataRow("-0.5", "0.5")]
    public void HistogramHandlesUnusualNumbers(string first, string second)
    {
        foreach (int? most in new int?[] { null, 2, Histogram.MaximumRanges })
        {
            var ranges = Column(first, second).ToHistogram(most).Ranges;
            Assert.AreEqual(2, ranges.Sum(range => range.Count));
            Assert.IsTrue(ranges.All(range => double.IsFinite(range.From) && double.IsFinite(range.To) && range.From < range.To));
        }
    }

    [TestMethod]
    public void ChartDataHandlesBlankAndTextColumns()
    {
        var blank = CsvLoader.Parse("A,B\nx,\ny,").Columns[1];
        Assert.AreEqual(0, blank.ToHistogram().Ranges.Count);
        Assert.AreEqual(2, blank.ToHistogram().BlankCount);
        Assert.IsNull(blank.ToBoxPlot());

        var text = CsvLoader.Parse("A\nx").Columns[0];
        Assert.ThrowsExactly<InvalidOperationException>(() => text.ToHistogram());
        Assert.ThrowsExactly<InvalidOperationException>(() => text.ToBoxPlot());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => blank.ToHistogram(1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => blank.ToHistogram(Histogram.MaximumRanges + 1));
    }

    private static string[] Labels(DatasetColumn column, int? most = null) => [.. column.ToHistogram(most).Ranges.Select(range => range.Label)];

    private static DatasetColumn Column(params string[] values) =>
        CsvLoader.Parse("Id,N\n" + string.Join('\n', values.Select(value => "x," + value))).Columns[1];
}
