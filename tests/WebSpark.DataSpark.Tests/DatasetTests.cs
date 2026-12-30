using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class DatasetTests
{
    [TestMethod]
    public void ProfilesNumbersByValueNotByText()
    {
        // The old application compared text, so it reported 93.5 as the highest fare.
        var fare = Profile("Fare", "93.5", "512.3292", "7.25", "", "7.25");
        Assert.AreEqual("7.25", fare.Minimum);
        Assert.AreEqual("512.3292", fare.Maximum);
        Assert.AreEqual(1, fare.BlankCount);
        Assert.AreEqual(4, fare.NumericCount);
        Assert.AreEqual(3, fare.DistinctCount);
        Assert.AreEqual(new ValueCount("7.25", 2), fare.MostCommon);
        Assert.AreEqual(new ValueCount("93.5", 1), fare.LeastCommon);
    }

    [TestMethod]
    public void CalculatesNumberStatistics()
    {
        var numbers = Profile("N", "2", "4", "4", "4", "5", "5", "7", "9").Numbers!;
        Assert.AreEqual(2, numbers.Minimum);
        Assert.AreEqual(9, numbers.Maximum);
        Assert.AreEqual(40, numbers.Sum);
        Assert.AreEqual(5, numbers.Mean);
        Assert.AreEqual(4.5, numbers.Median);
        Assert.AreEqual(Math.Sqrt(32.0 / 7), numbers.StandardDeviation!.Value, 1e-12);
        Assert.IsNull(Profile("N", "2").Numbers!.StandardDeviation);
        Assert.AreEqual(4, Profile("N", "9", "4", "1").Numbers!.Median);
    }

    [TestMethod]
    public void ShowsHowManyValuesInATextColumnAreNumbers()
    {
        var profile = Profile("N", "1", "2", "unknown");
        Assert.AreEqual(DataKind.Text, profile.Kind);
        Assert.AreEqual(2, profile.NumericCount);
        Assert.IsNull(profile.Numbers);
    }

    [TestMethod]
    public void ProfilesDatesAndText()
    {
        var date = Profile("D", "2025/02/01", "2024-12-31");
        Assert.AreEqual("2024-12-31", date.Minimum);
        Assert.AreEqual("2025/02/01", date.Maximum);
        Assert.AreEqual("apple", Profile("T", "Banana", "apple").Minimum);
    }

    [TestMethod]
    public void FiltersCombine()
    {
        var data = CsvLoader.Parse("Party,Age\nNDP,22\nNDP,\nLiberal,40\n,30\nNDP,0");
        Assert.AreEqual(3, data.Filter(DataFilter.Include("party", "NDP")).RowCount);
        Assert.AreEqual(1, data.Filter(DataFilter.Include("Party", "")).RowCount);
        Assert.AreEqual(2, data.Filter(DataFilter.Exclude("Party", "NDP")).RowCount);
        Assert.AreEqual(2, data.Filter(DataFilter.Range("Age", null, 22)).RowCount);
        Assert.AreEqual(1, data.Filter(DataFilter.Include("Party", "NDP"), DataFilter.Range("Age", 1, null)).RowCount);
        Assert.AreEqual(5, data.RowCount);
    }

    [TestMethod]
    public void FilteringKeepsColumnTypes()
    {
        var data = CsvLoader.Parse("Code,N\n1,1\nx,2").Filter(DataFilter.Include("Code", "1"));
        Assert.AreEqual(DataKind.Text, data["Code"].Kind);
        Assert.AreEqual(1, data["N"].GetNumber(0));
        Assert.AreEqual(1, data.Profile().Columns[0].NumericCount);
    }

    [TestMethod]
    public void RejectsUnusableFilters()
    {
        var data = CsvLoader.Parse("Party,Age\nNDP,22");
        Assert.ThrowsExactly<ArgumentException>(() => data.Filter(DataFilter.Include("Nope", "x")));
        Assert.ThrowsExactly<ArgumentException>(() => data.Filter(DataFilter.Range("Party", 1, 2)));
        Assert.ThrowsExactly<ArgumentException>(() => data.Filter(DataFilter.Range("Age", null, null)));
        Assert.ThrowsExactly<ArgumentException>(() => data.Filter(new DataFilter { Column = "Age", Kind = (DataFilterKind)9 }));
    }

    [TestMethod]
    public void ProfilesConvertToJson()
    {
        var json = JsonSerializer.Serialize(CsvLoader.Parse("N\n1").Profile(), JsonSerializerOptions.Web);
        StringAssert.Contains(json, "\"kind\":\"Number\"");
    }

    private static ColumnProfile Profile(string name, params string[] values) =>
        CsvLoader.Parse($"Id,{name}\n" + string.Join('\n', values.Select(value => "x," + value))).Profile().Columns[1];
}
