using System.Globalization;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class CsvLoaderTests
{
    [TestMethod]
    public void KeepsEveryRow()
    {
        // The application this package replaces skipped the first ten rows of every file.
        var csv = "Id\n" + string.Join('\n', Enumerable.Range(1, 308));
        var data = CsvLoader.Parse(csv);
        Assert.AreEqual(308, data.RowCount);
        Assert.AreEqual("1", data.GetRow(0)[0]);
        Assert.AreEqual("308", data.GetRow(307)[0]);
        Assert.IsFalse(data.IsTruncated);
    }

    [TestMethod]
    public void ReadsQuotedDelimitersQuotesAndLineBreaks()
    {
        var data = CsvLoader.Parse("Name,Note\r\n\"Liu, Laurin\",\"said \"\"hi\"\"\"\r\nAda,\"line 1\nline 2\"\r\n");
        CollectionAssert.AreEqual(new[] { "Liu, Laurin", "said \"hi\"" }, data.GetRow(0).ToArray());
        CollectionAssert.AreEqual(new[] { "Ada", "line 1\nline 2" }, data.GetRow(1).ToArray());
    }

    [TestMethod]
    public void NamesBlankAndRepeatedHeadersUniquely()
    {
        var data = CsvLoader.Parse(",name, Name ,name (2),Column 1\n1,2,3,4,5");
        CollectionAssert.AreEqual(new[] { "Column 1 (2)", "name", "Name (3)", "name (2)", "Column 1" }, data.Columns.Select(column => column.Name).ToArray());
        Assert.AreEqual("3", data["NAME (3)"].Values[0]);
    }

    [TestMethod]
    public void GeneratesNamesWithoutAHeader()
    {
        var data = CsvLoader.Parse("a;1\nb;2", new CsvLoadOptions { HasHeader = false, Delimiter = ';', Name = "letters" });
        Assert.AreEqual("letters", data.Name);
        Assert.AreEqual(2, data.RowCount);
        Assert.AreEqual("b", data["Column 1"].Values[1]);
    }

    [TestMethod]
    [DataRow("A,B\n1,2\n3", 3)]
    [DataRow("A,B\n1,2,3", 2)]
    public void ReportsRowsOfTheWrongLength(string csv, int line)
    {
        var error = Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse(csv));
        Assert.AreEqual(line, error.LineNumber);
    }

    [TestMethod]
    public void AllowsShortRowsOnRequestButNeverDropsExtraValues()
    {
        var options = new CsvLoadOptions { AllowShortRows = true };
        Assert.AreEqual("", CsvLoader.Parse("A,B\n1", options)["B"].Values[0]);
        Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse("A,B\n1,2,3", options));
        Assert.AreEqual(1, CsvLoader.Parse("A,B\n1,2,").RowCount);
    }

    [TestMethod]
    [DataRow("A,B\nx\"y,2")]
    [DataRow("A,B\n\"x\"y,2")]
    [DataRow("A,B\n1,\"never closed\n3,4")]
    public void RejectsMisplacedQuotes(string csv) => Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse(csv));

    [TestMethod]
    public void EmptyDataFailsButAHeaderAloneIsValid()
    {
        Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse(""));
        var data = CsvLoader.Parse("A,B\n");
        Assert.AreEqual(0, data.RowCount);
        Assert.AreEqual(DataKind.Empty, data["A"].Kind);
        Assert.IsNull(data.Profile().Columns[0].MostCommon);
    }

    [TestMethod]
    public void ReportsWhenTheRowLimitLeavesRowsOut()
    {
        Assert.IsTrue(CsvLoader.Parse("A\n1\n2\n3", new CsvLoadOptions { MaxRows = 2 }).IsTruncated);
        var exact = CsvLoader.Parse("A\n1\n2", new CsvLoadOptions { MaxRows = 2 });
        Assert.IsFalse(exact.IsTruncated);
        Assert.AreEqual(2, exact.RowCount);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => CsvLoader.Parse("A\n1", new CsvLoadOptions { MaxRows = 0 }));
    }

    [TestMethod]
    [DataRow("1|2.5|-3|1e3", DataKind.Number)]
    [DataRow("1||2", DataKind.Number)]
    [DataRow("1|2|n/a", DataKind.Text)]
    [DataRow("n/a|1|2", DataKind.Text)]
    [DataRow("00501|10001", DataKind.Text)]
    [DataRow("0|0.5|-0.25", DataKind.Number)]
    [DataRow("4111111111111111", DataKind.Text)]
    [DataRow("NaN|1", DataKind.Text)]
    [DataRow("Infinity|1", DataKind.Text)]
    [DataRow("1e999", DataKind.Text)]
    [DataRow("2015-08-06|2015/08/07 10:30", DataKind.Date)]
    [DataRow("03/04/2025", DataKind.Text)]
    [DataRow("10:30", DataKind.Text)]
    [DataRow("| ", DataKind.Empty)]
    public void RecognizesATypeOnlyWhenEveryValueFits(string values, DataKind expected)
    {
        // The old application used the type of the last row alone.
        var data = CsvLoader.Parse("Id,V\n" + string.Join('\n', values.Split('|').Select(value => "x," + value)));
        Assert.AreEqual(expected, data["V"].Kind);
    }

    [TestMethod]
    public void TreatsChosenTextAsBlank()
    {
        var column = CsvLoader.Parse("Height\n203\n-\nn/a", new CsvLoadOptions { MissingValues = ["-", "N/A"] })["Height"];
        Assert.AreEqual(DataKind.Number, column.Kind);
        Assert.AreEqual(203, column.GetNumber(0));
        Assert.IsNull(column.GetNumber(1));
    }

    [TestMethod]
    public void DoesNotDependOnTheServerCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.AreEqual(1.5, CsvLoader.Parse("A\n1.5")["A"].GetNumber(0));
        }
        finally { CultureInfo.CurrentCulture = original; }
        var german = new CsvLoadOptions { Delimiter = ';', Culture = CultureInfo.GetCultureInfo("de-DE"), NumberStyles = NumberStyles.Float | NumberStyles.AllowThousands, DateFormats = ["dd.MM.yyyy"] };
        var data = CsvLoader.Parse("A;B\n1.234,5;31.12.2025", german);
        Assert.AreEqual(1234.5, data["A"].GetNumber(0));
        Assert.AreEqual(new DateTime(2025, 12, 31), data["B"].GetDate(0));
    }

    [TestMethod]
    public void ConvertsOffsetsToUtc()
    {
        var date = CsvLoader.Parse("A\n2025-01-01T00:30:00+02:00")["A"].GetDate(0);
        Assert.AreEqual(new DateTime(2024, 12, 31, 22, 30, 0), date);
        Assert.AreEqual(DateTimeKind.Utc, date!.Value.Kind);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReportsTheWrongEncodingInsteadOfReplacingCharacters(bool withByteOrderMark)
    {
        byte[] bytes = [.. withByteOrderMark ? Encoding.UTF8.Preamble : [], .. Encoding.Latin1.GetBytes("Name\nHélène")];
        await Assert.ThrowsExactlyAsync<CsvFormatException>(() => CsvLoader.LoadAsync(new MemoryStream(bytes)));
    }

    [TestMethod]
    public async Task ReadsOtherEncodingsAndByteOrderMarks()
    {
        using var latin = new MemoryStream(Encoding.Latin1.GetBytes("Name\nHélène"));
        var data = await CsvLoader.LoadAsync(latin, new CsvLoadOptions { Encoding = Encoding.Latin1 });
        Assert.AreEqual("Hélène", data["Name"].Values[0]);
        Assert.IsTrue(latin.CanRead);
        data = await CsvLoader.LoadAsync(new MemoryStream([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes("\"Name\"\nHélène")]));
        Assert.AreEqual("Hélène", data["Name"].Values[0]);
        Assert.AreEqual("x", CsvLoader.Parse("\uFEFF\"Name\"\nx")["Name"].Values[0]);
    }

    [TestMethod]
    public async Task StopsWhenCancelled()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => CsvLoader.LoadAsync(new StringReader("A\n1"), cancellationToken: source.Token));
    }
}
