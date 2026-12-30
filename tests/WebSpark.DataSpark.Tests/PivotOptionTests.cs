using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class PivotOptionTests
{
    private static readonly Dataset Orders = CsvLoader.Parse("""
        Region,Product,Sales
        East,Tea,10
        East,Coffee,30
        West,Tea,40
        West,Tea,20
        North,Coffee,
        """);

    [TestMethod]
    public void SharesDivideByTheChosenTotal()
    {
        var total = Pivot(PivotShare.Total);
        Assert.AreEqual(0.3, total[0, 0]);
        Assert.AreEqual(0.4, total.RowTotals[0]);
        Assert.AreEqual(0.7, total.ColumnTotals[1]);
        Assert.AreEqual(1, total.GrandTotal);

        var row = Pivot(PivotShare.Row);
        Assert.AreEqual(0.75, row[0, 0]);
        Assert.AreEqual(1, row.RowTotals[0]);
        Assert.AreEqual(0.7, row.ColumnTotals[1]);

        var column = Pivot(PivotShare.Column);
        Assert.AreEqual(1, column[0, 0]);
        Assert.AreEqual(10.0 / 70, column[0, 1]!.Value, 1e-12);
        Assert.AreEqual(0.4, column.RowTotals[0]);
        Assert.AreEqual(1, column.ColumnTotals[1]);
    }

    [TestMethod]
    public void SharesOfNothingAreNull()
    {
        var row = Pivot(PivotShare.Row);
        Assert.AreEqual("North", row.Rows[1].Label);
        Assert.IsNull(row[1, 0]);
        Assert.IsNull(row.RowTotals[1]);
        Assert.IsNull(row[2, 0], "West sold no coffee.");
        var zero = CsvLoader.Parse("A,B\nx,5\ny,-5").Pivot(new() { Rows = ["A"], Value = "B", Aggregate = Aggregate.Sum, ShareOf = PivotShare.Total });
        Assert.IsNull(zero[0, 0]);
        Assert.IsNull(zero.GrandTotal);
    }

    [TestMethod]
    [DataRow(Aggregate.Average)]
    [DataRow(Aggregate.CountDistinct)]
    [DataRow(Aggregate.Median)]
    public void SharesNeedPartsThatAddUp(Aggregate aggregate)
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => Orders.Pivot(new() { Rows = ["Region"], Value = "Sales", Aggregate = aggregate, ShareOf = PivotShare.Row }));
        StringAssert.Contains(error.Message, "Count or Sum");
    }

    [TestMethod]
    public void MedianAndDeviationMatchTheColumnProfile()
    {
        var expected = Orders.Profile().Columns[2].Numbers!;
        Assert.AreEqual(25, Summarize(Aggregate.Median).GrandTotal);
        Assert.AreEqual(expected.Median, Summarize(Aggregate.Median).GrandTotal);
        Assert.AreEqual(expected.StandardDeviation, Summarize(Aggregate.StandardDeviation).GrandTotal);
        Assert.AreEqual(Math.Sqrt(200), Summarize(Aggregate.StandardDeviation).RowTotals[0]!.Value, 1e-12);
        var single = Orders.Pivot(new() { Rows = ["Product"], Value = "Sales", Aggregate = Aggregate.StandardDeviation });
        Assert.IsNull(single.RowTotals[0], "One number has no deviation.");
        Assert.IsNull(Summarize(Aggregate.Median).RowTotals[1], "North has no numbers.");
        static PivotTable Summarize(Aggregate aggregate) => Orders.Pivot(new() { Rows = ["Region"], Value = "Sales", Aggregate = aggregate });
    }

    [TestMethod]
    public void SortsByTotalWithEmptyTotalsLast()
    {
        CollectionAssert.AreEqual(new[] { "West", "East", "North" }, Labels(PivotSort.HighestTotal));
        CollectionAssert.AreEqual(new[] { "East", "West", "North" }, Labels(PivotSort.LowestTotal));
        CollectionAssert.AreEqual(new[] { "East", "North", "West" }, Labels(PivotSort.Key));
        // Every row share totals 1, so the order must come from the values behind the shares.
        CollectionAssert.AreEqual(new[] { "West", "East", "North" }, Labels(PivotSort.HighestTotal, PivotShare.Row));
        static string[] Labels(PivotSort sort, PivotShare share = PivotShare.None) =>
            [.. Orders.Pivot(new() { Rows = ["Region"], Value = "Sales", Aggregate = Aggregate.Sum, RowSort = sort, ShareOf = share }).Rows.Select(key => key.Label)];
    }

    [TestMethod]
    public void SortingMovesCellsWithTheirKeys()
    {
        var table = Orders.Pivot(new() { Rows = ["Region"], Columns = ["Product"], Value = "Sales", Aggregate = Aggregate.Sum, RowSort = PivotSort.HighestTotal, ColumnSort = PivotSort.HighestTotal });
        CollectionAssert.AreEqual(new[] { "Tea", "Coffee" }, table.Columns.Select(key => key.Label).ToArray());
        Assert.AreEqual(60, table[0, 0]);
        Assert.AreEqual(30, table[1, 1]);
        CollectionAssert.AreEqual(new double?[] { 70, 30 }, table.ColumnTotals.ToArray());
    }

    [TestMethod]
    public void EqualTotalsStayInKeyOrder()
    {
        var table = CsvLoader.Parse("A\nc\nb\na\nb").Pivot(new() { Rows = ["A"], RowSort = PivotSort.HighestTotal });
        CollectionAssert.AreEqual(new[] { "b", "a", "c" }, table.Rows.Select(key => key.Label).ToArray());
    }

    [TestMethod]
    public void SavesTheNewSettingsAsJson()
    {
        var saved = JsonSerializer.Serialize(new PivotDefinition { ShareOf = PivotShare.Row, RowSort = PivotSort.HighestTotal, Aggregate = Aggregate.Median });
        StringAssert.Contains(saved, "\"ShareOf\":\"Row\"");
        var loaded = JsonSerializer.Deserialize<PivotDefinition>(saved)!;
        Assert.AreEqual(PivotShare.Row, loaded.ShareOf);
        Assert.AreEqual(PivotSort.HighestTotal, loaded.RowSort);
        Assert.AreEqual(PivotShare.None, JsonSerializer.Deserialize<PivotDefinition>("""{"Rows":["A"]}""")!.ShareOf, "Views saved by earlier versions still load.");
    }

    [TestMethod]
    public void ChartsNameTheShare() =>
        Assert.AreEqual("Sum of Sales, share of row", Pivot(PivotShare.Row).ToChartData().ValueLabel);

    private static PivotTable Pivot(PivotShare share) =>
        Orders.Pivot(new() { Rows = ["Region"], Columns = ["Product"], Value = "Sales", Aggregate = Aggregate.Sum, ShareOf = share });
}
