using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class PivotGroupingTests
{
    private static readonly Dataset Sales = CsvLoader.Parse("""
        Ordered,Amount,Age
        2025-12-31 23:59,10,9
        2024-02-29 00:00,20,10
        2025-01-01 08:30,30,19
        2024-10-07 12:00,40,-1
        ,50,
        2025-02-03 00:00,60,20
        """);

    [TestMethod]
    [DataRow(DatePart.Year, "2024,2025,(blank)")]
    [DataRow(DatePart.Quarter, "2024-Q1,2024-Q4,2025-Q1,2025-Q4,(blank)")]
    [DataRow(DatePart.Month, "2024-02,2024-10,2025-01,2025-02,2025-12,(blank)")]
    [DataRow(DatePart.Day, "2024-02-29,2024-10-07,2025-01-01,2025-02-03,2025-12-31,(blank)")]
    [DataRow(DatePart.MonthOfYear, "January,February,October,December,(blank)")]
    [DataRow(DatePart.Weekday, "Monday,Wednesday,Thursday,(blank)")]
    public void GroupsDatesInCalendarOrder(DatePart part, string expected)
    {
        var table = Sales.Pivot(new() { Rows = ["Ordered"], Groupings = [PivotGrouping.ByDate("Ordered", part)], Value = "Amount", Aggregate = Aggregate.Sum });
        Assert.AreEqual(expected, Labels(table));
        Assert.AreEqual(210, table.RowTotals.Sum());
        Assert.AreEqual(210, table.GrandTotal);
    }

    [TestMethod]
    public void OneDateColumnGivesBothRowsAndColumns()
    {
        var table = Sales.Pivot(new()
        {
            Rows = ["Month"], Columns = ["Year"], Value = "Amount", Aggregate = Aggregate.Sum,
            Groupings = [PivotGrouping.ByDate("ordered", DatePart.MonthOfYear, "Month"), PivotGrouping.ByDate("Ordered", DatePart.Year, "Year")]
        });
        Assert.AreEqual("January,February,October,December,(blank)", Labels(table));
        CollectionAssert.AreEqual(new[] { "2024", "2025", "(blank)" }, table.Columns.Select(key => key.Label).ToArray());
        Assert.AreEqual(20, table[1, 0]);
        Assert.AreEqual(60, table[1, 1]);
        Assert.IsNull(table[0, 0]);
        StringAssert.StartsWith(table.ToCsv(), "Month,2024,2025,(blank),Total");
        CollectionAssert.AreEqual(new[] { "January", "February", "October", "December", "(blank)" }, table.ToChartData().Labels.ToArray());
    }

    [TestMethod]
    public void GroupsWholeNumbersInRanges()
    {
        Assert.AreEqual("-10 to -1,0 to 9,10 to 19,20 to 29,(blank)", Ranges(Sales, "Age", 10));
        Assert.AreEqual("-5 to 4,5 to 14,15 to 24,(blank)", Ranges(Sales, "Age", 10, 5));
        Assert.AreEqual("-1,9,10,19,20,(blank)", Ranges(Sales, "Age", 1));
        Assert.AreEqual("-2.5 to 0,7.5 to 10,10 to 12.5,17.5 to 20,20 to 22.5,(blank)", Ranges(Sales, "Age", 2.5));
    }

    [TestMethod]
    public void NumbersOnAnEdgeStartTheNextRange()
    {
        // In binary, 3 * 0.1 is more than 0.3 and 0.7 / 0.1 is less than 7.
        var data = CsvLoader.Parse("N\n" + string.Join('\n', Enumerable.Range(0, 100).Select(number => $"0.{number:00}")));
        var table = data.Pivot(new() { Rows = ["N"], Groupings = [PivotGrouping.ByRange("N", 0.1)] });
        CollectionAssert.AreEqual(Enumerable.Repeat<double?>(10, 10).ToArray(), table.RowTotals.ToArray());
        Assert.AreEqual("0 to 0.1", table.Rows[0].Label);
        Assert.AreEqual("0.9 to 1", table.Rows[9].Label);
        Assert.AreEqual("0 to 9,10 to 19", Ranges(CsvLoader.Parse("N\n0\n9\n10"), "N", 10));
    }

    [TestMethod]
    public void LabelsDoNotChangeWithTheFilters()
    {
        var data = CsvLoader.Parse("N\n1\n12\n30.5");
        Assert.AreEqual("0 to 10,10 to 20,30 to 40", Ranges(data, "N", 10));
        var table = data.Pivot(new() { Rows = ["N"], Groupings = [PivotGrouping.ByRange("N", 10)], Filters = [DataFilter.Range("N", null, 20)] });
        Assert.AreEqual("0 to 10,10 to 20", Labels(table));
    }

    [TestMethod]
    public void GroupingLetsAnIdLikeColumnFitTheCellLimit()
    {
        var data = CsvLoader.Parse("Day\n" + string.Join('\n', Enumerable.Range(0, 365).Select(day => new DateOnly(2025, 1, 1).AddDays(day).ToString("yyyy-MM-dd"))));
        Assert.ThrowsExactly<InvalidOperationException>(() => data.Pivot(new() { Rows = ["Day"] }, 12));
        var table = data.Pivot(new() { Rows = ["Day"], Groupings = [PivotGrouping.ByDate("Day", DatePart.Month)], RowSort = PivotSort.LowestTotal }, 12);
        Assert.AreEqual("2025-02", table.Rows[0].Label);
        Assert.AreEqual(28, table.RowTotals[0]);
    }

    [TestMethod]
    public void SavedViewsKeepTheirGroupings()
    {
        var definition = new PivotDefinition
        {
            Rows = ["When"], Columns = ["Age"],
            Groupings = [PivotGrouping.ByDate("Ordered", DatePart.Quarter, "When"), PivotGrouping.ByRange("Age", 10, 5)],
            Filters = [DataFilter.DateRange("Ordered", new(2025, 1, 1), null)]
        };
        var json = JsonSerializer.Serialize(definition);
        StringAssert.Contains(json, "\"DatePart\":\"Quarter\"");
        StringAssert.Contains(json, "\"From\":\"2025-01-01\"");
        Assert.AreEqual(Sales.Pivot(definition).ToCsv(), Sales.Pivot(JsonSerializer.Deserialize<PivotDefinition>(json)!).ToCsv());

        // A view saved before 5.9 has no groupings, and other tools may write null.
        foreach (var older in new[] { """{"Rows":["Age"]}""", """{"Rows":["Age"],"Groupings":null}""" })
            Assert.HasCount(6, Sales.Pivot(JsonSerializer.Deserialize<PivotDefinition>(older)!).Rows);
    }

    [TestMethod]
    public void AColumnWithOnlyBlanksHasOneGroup()
    {
        var data = CsvLoader.Parse("Id,Empty\na,\nb,");
        foreach (var grouping in new[] { PivotGrouping.ByDate("Empty", DatePart.Year), PivotGrouping.ByRange("Empty", 5) })
            Assert.AreEqual("(blank)", Labels(data.Pivot(new() { Rows = ["Empty"], Groupings = [grouping] })));
    }

    [TestMethod]
    public void InvalidGroupingsAreExplained()
    {
        Fails("no column named 'Missing'", PivotGrouping.ByDate("Missing", DatePart.Year));
        Fails("needs a date column", PivotGrouping.ByDate("Age", DatePart.Year));
        Fails("needs a number column", PivotGrouping.ByRange("Ordered", 5));
        Fails("either a date part or a width", new PivotGrouping { Column = "Age" });
        Fails("either a date part or a width", new PivotGrouping { Column = "Age", Width = 5, DatePart = DatePart.Year });
        Fails("unknown date part", PivotGrouping.ByDate("Ordered", (DatePart)99));
        foreach (var width in new[] { 0, -1, double.NaN }) Fails("greater than zero", PivotGrouping.ByRange("Age", width));
        Fails("too large", PivotGrouping.ByRange("Age", double.PositiveInfinity));
        Fails("too large", PivotGrouping.ByRange("Age", 5, double.NaN));
        Fails("too small", PivotGrouping.ByRange("Age", 1e-40));
        Fails("a column with that name", PivotGrouping.ByRange("Age", 5, name: "Amount"));
        Fails("is not used", PivotGrouping.ByRange("Age", 5, name: "Other"));
        Fails("Two groupings", PivotGrouping.ByRange("Age", 5), PivotGrouping.ByRange("age", 10));

        var huge = CsvLoader.Parse("N\n1e300");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => huge.Pivot(new() { Rows = ["N"], Groupings = [PivotGrouping.ByRange("N", 5)] })).Message, "too large");

        static void Fails(string message, params PivotGrouping[] groupings) => StringAssert.Contains(
            Assert.ThrowsExactly<ArgumentException>(() => Sales.Pivot(new() { Rows = ["Age", "Ordered", "Amount"], Groupings = groupings })).Message, message);
    }

    [TestMethod]
    public void DateRangesIncludeAllOfBothDays()
    {
        Assert.AreEqual("30,60,10", Amounts(new(2025, 1, 1), new(2025, 12, 31)));
        Assert.AreEqual("30", Amounts(new(2025, 1, 1), new(2025, 1, 1)));
        Assert.AreEqual("20,40", Amounts(null, new(2024, 12, 31)));
        Assert.AreEqual("30,60,10", Amounts(new(2025, 1, 1), null));
        Assert.AreEqual("", Amounts(new(2025, 6, 1), new(2025, 5, 1)));

        static string Amounts(DateOnly? from, DateOnly? to) => string.Join(',', Sales.GetPage(new()
            { Filters = [DataFilter.DateRange("Ordered", from, to)], Sort = [new("Ordered")] }).Rows.Select(row => row[1]));
    }

    [TestMethod]
    public void InvalidDateRangesAreExplained()
    {
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sales.Filter(DataFilter.DateRange("Ordered", null, null))).Message, "first or a last day");
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Sales.Filter(DataFilter.DateRange("Age", new(2025, 1, 1), null))).Message, "needs a date column");
    }

    private static string Labels(PivotTable table) => string.Join(',', table.Rows.Select(key => key.Label));

    private static string Ranges(Dataset data, string column, double width, double start = 0) =>
        Labels(data.Pivot(new() { Rows = [column], Groupings = [PivotGrouping.ByRange(column, width, start)] }));
}
