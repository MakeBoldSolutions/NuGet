---
layout: layouts/doc.njk
title: "Analyze CSV data"
package: dataspark
tags: [docs]
order: 10
---

`WebSpark.DataSpark` turns CSV data into column profiles, comparisons, pivot tables, pages of rows and chart data. It targets .NET 10 and .NET 11, and there is nothing to register.

## Profile, pivot and chart

This compiled example goes from CSV text to chart data:

<!-- snippet:dataspark -->

Each pivot row becomes a chart label, and each pivot column becomes a series. A null value means there is no data, which is different from zero.

## Group dates and numbers

A pivot table has one row for each different value. `Groupings` puts dates and numbers in groups first:

<!-- snippet:dataspark-group -->

`DatePart` can be `Year`, `Quarter`, `Month`, `Day`, `MonthOfYear` or `Weekday`. `PivotGrouping.ByRange("Age", 10)` makes number ranges such as `10 to 19`. A range includes its start, and its end belongs to the next range. `ByRange` also accepts a number where a range starts.

A grouping uses the name of its column. Give it another name to use one column twice, as in the example. Groups are in calendar or number order, blank values keep a group of their own, and a group without rows is left out. A month without orders is therefore missing from a chart.

## Compare two columns

`Compare` chooses the method from the column types:

<!-- snippet:dataspark-compare -->

| Columns | Result |
|---|---|
| Two number columns | `Correlation`: the coefficient, a trend line and the points |
| A number and another column | `Groups`: statistics and a box plot for each group |
| Two other columns | `Counts`: a pivot table of row counts |

Only rows with a value in both columns count, and `ExcludedRowCount` shows how many were left out. Pass `ComparisonKind.Groups` when a number is really a category, such as a priority from 1 to 4.

The coefficient is null when there are fewer than three points or a column has only one value. A strong correlation does not show that one column causes the other.

## Chart one column

`ToHistogram()` counts numbers in equal ranges. Each range includes its start, and its end belongs to the next range. `ToBoxPlot()` returns the quartiles, whiskers and outliers. Quartiles match `QUARTILE.INC` in Excel. Outliers are more than 1.5 times the middle range outside the quartiles.

## Show one page of rows

`GetPage` filters, searches, sorts and returns one page of a large dataset. `GetDataTablesPage` does the same for the request that [DataTables](https://datatables.net/manual/server-side) sends:

<!-- snippet:dataspark-page -->

In ASP.NET Core, pass `name => request.Query[name]`, or `request.Form` for a POST. Every word of a search must be somewhere in the row. Blank values sort last in both directions. A page has at most 1,000 rows unless you pass a different limit.

An invalid request raises an `ArgumentException`; answer it with status 400. Regular expressions are searched for as plain text.

To show filter choices with counts that follow the other filters, count the filtered data: `data.Filter(others)["Region"].CountValues()`.

## Percentages, order and CSV files

<!-- snippet:dataspark-export -->

`ShareOf` works with `Count` and `Sum`. A share is a fraction, so 0.6 means 60%.

`ToCsv()` works for a dataset and for a pivot table, and `WriteCsvAsync` writes to a `TextWriter`. Text that a spreadsheet could run as a formula gets an apostrophe in front, unless you set `ProtectFormulas = false`.

## Load a file

`CsvLoader.LoadAsync` reads a stream, so it works with files, uploads and HTTP responses. Text must be UTF-8 unless you set `Encoding`. Set `DetectDelimiter` when a file can use commas, semicolons, tabs or pipes. The loader stops with a `CsvFormatException` instead of dropping or changing data that it cannot read.

## Choose rows

| Filter | Keeps |
|---|---|
| `DataFilter.Include("Region", "North", "South")` | Rows with one of the values |
| `DataFilter.Exclude("Region", "")` | Rows with any other value; an empty string means blank |
| `DataFilter.Contains("Product", "tea")` | Rows with the text anywhere in the value, ignoring case |
| `DataFilter.Range("Sales", 1, null)` | Rows with a number in the range |
| `DataFilter.DateRange("Ordered", from, to)` | Rows with a date from the first to the last day, including all of both days |

Pass filters to `data.Filter(...)`, or set them in `PivotDefinition.Filters`. A row must match all of them.

## Save a view

`PivotDefinition` converts to and from JSON with `System.Text.Json`, including its groupings and filters. Views saved with an earlier version still work. Column names are checked each time it runs, so a view that no longer fits the data gives a clear `ArgumentException`.

- [Package overview](/packages/dataspark/)
- [Complete API reference](/api/dataspark/)
