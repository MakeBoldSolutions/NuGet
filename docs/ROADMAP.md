# Roadmap

Ideas for later releases. Nothing here is scheduled or promised.

## WebSpark.DataSpark

The core package stays free of user interface code. Browser libraries belong in the application that uses it, or in a separate companion package.

### From DataTables

[DataTables](https://datatables.net/) shows, sorts and searches tables in the browser.

- **Server-side paging, sorting and searching.** Read the [request DataTables sends](https://datatables.net/manual/server-side) and return one page of rows with the total and filtered counts, so large files do not have to load in the browser. Sort by column type, as pivot keys already do. Limit the page size.
- **Filter choices.** Return the values of a column with their row counts, for filter lists such as the SearchPanes extension.

### From PivotTable.js

[PivotTable.js](https://pivottable.js.org/examples/) builds pivot tables by drag and drop. It inspired the rows, columns, value and aggregate design of `PivotDefinition`.

- **More aggregates.** Fraction of the total, of the row and of the column come first, then median and standard deviation.
- **Sort by value.** Order rows or columns by their totals, not only by their keys.
- **Derived columns.** Group dates by year or month, and numbers into ranges.
- **Import saved settings.** Convert `rows`, `cols`, `vals`, `aggregatorName`, `inclusions` and `exclusions` to a `PivotDefinition`. This would also bring over the views saved in the older Data Analysis Demo.

### Charts

The older Data Analysis Demo drew chart images on the server with Microsoft Chart Controls, which need .NET Framework and Windows drawing. `ToChartData()` replaces the data half of that work.

- **In the browser: Chart.js.** Save a chart type, title and colors with a pivot definition, and turn them into Chart.js settings. Column, bar, stacked, line, spline, area, point, pie and radar charts are all covered. Leave out 3D, which makes values harder to compare.
- **On the server, only if images are needed** for email, PDF or pages without JavaScript: a companion package that draws `ChartData` as SVG or PNG, for example with ScottPlot. Keep that dependency out of the core package.

### Demonstration

DemoSite owns the demonstration, in a `/data` area.

- Before using PivotTable.js there, check that it and jQuery UI work with the site's jQuery 4.
- When the demonstration is live, change `demoPath` in `eng/packages.json` and the demo link in the root README.
