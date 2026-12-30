using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class ColumnComparisonTests
{
    [TestMethod]
    public void TwoNumberColumnsGiveACorrelation()
    {
        // Anscombe's first dataset has published results.
        var result = CsvLoader.Parse("X,Y\n10,8.04\n8,6.95\n13,7.58\n9,8.81\n11,8.33\n14,9.96\n6,7.24\n4,4.26\n12,10.84\n7,4.82\n5,5.68").Compare("x", "y");
        Assert.AreEqual(ComparisonKind.Correlation, result.Kind);
        Assert.AreEqual("X", result.X);
        Assert.AreEqual(0.81642, result.Correlation!.Coefficient!.Value, 1e-5);
        Assert.AreEqual(0.50009, result.Correlation.TrendLine!.Slope, 1e-5);
        Assert.AreEqual(3.00009, result.Correlation.TrendLine.Intercept, 1e-5);
        Assert.AreEqual(8.00100, result.Correlation.TrendLine.At(10), 1e-4);
        Assert.AreEqual(new ChartPoint(10, 8.04), result.Correlation.Points[0]);
        Assert.IsNull(result.Groups);
        Assert.IsNull(result.Counts);
    }

    [TestMethod]
    public void BlanksNeverPairValuesFromDifferentRows()
    {
        // Dropping blanks from each column on its own would pair 1-20, 2-30 and so on.
        var result = CsvLoader.Parse("X,Y\n1,\n2,20\n,99\n3,30\n4,40\n,").Compare("X", "Y");
        Assert.AreEqual(3, result.UsedRowCount);
        Assert.AreEqual(3, result.ExcludedRowCount);
        Assert.AreEqual(1, result.Correlation!.Coefficient!.Value, 1e-12);
        CollectionAssert.AreEqual(new ChartPoint[] { new(2, 20), new(3, 30), new(4, 40) }, result.Correlation.Points.ToArray());
    }

    [TestMethod]
    [DataRow("1,1\n2,2", false, DisplayName = "Two points")]
    [DataRow("0.1,1\n0.1,2\n0.1,3", false, DisplayName = "X has one value")]
    [DataRow("1,0.1\n2,0.1\n3,0.1", true, DisplayName = "Y has one value")]
    public void ACorrelationThatMeansNothingIsNull(string rows, bool hasLine)
    {
        var correlation = CsvLoader.Parse("X,Y\n" + rows).Compare("X", "Y").Correlation!;
        Assert.IsNull(correlation.Coefficient);
        Assert.AreEqual(hasLine ? new TrendLine(0, 0.1) : null, correlation.TrendLine);
    }

    [TestMethod]
    [DataRow("1e200,1e200\n2e200,2e200\n3e200,3e200")]
    [DataRow("1e-200,1\n2e-200,2\n3e-200,3")]
    public void ExtremeNumbersStillConvertToJson(string rows)
    {
        var correlation = CsvLoader.Parse("X,Y\n" + rows).Compare("X", "Y").Correlation!;
        Assert.IsNull(correlation.Coefficient);
        JsonSerializer.Serialize(correlation);
    }

    [TestMethod]
    public void ANumberAndACategoryGiveGroupsInEitherOrder()
    {
        var data = CsvLoader.Parse("Sex,Fare\nmale,10\nfemale,30\nmale,20\nfemale,\n,5\nfemale,50");
        foreach (var result in new[] { data.Compare("Sex", "Fare"), data.Compare("Fare", "Sex") })
        {
            Assert.AreEqual(ComparisonKind.Groups, result.Kind);
            Assert.AreEqual("Sex", result.X);
            Assert.AreEqual("Fare", result.Y);
            Assert.AreEqual(2, result.ExcludedRowCount);
            CollectionAssert.AreEqual(new[] { "female", "male" }, result.Groups!.Select(group => group.Value).ToArray());
            Assert.AreEqual(2, result.Groups![0].Count);
            Assert.AreEqual(40, result.Groups[0].Numbers.Mean);
            Assert.AreEqual(15, result.Groups[1].BoxPlot.Median);
        }
    }

    [TestMethod]
    public void ANumberCanBeUsedAsACategory()
    {
        var result = CsvLoader.Parse("Priority,Hours\n10,1\n2,5\n2,7").Compare("Priority", "Hours", ComparisonKind.Groups);
        Assert.AreEqual("Priority", result.X);
        CollectionAssert.AreEqual(new[] { "2", "10" }, result.Groups!.Select(group => group.Value).ToArray());
        Assert.AreEqual(6, result.Groups![0].Numbers.Mean);
    }

    [TestMethod]
    public void TwoCategoriesGiveCounts()
    {
        var result = CsvLoader.Parse("Team,Status\nA,Open\nA,Closed\nB,Open\nA,Open\n,Open\nB,").Compare("Team", "Status");
        Assert.AreEqual(ComparisonKind.Counts, result.Kind);
        Assert.AreEqual(4, result.UsedRowCount);
        Assert.AreEqual(4, result.Counts!.GrandTotal);
        Assert.AreEqual("A", result.Counts.Rows[0].Label);
        Assert.AreEqual("Open", result.Counts.Columns[1].Label);
        Assert.AreEqual(2, result.Counts[0, 1]);
        Assert.IsNull(result.Counts[1, 0]);
    }

    [TestMethod]
    public void AnEmptyColumnGivesNoGroups()
    {
        var result = CsvLoader.Parse("Team,Score\nA,\nB,").Compare("Team", "Score", ComparisonKind.Groups);
        Assert.AreEqual(0, result.Groups!.Count);
        Assert.AreEqual(2, result.ExcludedRowCount);
    }

    [TestMethod]
    public void RejectsComparisonsThatDoNotSuitTheColumns()
    {
        var data = CsvLoader.Parse("Team,Status,Score\nA,Open,1\nB,Closed,2");
        Assert.ThrowsExactly<ArgumentException>(() => data.Compare("Team", "missing"));
        Assert.ThrowsExactly<ArgumentException>(() => data.Compare("Team", "team"));
        Assert.ThrowsExactly<ArgumentException>(() => data.Compare("Team", "Score", ComparisonKind.Correlation));
        Assert.ThrowsExactly<ArgumentException>(() => data.Compare("Team", "Status", ComparisonKind.Groups));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => data.Compare("Team", "Status", (ComparisonKind)9));
        Assert.ThrowsExactly<InvalidOperationException>(() => data.Compare("Team", "Score", maxCells: 1));
        Assert.ThrowsExactly<InvalidOperationException>(() => data.Compare("Team", "Status", maxCells: 3));
    }
}
