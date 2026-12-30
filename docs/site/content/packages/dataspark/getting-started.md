---
layout: layouts/doc.njk
title: "Analyze CSV data"
package: dataspark
tags: [docs]
order: 10
---

`WebSpark.DataSpark` turns CSV data into column profiles, pivot tables and chart data. It targets .NET 10 and .NET 11, and there is nothing to register.

## Profile, pivot and chart

This compiled example goes from CSV text to chart data:

<!-- snippet:dataspark -->

Each pivot row becomes a chart label, and each pivot column becomes a series. A null value means there is no data, which is different from zero.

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
