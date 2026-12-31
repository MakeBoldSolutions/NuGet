# Package consolidation verification

## Published suite 5.8.0 — Barcode

Published December 30, 2026 (December 31 UTC) by [release run 52871851412](https://github.com/MakeBoldSolutions/NuGet/actions/runs/52871851412). Immutable tag **v5.8.0** identifies **37c4e65b9de0c6b131e1c3fdb93855c3047dd8b4**. The suite now includes twelve packages, with [WebSpark.Barcode 5.8.0](https://www.nuget.org/packages/WebSpark.Barcode/5.8.0) published under **markhazleton** through the existing trusted-publishing policy. All twelve package/symbol pairs and the checksum manifest are attached to the [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.8.0).

Release verification passed **2,219 tests**, with eight skips and no failures, including 31 Barcode tests on each target framework. Frontend vulnerability checks, package metadata/content checks, and isolated artifact consumers passed. All twelve publicly downloaded NuGet.org package payloads match the original workflow artifacts, allowing repository signing. A separate consumer restored every package exclusively from NuGet.org into an empty cache, built with zero warnings or errors, and passed all 18 integration checks on both .NET 10.0.16 and .NET 11.0.1. Barcode check-digit calculation and SVG/PNG rendering passed through the published package. Evidence is retained locally in `artifacts/releases/v5.8.0`, including the immutable artifacts, isolated public package cache and `public-verification.log`.

Publication triggered [documentation refresh 52874813209](https://github.com/MakeBoldSolutions/NuGet/actions/runs/52874813209). Earlier sections retain their historical release evidence.

## Published suite 5.2.0 — PrismSpark

Published December 13, 2026 by [release run 49161774385](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49161774385), from immutable tag v5.2.0 at **9704be51922a077c78079069b8493f0d6da6c634**. The nine-package catalog adds WebSpark.PrismSpark for .NET 10 and .NET 11. Source hashes, original licenses and 256 PrismJS fixtures at pinned commit 76dde18a575831c91491895193f56081ac08b0c5 are retained.

Windows/Linux [CI 49161214234](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49161214234) and release verification passed: **1,715 tests passed, six inherited skips**, including 54 PrismSpark tests on each framework. Default grammar regex matches are bounded at five seconds and explicit caller timeouts are retained. All nine package/symbol pairs passed metadata, source, license, branding and payload checks. Isolated packed consumers passed on both frameworks, including syntax highlighting. All nine publicly downloaded NuGet packages match the immutable release payloads, allowing repository signing. Compiled documentation examples and API reflection passed; the generated site contains 441 pages and more than 31,300 checked internal links/anchors, with no broken links.

The [release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.2.0) preserves all eighteen package/symbol files and the manifest. Documentation [deployment 49163001555](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49163001555) succeeded. DemoSite's fresh NuGet.org-only restore verifies all eight runtime payloads against the release and passes 473 tests. Chrome passes 22 desktop/mobile route checks and five interactive flows, including actual SignalR updates. DemoSite owns the interactive Prism pages, FastEndpoints and workflow chat. Its IIS deployment remains owner-controlled; source retirement and the ZIP handoff are tracked there. Earlier sections below record previous releases and their original verification states.

## Published suite 5.1.0 - December 13, 2026

[Release run 49131542575](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49131542575) passed verification and published all eight package/symbol pairs using trusted publishing. The immutable tag **v5.1.0** identifies **f54644158a2fb82bca08ada131577a4c12fed374**. The downloaded release artifact passes `eng/verify-packages.py --verify-manifest`; all eight NuGet.org package payloads match it using `eng/check-publication.py --require-all`, allowing only repository signing. All sixteen artifacts and the manifest are preserved in the GitHub release.

The tagged commit also passed Windows/Linux CI [49131538048](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49131538048). The documentation build and deployment [49132942784](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49132942784) succeeded; `/packages/slurper/` and `/api/slurper/` return 200 with version 5.1.0 and Make Bold branding. Local release evidence is under `artifacts/release-5.1.0`.

DemoSite removes the checked-in preview feed, restores its seven runtime packages into an empty cache from NuGet.org, and compares every restored payload with this release. Its full build and **455 tests** pass; frontend audit reports zero vulnerabilities. The final owner deployment handoff is `C:/NUGET/DemoSite/artifacts/suite-5.1.0-release/DemoSite.zip`. Production IIS deployment remains pending. Sections below preserve the earlier preview and migration verification history.

## Current 5.1.0 branding verification (local)

All eight package READMEs and artifacts pass the catalog-driven branding audit. Package tests: **1,607 passed**, six inherited skips; DemoSite: **455 passed**. Chrome verified **32 desktop/mobile screens**, mobile navigation, theme persistence and zero horizontal overflow or script/local asset errors. The API workbench passes TypeScript, ESLint and production build. Packaged consumers pass on .NET 10 and .NET 11. The approved logo bytes match all package icons, the Bootswatch layout asset and DemoSite. See [branding standards](docs/BRANDING.md). Evidence is under `artifacts/brand-*`; the local DemoSite ZIP is `C:/NUGET/DemoSite/artifacts/brand-release/DemoSite.zip`. Publication and deployment remain pending.

## 5.1.0 Slurper integration — local, unpublished

Verified December 13, 2026 on Windows. The suite now contains eight packages; Slurper builds and tests for `net10.0;net11.0`. Its original ID, namespaces, APIs and MIT license are retained. Its .NET 8/.NET 9 targets are removed; consumers on those runtimes can retain standalone 3.5.2.

- Suite Release build passed. Tests: **1,607 passed, six inherited skips**, zero failures. Slurper: **234 passed and three inherited skips on each framework**.
- All **eight package/symbol pairs** passed the content/metadata/license/branding audit. Isolated packaged consumers passed on .NET 10.0.16 and .NET 11.0.1.
- DemoSite adopted the actual packages through a repository-local temporary feed and passed **439 tests**, including Slurper extraction, search, routes and OpenAPI integration. Its local deployment ZIP includes the Slurper assembly and catalogs.
- Compiled documentation examples passed. Documentation has **280 indexed pages**, **366 total pages including compatibility pages**, and **24,840 verified links/anchors** across all eight packages, with no broken internal links.
- The original Slurper checkout remains unchanged. `migration-sources.json` records source hashes at commit `2fd2a29cee533a3303e94c74a4f158d243c4586f`; its previous README is preserved in `docs/history/slurper`.

Evidence is under ignored `artifacts/slurper-*` directories. These are local preview artifacts from the base Git commit plus uncommitted integration changes. Commit/review the source and rebuild immutable release artifacts before publication. No package publication, site deployment or source-repository retirement was performed. Existing documentation/nullability/analyzer warnings remain.

## Unified documentation

The canonical site is [nuget.makeboldspark.com](https://nuget.makeboldspark.com), built and deployed from this repository through the [documentation workflow](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/documentation.yml).

The documentation build covers all seven package guides and **197 exported types / 1,284 declared public members**. The final content includes **244 canonical pages** plus compatibility routes, API-aware search, compiled examples, installation/migration guidance and original licenses. More than 20,000 internal links, anchors and repository source links pass verification; all 25 imported guide snapshots pass their original SHA-256 checks.

Desktop/mobile Chrome checks passed for 18 public pages, searches across all seven packages, API anchors, code copying, theme persistence and legacy guide navigation. Documentation examples execute against synthetic HTTP handlers without contacting provider services. Original HTTP/task sources and their provenance are preserved separately from current guides. See [documentation maintenance](docs/DOCUMENTATION.md).

The package suite still passes all 1,139 tests and isolated .NET 10/11 consumers on Windows and Linux after the documentation migration. Published 5.0.1 packages and tags remain immutable; new README documentation links will be included in a future package release.

## 5.0.1 branding verification

All seven packed packages use the identical approved 128 × 128 Make Bold Solutions PNG. Authors, descriptions, copyright metadata and README headers credit **Mark Hazleton and Make Bold Solutions**. Source links, README badges and DemoSite destinations are aligned. Bootswatch static assets use DemoSite's approved Make Bold favicon. Original source licenses and Bootstrap/Bootswatch third-party notices are preserved.

Local verification passed frontend strict TypeScript, lint, production build and npm audit (zero vulnerabilities), all **1,139 package tests**, the seven-package content audit and isolated package consumers on **.NET 10.0.16 and .NET 11.0.1**. The version tool was also exercised through a prerelease-version round trip in an isolated copy; all seven README version labels and install commands stayed synchronized.

The test run exposed one additional timer-resolution assumption in the imported long-running-task progress test. Its elapsed time is now checked against the measured enclosing operation. Production processing semantics and public APIs are unchanged. The automated package audit requires shared icon bytes, author credits, matching README versions, valid image destinations, source links and original license contents.

Local evidence is under the ignored `artifacts/branding` directory. [Branding standards](docs/BRANDING.md) describe the shared metadata and assets. The coordinated patch version is **5.0.1**; 5.0.0 remains immutable.

## 5.0.0 consolidation verification

Reviewed December 12, 2026. The public repository is [MakeBoldSolutions/NuGet](https://github.com/MakeBoldSolutions/NuGet), with the local checkout at `C:\NUGET\NuGet`. NuGet.org ownership remains with **markhazleton**; the GitHub Actions variable `NUGET_USER` is configured accordingly.

The [successful Windows and Linux CI run](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49047971897) verified the package code and release infrastructure at commit `a98bffa52a98fd6bd057c98e59ef0fedf62510d5`. Later documentation changes clarify installation and the tested task API.

| Check | Result |
|---|---|
| Catalog | Seven separate package IDs, all using shared candidate version 5.0.0 |
| Package targets | Six libraries build for .NET 10 and .NET 11; Bootswatch retains .NET 10 and is also exercised by a .NET 11 consumer |
| Project layout | Seven library projects and five test projects; no deployed demo application |
| Package tests | **1,139 passed**, none failed or skipped, on each CI operating system |
| API workbench SPA | Locked dependency installation, zero npm audit findings, lint, strict TypeScript and production build passed |
| Package contents | Seven `.nupkg` files and seven `.snupkg` files; shared versions, expected framework assemblies/XML, original licenses, readmes/icons, source metadata, theme scripts and symbols verified |
| Source provenance | Selected branches/commits and per-file original hashes recorded in `migration-sources.json` |
| Signing identities | Original HTTP and Bootswatch keys retained |
| Binary source metadata | Packed assembly source commits match the release manifest |
| Isolated package consumers | Both runtimes pass all ten checks: seven assemblies load, versions/commits match, workbench HTML/JS are embedded, HTTP/tracing/fakes cooperate, crawler resolves, themes retain offline fallback and task processing succeeds |
| DemoSite adoption rehearsal | **415 tests passed** in an isolated copy against actual 5.0.0 package artifacts; source/deployment were not modified |
| Publication guard | An incorrect version tag is rejected before any NuGet login/push |

The DemoSite rehearsal used `eng/verify-demosite.ps1` and recorded its adoption changes and passing evidence under `artifacts/demo-consumer/d9572f0-949AA83CD017-b8527db2`. It identified older direct framework pins to align with the application's .NET 11 target when adopting the published suite. These artifact directories and private application source are excluded from this repository.

Initial CI exposed asynchronous progress-observer races in the imported task tests. Their observations now use a synchronous serialized `IProgress<T>` implementation; assertions still verify the completed progress values. The timing assertion measures the enclosing operation rather than assuming a 100 ms timer cannot finish slightly early. Existing production processing semantics were preserved.

The package artifact verifier also caught missing XML documentation and an incorrect license destination before publication. Every library now generates its XML documentation before SDK evaluation, and each package contains the original source license as a root `LICENSE.txt` file.

The owner supplied the active trust policy, and its repository ID `1494491121` and organization ID `247883486` match GitHub. The `v5.0.0` tag points to verified code commit `9c1a65804547209552c4623c5a64900d5260eae1`. [Release run 49050284978](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49050284978) passed its full verification job, authenticated through NuGet trusted publishing, and successfully uploaded all seven packages and seven symbol packages. **All seven 5.0.0 versions are publicly downloadable and their contents match the original artifacts**, allowing NuGet.org's repository signature. The [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.0.0) contains all fourteen packages and the checksum manifest.

The first attempt's five-minute indexing guard expired after upload. After indexing completed, the failed publishing job was resumed using the original artifacts and completed successfully on attempt 2. The immutable tag and package contents were preserved. Artifacts are retained locally at `artifacts/releases/v5.0.0`. Main now allows a twenty-minute indexing wait for future releases. See the [publishing procedure](docs/PUBLISHING.md).

The retry/content verification was also checked against the prior WebSpark.HttpClientUtility 3.0.1 release: the original GitHub artifact and NuGet.org repository-signed copy had different archive hashes but identical payloads after excluding the repository signature entry.
