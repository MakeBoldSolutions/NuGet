using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class DataPageTests
{
    private static readonly Dataset People = CsvLoader.Parse("""
        Name,City,Age,Joined
        Ada,London,36,2025-03-01
        bob,Paris,9,2024-12-31
        Cy,London,100,
        Dee,Paris,,2025-01-01
        Eve,New London,9,2025-02-01
        """);

    [TestMethod]
    public void ReturnsAPageWithCounts()
    {
        var page = People.GetPage(new() { Skip = 1, Take = 2, Filters = [DataFilter.Exclude("Name", "Ada")] });
        Assert.AreEqual(5, page.TotalCount);
        Assert.AreEqual(4, page.MatchCount);
        CollectionAssert.AreEqual(new[] { "Cy", "Dee" }, Names(page));
        CollectionAssert.AreEqual(new[] { "Dee", "Paris", "", "2025-01-01" }, page.Rows[1].ToArray());
        Assert.AreEqual(0, People.GetPage(new() { Skip = 50 }).Rows.Count);
    }

    [TestMethod]
    public void SortsByTypeWithBlanksLastInBothDirections()
    {
        CollectionAssert.AreEqual(new[] { "bob", "Eve", "Ada", "Cy", "Dee" }, Sort(new DataSort("Age")));
        CollectionAssert.AreEqual(new[] { "Cy", "Ada", "bob", "Eve", "Dee" }, Sort(new DataSort("Age", true)));
        CollectionAssert.AreEqual(new[] { "Ada", "Eve", "Dee", "bob", "Cy" }, Sort(new DataSort("Joined", true)));
        CollectionAssert.AreEqual(new[] { "Cy", "Ada", "Eve", "bob", "Dee" }, Sort(new("City"), new("Age", true)));
        CollectionAssert.AreEqual(new[] { "Ada", "bob", "Cy", "Dee", "Eve" }, Sort(new DataSort("name")));
        static string[] Sort(params DataSort[] sort) => Names(People.GetPage(new() { Sort = sort }));
    }

    [TestMethod]
    public void SearchNeedsEveryWordInAnyColumn()
    {
        CollectionAssert.AreEqual(new[] { "Ada", "Cy", "Eve" }, Names(People.GetPage(new() { Search = "LONDON" })));
        CollectionAssert.AreEqual(new[] { "Eve" }, Names(People.GetPage(new() { Search = " london  eve " })));
        CollectionAssert.AreEqual(new[] { "Ada" }, Names(People.GetPage(new() { Search = "a", SearchColumns = ["Name"] })));
        Assert.AreEqual(0, People.GetPage(new() { Search = ".*" }).MatchCount);
        Assert.AreEqual(5, People.GetPage(new() { Search = "  " }).MatchCount);
    }

    [TestMethod]
    public void ContainsFilterIgnoresCase()
    {
        CollectionAssert.AreEqual(new[] { "Ada", "Eve" }, People.Filter(DataFilter.Contains("Name", "AD", "ev"))["Name"].Values.ToArray());
        Assert.ThrowsExactly<ArgumentException>(() => People.Filter(DataFilter.Contains("Name")));
        Assert.ThrowsExactly<ArgumentException>(() => People.Filter(DataFilter.Contains("Name", "")));
    }

    [TestMethod]
    public void LimitsAndChecksTheRequest()
    {
        Assert.AreEqual(3, People.GetPage(new() { Take = int.MaxValue }, maxTake: 3).Rows.Count);
        Assert.ThrowsExactly<ArgumentException>(() => People.GetPage(new() { Skip = -1 }));
        Assert.ThrowsExactly<ArgumentException>(() => People.GetPage(new() { Take = 0 }));
        Assert.ThrowsExactly<ArgumentException>(() => People.GetPage(new() { Sort = [new("Nope")] }));
        Assert.ThrowsExactly<ArgumentException>(() => People.GetPage(new() { SearchColumns = ["Nope"] }));
    }

    [TestMethod]
    public void AnswersDataTables()
    {
        var request = Request();
        request["search[value]"] = "london";
        request["order[0][column]"] = "2";
        request["order[0][dir]"] = "desc";
        request["length"] = "2";
        var json = JsonSerializer.Serialize(People.GetDataTablesPage(request.GetValueOrDefault));
        Assert.AreEqual("""{"draw":7,"recordsTotal":5,"recordsFiltered":3,"data":[["Cy","London","100",""],["Ada","London","36","2025-03-01"]]}""", json);
    }

    [TestMethod]
    public void FollowsDataTablesColumnSettings()
    {
        var request = Request();
        request["columns[1][search][value]"] = "new lon";
        Assert.AreEqual("Eve", People.GetDataTablesPage(request.GetValueOrDefault).Data.Single()[0]);

        request = Request();
        request["columns[1][searchable]"] = "false";
        request["search[value]"] = "london";
        Assert.AreEqual(0, People.GetDataTablesPage(request.GetValueOrDefault).RecordsFiltered);

        // The page shows Age first, and a column of buttons that has no data.
        request = Request();
        request["columns[0][data]"] = "2";
        request["columns[1][data]"] = "";
        request["order[0][column]"] = "0";
        request["order[1][column]"] = "1";
        Assert.AreEqual("bob", People.GetDataTablesPage(request.GetValueOrDefault).Data[0][0]);

        request = Request();
        request["columns[2][orderable]"] = "false";
        request["order[0][column]"] = "2";
        Assert.AreEqual("Ada", People.GetDataTablesPage(request.GetValueOrDefault).Data[0][0]);
    }

    [TestMethod]
    public void AllRowsStillHasALimit()
    {
        var request = Request();
        request["length"] = "-1";
        Assert.AreEqual(5, People.GetDataTablesPage(request.GetValueOrDefault).Data.Count);
        Assert.AreEqual(2, People.GetDataTablesPage(request.GetValueOrDefault, maxTake: 2).Data.Count);
    }

    [TestMethod]
    [DataRow("draw", "<script>")]
    [DataRow("draw", null)]
    [DataRow("start", "-1")]
    [DataRow("length", "0")]
    [DataRow("length", "-2")]
    [DataRow("columns[0][data]", "4")]
    [DataRow("columns[0][data]", "Name")]
    [DataRow("order[0][column]", "9")]
    [DataRow("order[0][column]", "-1")]
    public void RejectsInvalidDataTablesRequests(string name, string? value)
    {
        var request = Request();
        request[name] = value;
        Assert.ThrowsExactly<ArgumentException>(() => People.GetDataTablesPage(request.GetValueOrDefault));
    }

    private static Dictionary<string, string?> Request()
    {
        var request = new Dictionary<string, string?> { ["draw"] = "7", ["start"] = "0", ["length"] = "10", ["search[value]"] = "", ["search[regex]"] = "false" };
        for (var index = 0; index < 4; index++)
        {
            request[$"columns[{index}][data]"] = index.ToString();
            request[$"columns[{index}][searchable]"] = "true";
            request[$"columns[{index}][orderable]"] = "true";
            request[$"columns[{index}][search][value]"] = "";
        }
        return request;
    }

    private static string[] Names(DataPage page) => [.. page.Rows.Select(row => row[0])];
}
