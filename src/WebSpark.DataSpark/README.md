# WebSpark.DataSpark

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Load CSV data, profile and compare columns, and build filtered views, pivot tables and chart data.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.DataSpark.svg)](https://www.nuget.org/packages/WebSpark.DataSpark/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.DataSpark/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/dataspark/) | [API reference](https://nuget.makeboldspark.com/api/dataspark/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/data)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.DataSpark) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.9.0**. Install only the packages your application needs.
<!-- package-branding:end -->

Load CSV data, summarize and compare its columns, build pivot tables, show large tables one page at a time, and get data that is ready for a chart or a CSV file. The package has no user interface and does not need a web framework or a database.

## Install

```sh
dotnet add package WebSpark.DataSpark --version 5.9.0
```

Targets **.NET 10 and .NET 11**. There is nothing to register.

## Load and summarize

```csharp
using WebSpark.DataSpark;

await using var file = File.OpenRead("titanic.csv");
var data = await CsvLoader.LoadAsync(file, new CsvLoadOptions { Name = "Titanic" });

foreach (var column in data.Profile().Columns)
    Console.WriteLine($"{column.Name}: {column.Kind}, {column.Minimum} to {column.Maximum}, {column.BlankCount} blank");
```

Each column profile has the type, lowest and highest value, blank and distinct counts, and most and least common value. Number columns also have the sum, mean, median, quartiles, standard deviation and number of outliers. `TopValues` lists the ten most common values, and `data["Sex"].CountValues()` lists them all.

## Compare two columns

```csharp
var ages = data.Compare("Age", "Fare");
Console.WriteLine($"{ages.Correlation?.Coefficient:0.00} from {ages.UsedRowCount} rows");

foreach (var group in data.Compare("Sex", "Fare").Groups!)
    Console.WriteLine($"{group.Value}: {group.Numbers.Mean:0.00} on average");
```

The column types decide the kind of comparison:

| Columns | Result |
|---|---|
| Two number columns | `Correlation`: the coefficient, a trend line and the points |
| A number and another column | `Groups`: statistics and a box plot for each group |
| Two other columns | `Counts`: a pivot table of row counts |

- When a number is really a category, such as a class from 1 to 3, pass `ComparisonKind.Groups`.
- Only rows with a value in both columns count. `ExcludedRowCount` shows how many were left out.
- The coefficient is null when there are fewer than three points or a column has only one value.
- A strong correlation does not show that one column causes the other.

## Build a pivot table

```csharp
var table = data.Pivot(new PivotDefinition
{
    Name = "Survival by sex and class",
    Rows = ["Sex"],
    Columns = ["Pclass"],
    Value = "Survived",
    Aggregate = Aggregate.Average,
    Filters = [DataFilter.Range("Age", 18, null)]
});

double? cell = table[0, 0];
double? average = table.GrandTotal;
```

Choose `Count`, `CountDistinct`, `Sum`, `Average`, `Minimum`, `Maximum`, `Median` or `StandardDeviation`. Totals are calculated from the source rows, so the total of an average is a true average.

- **Percentages:** set `ShareOf` to `Total`, `Row` or `Column`. A share is a fraction, so 0.25 means 25%. It works with `Count` and `Sum`, whose parts add up to the total.
- **Order:** set `RowSort` or `ColumnSort` to `HighestTotal` or `LowestTotal`. The default is by key.

### Group dates and numbers

Without grouping, every date and every number is a row of its own. `Groupings` puts them in months or ranges:

```csharp
var ages = data.Pivot(new PivotDefinition
{
    Rows = ["Age"],
    Columns = ["Sex"],
    Groupings = [PivotGrouping.ByRange("Age", 10)]
});
```

| Grouping | Groups |
|---|---|
| `PivotGrouping.ByDate("Ordered", DatePart.Month)` | `2025-01`, `2025-02`. Also `Year`, `Quarter` (`2025-Q1`) and `Day` |
| `PivotGrouping.ByDate("Ordered", DatePart.Weekday)` | `Monday`, `Tuesday`. Also `MonthOfYear` (`January`) |
| `PivotGrouping.ByRange("Age", 10)` | `0 to 9`, `10 to 19` for whole numbers |
| `PivotGrouping.ByRange("Price", 0.5)` | `0 to 0.5`, `0.5 to 1`. The end belongs to the next range |

- Groups are in calendar or number order, and blank values keep a group of their own. A group without rows is left out.
- To use one column twice, such as months down and years across, name each grouping: `PivotGrouping.ByDate("Ordered", DatePart.Year, "Year")`. Then use that name in `Rows` or `Columns`.

### Filter rows

`DataFilter` has `Include`, `Exclude`, `Contains`, `Range` for numbers and `DateRange` for dates. This keeps January to March, including all of March 31:

```csharp
DataFilter.DateRange("Ordered", new DateOnly(2025, 1, 1), new DateOnly(2025, 3, 31))
```

### Save a view

A `PivotDefinition` holds no data. Save it with `System.Text.Json` to keep a view and use it again.

## Show one page of rows

`GetPage` filters, searches, sorts and returns one page, so a large file does not have to load in the browser:

```csharp
var page = data.GetPage(new DataPageRequest
{
    Search = "miss",
    Sort = [new DataSort("Age", Descending: true)],
    Skip = 0,
    Take = 25
});

Console.WriteLine($"{page.MatchCount} of {page.TotalCount} rows match");
```

[DataTables](https://datatables.net/manual/server-side) needs one line in ASP.NET Core, with `serverSide: true` in the browser:

```csharp
app.MapGet("/passengers", (HttpRequest request) => data.GetDataTablesPage(name => request.Query[name]));
```

- A page has at most 1,000 rows unless you pass a different limit. This also applies when DataTables asks for all rows.
- An invalid request raises an `ArgumentException`. Answer it with status 400.
- Many columns make a long address. Use a POST and `request.Form` then.

## Save as CSV

```csharp
string rows = data.Filter(DataFilter.Include("Sex", "female")).ToCsv();
string totals = table.ToCsv();
```

`WriteCsvAsync` writes to a `TextWriter` instead, for large files and web responses.

Text that a spreadsheet could run as a formula, such as `=1+1`, gets an apostrophe in front. Numbers such as `-5` do not change. Set `ProtectFormulas = false` when a program reads the file and needs the exact values.

## Draw a chart

`table.ToChartData()` returns labels and series for any chart library. For example, after sending it to the browser as JSON, Chart.js needs one small step:

```js
new Chart(canvas, {
  type: "bar",
  data: {
    labels: chart.labels,
    datasets: chart.series.map(s => ({ label: s.name, data: s.values }))
  }
});
```

A number column gives chart data without a pivot table:

- `data["Fare"].ToHistogram()` counts the values in equal ranges that start and end at round numbers. Its `ToChartData()` works with the code above.
- `data["Fare"].ToBoxPlot()` returns the quartiles, whiskers and outliers.

## How data is read

- **No silent data loss.** Rows of the wrong length, misplaced quotes and the wrong text encoding raise a `CsvFormatException`, with the line number when it is known. Set `AllowShortRows` to accept rows with missing values.
- **The delimiter is a comma** unless you set `Delimiter`. With `DetectDelimiter`, the loader chooses a comma, semicolon, tab or pipe, and raises a `CsvFormatException` when the choice is not clear.
- **A column is a number or date column only when every value fits.** One stray value makes it text. `NumericCount` shows how many values are numbers, and `MissingValues` treats text such as "NA" as blank.
- **Codes stay text.** Values with leading zeros, such as `00501`, and whole numbers with more than 15 digits are not read as numbers.
- **Dates must start with the year** unless you set `DateFormats`, because `03/04/2025` means different days in different countries.
- **Blank is not zero.** Blank values are left out of every calculation. Zero and negative numbers are included.

## Using it on a website

- The whole dataset is held in memory. Set `MaxRows`, and limit the size of uploads. `IsTruncated` tells you when rows were left out.
- A pivot table is limited to 100,000 cells unless you pass a different limit.
- Values are returned exactly as they appear in the file. Encode them when you show them; Razor does this for you.
- The package never opens files by name. Check any file name that comes from a visitor before you open it.

## License

MIT. CSV parsing uses [CsvHelper](https://joshclose.github.io/CsvHelper/), a separate package under MS-PL or Apache 2.0.
