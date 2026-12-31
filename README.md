# Make Bold Solutions NuGet packages

[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

Twelve separate NuGet packages are maintained and released together from [MakeBoldSolutions/NuGet](https://github.com/MakeBoldSolutions/NuGet). The shared release version comes from `eng/Version.props`. The first coordinated release, **5.0.0**, is published on NuGet.org; its packages, symbols and checksum manifest are attached to the [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.0.0).

The **5.0.1 branding update** gives every package the same Make Bold Solutions icon, linked Mark Hazleton/company credits, source links and README structure. Original licenses and third-party attribution are retained. See [branding standards](docs/BRANDING.md) and [release notes](docs/RELEASE-NOTES.md).

| Package | Supported targets | Documentation | Demo |
|---|---|---|---|
| WebSpark.Barcode | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/barcode/) | [Demo](https://demo.makeboldspark.com/barcode) |
| WebSpark.HttpClientUtility | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/http-client/) | [Demo](https://demo.makeboldspark.com/http/) |
| WebSpark.HttpClientUtility.Crawler | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/crawler/) | [Demo](https://demo.makeboldspark.com/http/Crawler) |
| WebSpark.HttpClientUtility.OpenTelemetry | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/opentelemetry/) | [Demo](https://demo.makeboldspark.com/http/) |
| WebSpark.HttpClientUtility.Testing | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/testing/) | [Demo](https://demo.makeboldspark.com/Home/Packages#testing-example) |
| WebSpark.Bootswatch | .NET 10 | [Guide](https://nuget.makeboldspark.com/packages/bootswatch/) | [Demo](https://demo.makeboldspark.com/themes/) |
| WebSpark.TaskListProcessor | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/task-list-processor/) | [Demo](https://demo.makeboldspark.com/tasks/) |
| ApiTestSpark | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/api-test-spark/) | [Demo](https://demo.makeboldspark.com/api-test-spark/host-api) |
| WebSpark.Slurper | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/slurper/) | [Demo](https://demo.makeboldspark.com/slurper/) |
| WebSpark.PrismSpark | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/prismspark/) | [Demo](https://demo.makeboldspark.com/prism/) |
| WebSpark.TailwindThemes | .NET 10 | [Guide](https://nuget.makeboldspark.com/packages/tailwind-themes/) | [Sample app](https://github.com/MakeBoldSolutions/UISampleSpark) |
| WebSpark.DataSpark | .NET 10, .NET 11 | [Guide](https://nuget.makeboldspark.com/packages/dataspark/) | [Demo](https://demo.makeboldspark.com/data/) |

Package IDs, namespaces and existing signing identities are preserved. The GitHub repository is public under MakeBoldSolutions; company metadata uses the display name Make Bold Solutions. NuGet.org package ownership and the publishing account remain **markhazleton**, as selected by the owner. Follow the [publishing handoff](docs/PUBLISHING.md) for the new repository's trusted-publishing policy.

All demonstrations are in [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com). This repository owns package code, the embedded API workbench SPA, package tests, package documentation and releases. It contains no deployed sample website and builds independently of the other workspace repositories.

**Suite 5.9.0** groups dates and numbers in DataSpark pivot tables and charts, and gives all twelve packages the same introduction, description style, titles and logo checks.

**Suite 5.8.0** adds cross-platform barcode and QR Code generation as the twelfth package, with a playground, gallery and product QR example in DemoSite.

**Suite 5.7.0** adds column comparison, fuller column profiles, histograms and box plots to DataSpark.

**Suite 5.5.0** adds TailwindThemes as the tenth package, with Tailwind CSS themes for the same class names as Bootswatch.

**Suite 5.2.0** adds PrismSpark as the ninth package, preserving its grammar, highlighting, plugin and theme APIs.

**Suite 5.1.0** adds Slurper as its eighth package, targeting .NET 10 and .NET 11. The standalone 3.5.2 package remains the choice for .NET 8/.NET 9 consumers.

## Unified documentation

The [NuGet documentation site](https://nuget.makeboldspark.com) covers all twelve packages with installation guides, compiled examples, searchable API reference, migration advice and original license notices. Its source and automated Pages deployment live in this repository; [maintainer instructions](docs/DOCUMENTATION.md) explain the build and legacy routes.

## Build and verify

Use the .NET 10 and 11 SDK/runtimes, Node.js 24, Python 3.11+ and PowerShell 7. From `C:\NUGET\NuGet`:

```powershell
./eng/verify.ps1
```

Verification installs locked npm dependencies, checks the workbench's lint/type rules and production build, restores/builds the solution, runs the package tests, packs the explicit twelve-package catalog, and checks the actual package contents. A separate consumer restores those `.nupkg` files into an isolated cache and exercises them together on .NET 10 and .NET 11 without sibling source references or external API calls.

Outputs are under `artifacts/packages`: twelve `.nupkg` files, twelve symbol packages and `release-manifest.json` with source commit, frameworks, dependencies and SHA-256 checksums. Build outputs and runtime data are excluded from Git. Windows and Linux CI run the same verification.

## Versions and releases

```powershell
python eng/set-version.py 5.0.2
./eng/verify.ps1
```

Commit the version change and release notes, then tag that reviewed commit `v5.0.2`. The publishing workflow requires the tag to match `SuiteVersion`, builds and tests the entire suite, and publishes all twelve packages and symbols using NuGet trusted publishing. Branch builds never publish. The embedded SPA's npm version is updated by the version script and checked against the suite version before publication.

Owned project references become NuGet dependencies on at least the shared release version. Synchronized release numbers do not force consumers to upgrade every installed package together; use the versions in the suite manifest for the tested combination.

Ideas for later releases are in the [roadmap](docs/ROADMAP.md).

See [verification results](VERIFICATION.md), [migration and compatibility](docs/MIGRATION-5.0.md), [release notes](docs/RELEASE-NOTES.md), [publishing setup](docs/PUBLISHING.md) and [source provenance](migration-sources.json). Original licenses remain in `LICENSES`, and prior changelogs remain in `docs/history`. The original repositories are retained until the publishing cutover succeeds.
