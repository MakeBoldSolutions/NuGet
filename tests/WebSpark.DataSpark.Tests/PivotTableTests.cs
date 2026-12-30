using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class PivotTableTests
{
    private static readonly Dataset Passengers = CsvLoader.Parse("""
        Sex,Class,Survived,Balance
        male,3,0,-10
        female,1,1,20
        male,1,1,30
        female,3,0,
        male,3,0,5
        """);

    [TestMethod]
    public void CountsAndAveragesIncludeZeroAndNegativeValues()
    {
        // The old application dropped every row at or below zero, so the average of Survived was always 1.
        var survived = Pivot(Aggregate.Average, "Survived");
        Assert.AreEqual(0.4, survived.GrandTotal!.Value, 1e-12);
        Assert.AreEqual(1.0 / 3, survived.RowTotals[1]!.Value, 1e-12);
        Assert.AreEqual(5, Pivot(Aggregate.Count, "Survived").GrandTotal);
        Assert.AreEqual(45, Pivot(Aggregate.Sum, "Balance").GrandTotal);
        Assert.AreEqual(-10, Pivot(Aggregate.Minimum, "Balance").GrandTotal);
        Assert.AreEqual(30, Pivot(Aggregate.Maximum, "Balance").GrandTotal);
    }

    [TestMethod]
    public void ArrangesCellsAndTotals()
    {
        var table = Pivot(Aggregate.Sum, "Balance", ["Class"]);
        CollectionAssert.AreEqual(new[] { "female", "male" }, table.Rows.Select(key => key.Label).ToArray());
        CollectionAssert.AreEqual(new[] { "1", "3" }, table.Columns.Select(key => key.Label).ToArray());
        Assert.AreEqual(20, table[0, 0]);
        Assert.IsNull(table[0, 1]);
        Assert.AreEqual(30, table[1, 0]);
        Assert.AreEqual(-5, table[1, 1]);
        CollectionAssert.AreEqual(new double?[] { 20, 25 }, table.RowTotals.ToArray());
        CollectionAssert.AreEqual(new double?[] { 50, -5 }, table.ColumnTotals.ToArray());
        Assert.AreEqual(5, table.SourceRowCount);
    }

    [TestMethod]
    public void TotalsAverageTheRowsNotTheGroups()
    {
        var table = Pivot(Aggregate.Average, "Balance", ["Class"]);
        Assert.AreEqual(25.0 / 3, table.RowTotals[1]!.Value, 1e-12);
        Assert.AreEqual(45.0 / 4, table.GrandTotal!.Value, 1e-12);
    }

    [TestMethod]
    public void CountsSkipBlanksOnlyWhenAValueColumnIsSet()
    {
        Assert.AreEqual(5, Pivot(Aggregate.Count, null).GrandTotal);
        Assert.AreEqual(4, Pivot(Aggregate.Count, "Balance").GrandTotal);
        Assert.AreEqual(2, Pivot(Aggregate.CountDistinct, "Class").GrandTotal);
    }

    [TestMethod]
    public void SortsKeysByTypeWithBlanksLast()
    {
        var data = CsvLoader.Parse("Id,Size,Text\na,10,b\nb,,B\nc,9,\nd,-1,a");
        CollectionAssert.AreEqual(new[] { "-1", "9", "10", "(blank)" }, Labels("Size"));
        CollectionAssert.AreEqual(new[] { "a", "B", "b", "(blank)" }, Labels("Text"));
        string[] Labels(string column) => [.. data.Pivot(new() { Rows = [column] }).Rows.Select(key => key.Label)];
    }

    [TestMethod]
    public void KeepsSeparateGroupsThatShareALabel()
    {
        var table = CsvLoader.Parse("A,B\nx / y,z\nx,y / z").Pivot(new() { Rows = ["A", "B"] });
        Assert.HasCount(2, table.Rows);
        Assert.AreEqual(table.Rows[0].Label, table.Rows[1].Label);
        Assert.AreNotEqual(table.Rows[0], table.Rows[1]);
    }

    [TestMethod]
    public void AppliesFiltersAndHandlesNoMatches()
    {
        var table = Passengers.Pivot(new() { Rows = ["Sex"], Filters = [DataFilter.Include("Class", "3")] });
        Assert.AreEqual(3, table.GrandTotal);
        var none = Passengers.Pivot(new() { Rows = ["Sex"], Value = "Balance", Aggregate = Aggregate.Average, Filters = [DataFilter.Include("Class", "9")] });
        Assert.IsEmpty(none.Rows);
        Assert.IsNull(none.GrandTotal);
        Assert.IsEmpty(none.ToChartData().Labels);
    }

    [TestMethod]
    public void RejectsUnusableDefinitions()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Pivot(Aggregate.Sum, null));
        Assert.ThrowsExactly<ArgumentException>(() => Pivot(Aggregate.Sum, "Sex"));
        Assert.ThrowsExactly<ArgumentException>(() => Pivot(Aggregate.Count, "Nope"));
        Assert.ThrowsExactly<ArgumentException>(() => Pivot((Aggregate)99, "Survived"));
        Assert.ThrowsExactly<ArgumentException>(() => Passengers.Pivot(new() { Rows = ["Nope"] }));
    }

    [TestMethod]
    public void LimitsTheSizeOfTheResult()
    {
        var data = CsvLoader.Parse("A,B\n" + string.Join('\n', Enumerable.Range(0, 50).Select(number => $"{number},{number}")));
        var definition = new PivotDefinition { Rows = ["A"], Columns = ["B"] };
        Assert.ThrowsExactly<InvalidOperationException>(() => data.Pivot(definition, maxCells: 2499));
        Assert.HasCount(50, data.Pivot(definition, maxCells: 2500).Rows);
    }

    [TestMethod]
    public void MakesChartData()
    {
        var chart = Pivot(Aggregate.Sum, "Balance", ["Class"]).ToChartData();
        Assert.AreEqual("Sum of Balance", chart.Title);
        CollectionAssert.AreEqual(new[] { "female", "male" }, chart.Labels.ToArray());
        CollectionAssert.AreEqual(new[] { "1", "3" }, chart.Series.Select(series => series.Name).ToArray());
        CollectionAssert.AreEqual(new double?[] { null, -5 }, chart.Series[1].Values.ToArray());
        Assert.AreEqual("Count", Pivot(Aggregate.Count, null).ToChartData().Series.Single().Name);
        Assert.AreEqual("All", Passengers.Pivot(new() { Columns = ["Sex"] }).ToChartData().Labels.Single());
    }

    [TestMethod]
    public void SavedViewsSurviveJson()
    {
        var saved = JsonSerializer.Serialize(new PivotDefinition
        {
            Name = "By sex", Rows = ["Sex"], Value = "Balance", Aggregate = Aggregate.Sum,
            Filters = [DataFilter.Range("Balance", 0, null), DataFilter.Exclude("Class", "2")]
        }, JsonSerializerOptions.Web);
        StringAssert.Contains(saved, "\"aggregate\":\"Sum\"");
        var table = Passengers.Pivot(JsonSerializer.Deserialize<PivotDefinition>(saved, JsonSerializerOptions.Web)!);
        Assert.AreEqual(55, table.GrandTotal);
        Assert.AreEqual("By sex", table.ToChartData().Title);
        var sparse = JsonSerializer.Deserialize<PivotDefinition>("""{"rows":["Sex"],"columns":null,"filters":null}""", JsonSerializerOptions.Web)!;
        Assert.AreEqual(5, Passengers.Pivot(sparse).GrandTotal);
    }

    private static PivotTable Pivot(Aggregate aggregate, string? value, string[]? columns = null) =>
        Passengers.Pivot(new() { Rows = ["Sex"], Columns = columns ?? [], Value = value, Aggregate = aggregate });
}
