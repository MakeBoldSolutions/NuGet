using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class CsvExportTests
{
    private static readonly CsvExportOptions Exact = new() { ProtectFormulas = false };

    [TestMethod]
    public void WritesFilteredRows()
    {
        var data = CsvLoader.Parse("Name,Note\nAda,\"a, b\"\nBob,x\nCy,\"said \"\"hi\"\"\"");
        Assert.AreEqual("Name,Note\r\nAda,\"a, b\"\r\nCy,\"said \"\"hi\"\"\"\r\n", data.Filter(DataFilter.Exclude("Name", "Bob")).ToCsv());
    }

    [TestMethod]
    [DataRow("=1+1")]
    [DataRow("@SUM(A1)")]
    [DataRow("+1+cmd|' /C calc'!A0")]
    [DataRow("-1+2")]
    [DataRow("-A1")]
    [DataRow("-")]
    [DataRow("+1-555-1234")]
    [DataRow("  =1+1")]
    [DataRow("\t=1+1")]
    [DataRow("\u200B=1+1")]
    [DataRow("\uFF1D1+1")]
    [DataRow("=HYPERLINK(\"http://example.com\",\"x\")")]
    public void ProtectsFormulas(string value)
    {
        var data = CsvLoader.Parse($"\"{value.Replace("\"", "\"\"")}\"\nx\n\"{value.Replace("\"", "\"\"")}\"");
        var written = CsvLoader.Parse(data.ToCsv(), new() { HasHeader = false });
        Assert.AreEqual("'" + value.Trim(), written.GetRow(0)[0], "The header is protected too.");
        Assert.AreEqual("'" + value, written.GetRow(2)[0]);
        Assert.AreEqual(value, CsvLoader.Parse(data.ToCsv(Exact)).GetRow(1)[0]);
    }

    [TestMethod]
    [DataRow("-5")]
    [DataRow("-5.25")]
    [DataRow("+1.5E-7")]
    [DataRow("-1.234,5")]
    [DataRow("-.5")]
    [DataRow("a=b")]
    [DataRow("2025-01-02")]
    [DataRow("O'Neil")]
    public void LeavesNumbersAndOrdinaryTextAlone(string value) =>
        Assert.AreEqual(value, CsvLoader.Parse(CsvLoader.Parse($"A;B\n{value};x", new() { Delimiter = ';' }).ToCsv()).GetRow(0)[0]);

    [TestMethod]
    public void EveryValueSurvivesARoundTrip()
    {
        var random = new Random(5);
        const string characters = "ab,;\t|\"\r\n '=-+1";
        foreach (var delimiter in new[] { ',', ';', '\t', '|' })
            for (var round = 0; round < 200; round++)
            {
                var columns = random.Next(1, 4);
                var rows = Enumerable.Range(0, random.Next(1, 8)).Select(_ => Enumerable.Range(0, columns).Select(_ =>
                {
                    var text = string.Concat(Enumerable.Range(0, random.Next(0, 6)).Select(_ => characters[random.Next(characters.Length)]));
                    return string.IsNullOrWhiteSpace(text) ? "" : text;
                }).ToArray()).ToArray();
                var source = CsvLoader.Parse(string.Join('\n', rows.Select(row => string.Join(',', row.Select(value => $"\"{value.Replace("\"", "\"\"")}\"")))), new() { HasHeader = false });
                var copy = CsvLoader.Parse(source.ToCsv(Exact with { Delimiter = delimiter }), new() { Delimiter = delimiter });
                Assert.AreEqual(rows.Length, copy.RowCount);
                for (var row = 0; row < rows.Length; row++) CollectionAssert.AreEqual(rows[row], copy.GetRow(row).ToArray());
            }
    }

    [TestMethod]
    public void WritesPivotTables()
    {
        var data = CsvLoader.Parse("Region,Product,Sales\nEast,Tea,1.5\n=x,Tea,2\n,Coffee,-4");
        var table = data.Pivot(new() { Rows = ["Region"], Columns = ["Product"], Value = "Sales", Aggregate = Aggregate.Sum });
        Assert.AreEqual("Region,Coffee,Tea,Total\r\n'=x,,2,2\r\nEast,,1.5,1.5\r\n(blank),-4,,-4\r\nTotal,-4,3.5,-0.5\r\n", table.ToCsv());
        Assert.AreEqual("Region,Coffee,Tea\r\n'=x,,2\r\nEast,,1.5\r\n(blank),-4,\r\n", table.ToCsv(new() { IncludeTotals = false }));
        Assert.AreEqual("Region,Sum of Sales\r\n'=x,2\r\nEast,1.5\r\n(blank),-4\r\nTotal,-0.5\r\n",
            data.Pivot(new() { Rows = ["Region"], Value = "Sales", Aggregate = Aggregate.Sum }).ToCsv());
        Assert.AreEqual("Count\r\n3\r\n", data.Pivot(new()).ToCsv());
        Assert.AreEqual("Region,Product,Count\r\nEast,Tea,1\r\nTotal,,1\r\n",
            data.Pivot(new() { Rows = ["Region", "Product"], Filters = [DataFilter.Include("Region", "East")] }).ToCsv());
    }

    [TestMethod]
    public async Task WritesToAWriterAndLeavesItOpen()
    {
        var data = CsvLoader.Parse("A,B\n1,é");
        using var stream = new MemoryStream();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true);
        await data.WriteCsvAsync(writer);
        await data.Pivot(new() { Rows = ["A"] }).WriteCsvAsync(writer);
        Assert.AreEqual("A,B\r\n1,é\r\nA,Count\r\n1,1\r\nTotal,1\r\n", Encoding.UTF8.GetString(stream.ToArray()));
        await Assert.ThrowsAsync<OperationCanceledException>(() => data.WriteCsvAsync(writer, cancellationToken: new CancellationToken(true)));
    }

    [TestMethod]
    public void RejectsAnImpossibleDelimiter() =>
        Assert.ThrowsExactly<ArgumentException>(() => CsvLoader.Parse("A\n1").ToCsv(new() { Delimiter = '"' }));
}
