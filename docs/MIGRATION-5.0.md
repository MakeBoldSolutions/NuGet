# Consolidated package suite 5.0

The package IDs and public namespaces remain the same. Consumers install only the packages they need; each artifact is separately published to NuGet.org at the common suite version. GitHub source and package repository metadata move to `MakeBoldSolutions/NuGet`.

| Selected source | Imported commit | Notes |
|---|---|---|
| ApiTestSpark `release/v4.0.0` | `1764956229b21fc216bc42fb59c1d2a63640d98d` | The organization fork was 44 commits behind this source, with no unique commits ahead. |
| WebSpark.HttpClientUtility `release/4.0.0` | `b4b02e4a703289104ba342fb7e6f0696b8f38e70` | Four packages, existing signing key, API compatibility suppressions and package tests. |
| WebSpark.Bootswatch `002-work-remove-legacy-themes` | `e2ad8444eb8e1eb1b3c88eb7aea901723eb04f50` | Includes the theme cleanup and offline Yeti fallback. |
| TaskListProcessor `main` | `18fd737d2ecdf6c111aec3d9b55a43643642c43d` | Preserves the WebSpark.TaskListProcessor identity and library tests. |

`migration-sources.json` records per-file source hashes and import paths. Original source repositories and their histories have not been deleted or rewritten. Existing local changes in those checkouts were preserved; deployment settings and unrelated working files were not imported.

The API workbench library and its React SPA stay together here; `ui/ApiTestSpark` supplies embedded assets to `src/ApiTestSpark`. Its strict TypeScript, ESLint and MSTest gates remain. Dedicated demo applications, test cases coupled to the old demo host, secrets, human-only archives and generated build outputs are excluded.

## Slurper joins in 5.1.0

Imported from Slurper commit `2fd2a29cee533a3303e94c74a4f158d243c4586f`. `WebSpark.Slurper` keeps its package ID, public types and namespaces, and now uses the suite version, dependency management, branding and release pipeline. The original Jim (Dimitrios) Andrakakis MIT license is retained unchanged.

The standalone 3.5.2 targets were .NET 8, .NET 9 and .NET 10. The suite targets .NET 10 and .NET 11; .NET 8/.NET 9 consumers should retain 3.5.2 until upgrading. The inherited tests run on both supported frameworks. The old README is preserved in `docs/history/slurper`.

The original checkout remains at `C:/NUGET/Slurper` with its Git history intact. Its demo controllers, views and bundled data now live in DemoSite's Slurper area, using DemoSite's shared layout, host environment and packaged dependencies.

## Compatibility carried from the selected sources

- HTTP client packages and ApiTestSpark retain .NET 10 and .NET 11 builds. TaskListProcessor retains .NET 10 and adds an explicit .NET 11 build so its logging/options dependencies match the consuming framework. Bootswatch retains .NET 10 and is also checked in a .NET 11 consumer.
- HTTP client 4 source changes remain: unsafe HTTP methods are not retried by default, circuits are isolated by host, and the optional tracing implementation is in the OpenTelemetry companion package. Add that package when using those tracing types.
- ApiTestSpark 4 source changes remain: the default OpenAPI path is `/openapi/v1.json`, remote base URL paths are preserved/enforced, and cross-origin remote calls require the configured origin policy. See its prior changelog for the full upgrade details.
- Bootswatch no longer ships site-specific mom/texecon assets. Those names resolve to Yeti; an offline fallback remains. It now consumes the suite HTTP client through a project reference, and the packaged consumer checks their interaction.
- Shared external dependency versions are centralized in `Directory.Packages.props`. Package production versions are controlled separately by `eng/Version.props`.
- Existing HTTP and Bootswatch strong-name keys are retained to preserve signing identities. The suite assembly version advances to the shared major release.

The migration does not change MakeBoldSpark.com's application packages or deploy DemoSite. The live site remains on its tested existing package artifacts until a suite release is published and separately adopted.

The optional `eng/verify-demosite.ps1 -DemoSiteSource C:\NUGET\DemoSite` command tests a fresh isolated copy against the actual package feed. Its adoption record lists the package-version updates and legacy direct framework pins that need aligning to DemoSite's .NET 11 target; it does not modify or deploy the source checkout.

Before archiving the old package repositories, complete the [publishing setup](PUBLISHING.md), publish/index the suite and validate the DemoSite consumer. The separate HTTP package documentation site still has its own deployment; keep it available while its documentation hosting is reconciled.
