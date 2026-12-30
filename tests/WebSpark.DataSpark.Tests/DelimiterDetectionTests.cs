using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WebSpark.DataSpark.Tests;

[TestClass]
public sealed class DelimiterDetectionTests
{
    private static readonly CsvLoadOptions Detect = new() { DetectDelimiter = true };

    [TestMethod]
    [DataRow(',')]
    [DataRow(';')]
    [DataRow('\t')]
    [DataRow('|')]
    public async Task FindsEachDelimiter(char delimiter)
    {
        var csv = $"A{delimiter}B{delimiter}C\r\n1{delimiter}2{delimiter}3\r\n4{delimiter}5{delimiter}6\r\n";
        CheckRows(CsvLoader.Parse(csv, Detect));
        using var stream = new MemoryStream([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)]);
        CheckRows(await CsvLoader.LoadAsync(stream, Detect));
        static void CheckRows(Dataset data)
        {
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, data.Columns.Select(column => column.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "4", "5", "6" }, data.GetRow(1).ToArray());
        }
    }

    [TestMethod]
    [DataRow("Price;Size\n1,5;2,5\n3,5;4,5", 2, DisplayName = "Decimal commas")]
    [DataRow("Name;Note\nAda;a, b, c\nBob;d", 2, DisplayName = "Commas in some values")]
    [DataRow("\"Last, first\";Age\n\"Liu, Li\";5", 2, DisplayName = "Quoted commas")]
    [DataRow("A,B;C,D\n1,2,3\n4,5,6", 3, DisplayName = "A semicolon in a column name")]
    [DataRow("Name\nAda\nBob", 1, DisplayName = "One column")]
    [DataRow("A;B", 2, DisplayName = "Only a header")]
    [DataRow("\n\nA;B\n\n1;2\n", 2, DisplayName = "Blank lines")]
    public void HandlesUnevenAndQuotedText(string csv, int columns) =>
        Assert.AreEqual(columns, CsvLoader.Parse(csv, Detect).Columns.Count);

    [TestMethod]
    [DataRow("1,5;2,5\n3,5;4,5", DisplayName = "Two delimiters fit")]
    [DataRow("City\nAustin, TX\nDallas, TX", DisplayName = "None is in the first record")]
    [DataRow("a;b,c\n1;2\n3,4", DisplayName = "None is even")]
    [DataRow("a,b\n1:2\n3;4", DisplayName = "The one in the first record is never used again")]
    public void RefusesToGuess(string csv)
    {
        var error = Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse(csv, Detect with { AllowShortRows = true }));
        StringAssert.Contains(error.Message, "CsvLoadOptions.Delimiter");
    }

    [TestMethod]
    public void StillNamesTheLineThatIsWrong() =>
        Assert.AreEqual(3, Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse("A;B\n1;2\n3;4;5\n6;7", Detect)).LineNumber);

    [TestMethod]
    public void EmptyDataHasTheUsualError() =>
        StringAssert.Contains(Assert.ThrowsExactly<CsvFormatException>(() => CsvLoader.Parse("", Detect)).Message, "empty");

    [TestMethod]
    public async Task KeepsEveryRowWhenTheDataIsLongerThanTheSample()
    {
        // Rows of different lengths put the end of the sample in the middle of a record.
        var lines = Enumerable.Range(0, 20_000).Select(number => $"{number};{new string('x', number % 13)}y").ToArray();
        var csv = "Id;Text\n" + string.Join('\n', lines);
        Assert.IsTrue(csv.Length > 3 * 64 * 1024);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        foreach (var data in new[] { CsvLoader.Parse(csv, Detect), await CsvLoader.LoadAsync(stream, Detect) })
        {
            Assert.AreEqual(lines.Length, data.RowCount);
            for (var row = 0; row < lines.Length; row++) Assert.AreEqual(lines[row], string.Join(';', data.GetRow(row)));
        }
    }

    [TestMethod]
    public async Task ReportsTheWrongEncoding()
    {
        using var stream = new MemoryStream([.. "A;B\n"u8, 0xE9, .. ";1"u8]);
        StringAssert.Contains((await Assert.ThrowsExactlyAsync<CsvFormatException>(() => CsvLoader.LoadAsync(stream, Detect))).Message, "UTF-8");
    }
}
