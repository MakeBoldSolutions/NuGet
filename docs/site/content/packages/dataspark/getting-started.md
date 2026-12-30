---
layout: layouts/doc.njk
title: "Analyze CSV data"
package: dataspark
tags: [docs]
order: 10
---

`WebSpark.DataSpark` turns CSV data into column profiles, comparisons, pivot tables and chart data. It targets .NET 10 and .NET 11, and there is nothing to register.

## Profile, pivot and chart

This compiled example goes from CSV text to chart data:

<!-- snippet:dataspark -->

Each pivot row becomes a chart label, and each pivot column becomes a series. A null value means there is no data, which is different from zero.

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

## Load a file

`CsvLoader.LoadAsync` reads a stream, so it works with files, uploads and HTTP responses. Text must be UTF-8 unless you set `Encoding`. The loader stops with a `CsvFormatException` instead of dropping or changing data that it cannot read.

## Choose rows

| Filter | Keeps |
|---|---|
| `DataFilter.Include("Region", "North", "South")` | Rows with one of the values |
| `DataFilter.Exclude("Region", "")` | Rows with any other value; an empty string means blank |
| `DataFilter.Range("Sales", 1, null)` | Rows with a number in the range |

Pass filters to `data.Filter(...)`, or set them in `PivotDefinition.Filters`. A row must match all of them.

## Save a view

`PivotDefinition` converts to and from JSON with `System.Text.Json`. Column names are checked each time it runs, so a view that no longer fits the data gives a clear `ArgumentException`.

- [Package overview](/packages/dataspark/)
- [Complete API reference](/api/dataspark/)
