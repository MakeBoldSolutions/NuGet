# Make Bold Solutions package releases

## 5.9.0 — Group dates and numbers

`WebSpark.DataSpark`:

- `PivotDefinition.Groupings` puts dates and numbers in groups for pivot tables, and so for the charts and CSV files made from them. `PivotGrouping.ByDate()` groups by year, quarter, month, day, month of the year or weekday. `PivotGrouping.ByRange()` groups numbers in ranges of the same size.
- One column can be grouped in two ways, such as months down and years across.
- `DataFilter.DateRange()` keeps the rows from one day to another, including all of both days.
- Existing code and saved views need no changes.

### Consistent package branding

There is no 5.8.1 on NuGet.org. Its changes are part of this release:


- Use one catalog for all twelve package descriptions, summaries and README introductions. Each starts with a short capability statement and uses the same MakeBoldSpark family name and Mark Hazleton / Make Bold Solutions credits.
- Give every package a title that starts with its package ID, and every README an Install and a License section.
- Keep the approved Make Bold Solutions logo in every package and README, and pin its SHA-256 in the artifact checks.
- Verify the public NuGet profile, version pages, search metadata, package icons and rendered README logos before completing a release. Allow metadata and image propagation, and preserve a JSON audit report with the workflow artifacts.
- Add publishing-guard regression checks for missing logos, fallback icons, stale profile versions, linked credits and inconsistent descriptions.

## 5.8.0 — Barcode generation

- Add `WebSpark.Barcode` as the twelfth package, targeting .NET 10 and .NET 11. It generates twelve formats as SVG and PNG using ZXing.Net encoding and fully managed rendering.
- Add strict format validation, retail check-digit calculation, protected quiet zones, integer module sizes, accessible SVG titles and bounded image sizes.
- Add a DemoSite playground, format gallery and product QR example at `/barcode`. See DemoSite's barcode retirement guide for the hostname cutover; publishing this suite alone does not retire the old host.

### Data, tasks and crawler improvements

`WebSpark.DataSpark`:

- Pivot tables add `Median` and `StandardDeviation`, shares of the total, row or column (`ShareOf`), and sorting by total (`RowSort`, `ColumnSort`).
- `GetPage()` filters, searches, sorts and returns one page of rows. `GetDataTablesPage()` answers DataTables requests with server-side processing on.
- `ToCsv()` and `WriteCsvAsync()` save a dataset or pivot table as CSV. Text that a spreadsheet could run as a formula is protected by default.
- `DetectDelimiter` finds out whether a comma, semicolon, tab or pipe separates the values, and stops with an error when that is not clear.
- `DataFilter.Contains()` keeps rows that contain some text.
- Existing code and saved views need no changes.

`WebSpark.TaskListProcessor`, **check your settings:** several of them had no effect before and now work.

- `AddTaskListProcessor(options => ...)` applies the options to `ITaskProcessor`, `ITaskBatchProcessor`, `ITaskStreamProcessor` and `ITaskTelemetryProvider`. Only `TaskListProcessorEnhanced` used them before.
- `WithRetryPolicy()`, `WithCircuitBreaker()`, `WithMetrics()` and `WithTelemetryExport()` turn those features on. They did nothing before. Retries repeat a task, so make sure your tasks are safe to repeat.
- `ITaskTelemetryProvider` reports the work of all processors in the registration. It was always empty before.
- Retries run the factory again, also through `ITaskProcessor`, keep to the timeout on each attempt, and stop when you cancel.
- `TaskDefinition.RetryPolicy` and `ContinueOnTaskFailure = false` work.
- With a dependency resolver, a task waits for its dependencies to finish. Before, it only started after them.
- Tasks that an open circuit rejects are in the results, as failed tasks.
- `AdvancedTaskScheduler` runs every task. It lost tasks when more were waiting than could run at once.
- The `LeastLoaded` strategy spreads a batch. It gave the whole batch to one processor before.
- Exporters receive each telemetry record once, not the full history after every batch. `HttpTelemetryExporter` accepts an `Authorization` header.
- Health checks use `HealthCheckWindow`, and are healthy when no task has run.
- When you stop reading a stream, its remaining tasks are cancelled.
- `MaxRetainedResults` limits the memory of a processor that runs for a long time.
- Concurrent telemetry additions cannot lose the cached snapshot's invalidation. Progress reporting and load-balancer utilization include every completed task.
- The metrics, retry, circuit breaker and telemetry export decorator classes are obsolete, because the processor has these features itself.

Other packages:

- `WebSpark.Slurper` no longer depends on the `System.Text.Json` package, which is part of .NET.
- `ApiTestSpark` has updated browser libraries.

`WebSpark.HttpClientUtility.Crawler`:

- `ISiteLinkChecker` checks a site for broken links. It covers pages, files, links to other sites, redirects and `#name` links, and lists the pages that contain each broken link.
- Both crawlers now read a redirected page's links from the address it moved to. Before, they looked for them on the original site and reported pages that never existed.
- Both crawlers keep links as written: upper and lower case, the part after `?`, a slash at the end, and characters such as `'`. **Check your limits:** addresses that differ only in these now count as separate pages, so a crawl can reach `MaxPages` sooner.
- `CrawlResult.FoundUrl` is now the page that linked to the result, as documented. It was the result's own address.
- `HttpRequestResult` has `FinalUrl`, the address after redirects.
- Generated sitemaps leave out addresses that redirect.

## 5.7.0 — Compare columns

- `WebSpark.DataSpark` can compare two columns with `data.Compare("Age", "Fare")`. Two number columns give a correlation and trend line, a number and a category give statistics for each group, and two categories give a table of counts. Rows with a blank in either column are left out and counted.
- Column profiles add the lower and upper quartile, the number of outliers, and the ten most common values. `CountValues()` on a column gives the full list.
- Number columns give chart data directly: `ToHistogram()` returns ranges that start and end at round numbers, and `ToBoxPlot()` returns the box, whiskers and outliers.
- Existing code needs no changes. A `ColumnProfile` now holds a list, so two profiles with the same values are no longer equal with `==`.
- The other ten packages have no code changes.

## 5.6.0 — CSV analysis

- Add `WebSpark.DataSpark` as the eleventh package. It loads CSV data, profiles columns, filters rows, builds pivot tables and returns chart-ready data. It has no user interface.
- Pivot definitions and filters convert to JSON, so an application can save views.
- The loader reports malformed rows and the wrong text encoding instead of dropping or changing data.
- The other ten packages have no code changes.

## 5.5.0 — Tailwind CSS themes

- Add `WebSpark.TailwindThemes` as the tenth package. It has three Tailwind CSS themes: Blueprint, Gazette and Make Bold Cards. Your site serves each one as a single stylesheet, with no Node.js build.
- The themes style the same `spk-` class names as `WebSpark.Bootswatch`, so one set of HTML works with both. Both packages are built from one list of classes, and neither depends on the other.
- `TailwindThemeCatalog` lists the themes and finds one by name.
- The other nine packages have no code changes.

## 5.4.1 — Dark mode without JavaScript

- In `WebSpark.Bootswatch`, the `spk-` stylesheets now follow the visitor's system setting when a page does not set `data-bs-theme`. Dark mode no longer needs JavaScript.
- **Check your pages:** if you link an `spk-` stylesheet and do not set `data-bs-theme`, visitors whose system is dark now see dark colors. To keep light colors, set `data-bs-theme="light"` on `<html>`.
- The `spk-` stylesheets no longer animate anything for visitors who ask for reduced motion. Previously some themes, such as Brite, still animated buttons.
- In the `spk-` stylesheets, long names without spaces now wrap instead of making the page too wide, and `<code>` uses the text color, because Bootstrap's pink was hard to read in some themes.
- Bootstrap stylesheets and APIs are unchanged. The other eight packages have no code changes.

## 5.4.0 — Make Bold theme and framework-neutral class names

- `WebSpark.Bootswatch` adds the Make Bold theme, with its Be Vietnam Pro and Inter Tight fonts. There are now 27 bundled themes.
- Every bundled theme also has a stylesheet for `spk-` class names, so one set of HTML can work with Bootstrap themes and with themes built another way. Its URL is the new `StyleModel.spkCss`.
- The list of `spk-` classes and variables is in the package as `themes/spk-contract.json`.
- Brite, Make Bold, Simplex, Sketchy and Zephyr passed automated contrast checks with the new stylesheets, in light and dark. The README explains the limits of the others.
- If your site already adds its own theme named "Make Bold", yours is used instead of the new one.
- Existing Bootstrap stylesheets and APIs are unchanged. The other eight packages have no code changes.

## 5.3.0 — Bootswatch themes in the package

- `WebSpark.Bootswatch` now includes 26 Bootswatch 5.3.8 themes and the fonts they use. Register them with the new `AddBootswatchBundledThemes()`. Your site serves every file, with no requests to Bootswatch, a CDN or Google Fonts, and `AddHttpClientUtility()` is not needed.
- Add your own themes to the switcher with `options.AddTheme(name, url, description)`.
- `AddBootswatchThemeSwitcher()` still loads themes from the CDN, so existing sites need no changes.
- The switcher now lists themes in a stable order. Previously the order could change when a site restarted.
- The switcher now remembers themes whose names contain spaces, such as "Make Bold".
- The Bootswatch README now includes `app.UseBootswatchAll()` in the CDN setup. Without it, the switcher is empty.
- Published sites that use the package grow by about 11 MB, including compressed copies of the themes, whether or not they use the bundled themes.
- The Bootswatch theme list includes Versa, but Versa is missing from the Bootswatch 5.3.8 npm package. It is not bundled, and its CDN link returned 404 when this release was prepared.
- `WebSpark.HttpClientUtility.Crawler` now uses HtmlAgilityPack 1.13.2. `WebSpark.HttpClientUtility.OpenTelemetry` and `WebSpark.TaskListProcessor` now use OpenTelemetry 1.22.0.
- The other eight packages have no code changes.

## 5.2.0 — PrismSpark joins the suite

- Add `WebSpark.PrismSpark` as the ninth coordinated package, targeting .NET 10 and .NET 11.
- Preserve syntax-highlighting/tokenization APIs, language grammars, plugin hooks and built-in themes.
- Retain all 52 original tests on both runtimes and 256 pinned upstream grammar fixtures, with source hashes and original MIT notices.
- Bound default grammar regex matches at five seconds, preserve explicit caller timeouts and add regression checks on both targets.
- Include PrismSpark in packed-consumer checks, compiled documentation examples and generated API/search pages.
- DemoSite owns the gallery, editor, Markdown/Pug lessons and theme controls at `/prism/`.
- NuGet.org ownership/publishing remains `markhazleton`. Existing package IDs, signing identities and public APIs are unchanged.


## 5.1.0 — Slurper joins the suite

- Add `WebSpark.Slurper` as the eighth independently installable package with XML, JSON, CSV and structured HTML extraction, serializers, dependency injection and legacy static APIs.
- Target .NET 10 and .NET 11; remove the standalone package's .NET 8 and .NET 9 targets. Consumers on those older runtimes can retain 3.5.2.
- Migrate the original library tests and fixtures, running them on both frameworks. Preserve the original MIT license and file-level source provenance.
- Standardize all eight NuGet README headers and catalog destinations, enforce exact packed README branding, and align shipped UI examples with the Make Bold Solutions identity.
- Add Slurper API reference, a compiled example and package consumer verification. DemoSite hosts the migrated pages and product APIs under `/slurper` and `/api/slurper`.

## 5.0.1 — Consistent branding and attribution

- All seven packages embed the approved Make Bold Solutions logo and credit Mark Hazleton and Make Bold Solutions in their authors, descriptions, copyright metadata and READMEs.
- Package READMEs share logo, badges, source/demo/issues links, release version and license references. Retired demo URLs and old repository badges are replaced with current destinations.
- Bootswatch includes the approved Make Bold favicon and a complete setup guide for .NET 10 and .NET 11 hosts. Existing MIT licenses and Bootstrap/Bootswatch notices are retained.
- The API workbench footer and generated API documentation link to DemoSite and retain author/company credit.
- Package verification now rejects missing or inconsistent branding. The version tool keeps package README release labels and install examples synchronized with the suite.
- A progress-reporting test compares elapsed time with the measured operation rather than assuming the operating system's timer cannot complete slightly early.

This patch changes branding, documentation and package metadata; package IDs, namespaces, public APIs, target frameworks and signing identities are preserved.

## 5.0.0 — First consolidated suite release

Version: **5.0.0**. See `VERIFICATION.md` for the build evidence and current publishing status.

- Seven existing package IDs now build from one MakeBoldSolutions repository and share one release version.
- All packages record the organization repository, company identity, source commit and source links, with individual readmes, documentation and symbols.
- Existing .NET targets, namespaces, signing identities, API baselines, source licenses and package tests are retained.
- The embedded API workbench stays a package-owned asset and passes strict TypeScript, lint and production-build checks.
- Central dependency management replaces project-local dependency versions; owned dependencies use in-repository project references.
- CI verifies Windows and Linux builds, package contents, the complete release manifest, and isolated package consumers on .NET 10 and .NET 11.
- Tagged releases publish dependencies before dependents using NuGet trusted publishing. Existing package/version pairs are immutable; see the publication recovery procedure before retrying a partial release.

See [compatibility details](MIGRATION-5.0.md) and the preserved historical changelogs for the API/runtime behavior inherited from the selected sources.
