# Publish from MakeBoldSolutions

The public source repository is `https://github.com/MakeBoldSolutions/NuGet`. GitHub organization ownership and NuGet.org package ownership are separate. The owner selected **public GitHub source under MakeBoldSolutions** and **retained NuGet.org ownership/publishing with markhazleton**. No NuGet.org organization transfer is planned for this release.

## Published release: 5.8.0

All twelve package/symbol pairs, including the new [WebSpark.Barcode](https://www.nuget.org/packages/WebSpark.Barcode/5.8.0), were published through the existing **markhazleton** trusted-publishing policy by [release run 52871851412](https://github.com/MakeBoldSolutions/NuGet/actions/runs/52871851412). Immutable tag **v5.8.0** identifies commit **37c4e65b9de0c6b131e1c3fdb93855c3047dd8b4**. The [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.8.0) preserves all twenty-four package/symbol files and `release-manifest.json`.

Every publicly downloaded package matches its original workflow artifact, allowing NuGet.org repository signing. A fresh isolated consumer restored all twelve IDs exclusively from NuGet.org, built without warnings or errors, and passed on .NET 10.0.16 and .NET 11.0.1, including Barcode check digits and SVG/PNG rendering. The release verification passed **2,219 tests**, with eight skips and no failures. Local release artifacts and public-consumer evidence are retained under `artifacts/releases/v5.8.0`.

Publishing also triggered [documentation refresh 52874813209](https://github.com/MakeBoldSolutions/NuGet/actions/runs/52874813209). DemoSite deployment and the legacy Barcode hostname redirect are separate from package publication; the owner has deployed DemoSite, and the legacy hostname now redirects to `https://demo.makeboldspark.com/barcode`.

## Published release: 5.2.0

All nine package/symbol pairs, including the new `WebSpark.PrismSpark` ID, were published by
[trusted-publishing run 49161774385](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49161774385).
The existing **markhazleton** policy accepted the new package and retains its ownership. Immutable
tag **v5.2.0** identifies **9704be51922a077c78079069b8493f0d6da6c634**. All nine NuGet.org payloads match
the original release artifacts, allowing repository signing. The [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.2.0)
preserves eighteen package/symbol files and their manifest. Documentation deployment
[49163001555](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49163001555) succeeded.

DemoSite restored its eight runtime packages from NuGet.org into a fresh isolated cache, verified
each payload against the release and passed 473 tests. It lists nine packages including the testing
helper, with Prism, FastEndpoints and workflow chat demonstrations. The owner-controlled IIS
handoff is `C:/NUGET/DemoSite/artifacts/suite-5.2.0-release/DemoSite.zip`; deployment and legacy host
cutover remain separate from source publication. Earlier records below remain historical evidence.

## Published release: 5.1.0

All eight packages and their symbols, including `WebSpark.Slurper`, were published successfully on December 13, 2026 by [trusted-publishing run 49131542575](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49131542575). Tag **v5.1.0** identifies commit **f54644158a2fb82bca08ada131577a4c12fed374**. Every NuGet.org download matches the original release payload, allowing NuGet repository signing. The [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.1.0) preserves all sixteen package/symbol files and `release-manifest.json`.

The existing markhazleton policy accepted all eight IDs from the consolidated repository. DemoSite retires its preview feed and restores the seven runtime dependencies from NuGet.org; the testing helper is the eighth catalog package. An isolated cache prevents old preview binaries with the same version from masking the release. IIS deployment remains owner-controlled; the current handoff is `C:/NUGET/DemoSite/artifacts/suite-5.1.0-release/DemoSite.zip`.

Documentation deployment [49132942784](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49132942784) succeeded after publication. The Slurper guide and API pages return HTTP 200 with suite 5.1.0 and Make Bold branding. Earlier first-release notes below are historical context.

## NuGet.org ownership

1. Sign in to NuGet.org as **markhazleton**. Keep that account's existing package ownership.
2. Existing IDs are ApiTestSpark, WebSpark.HttpClientUtility, WebSpark.HttpClientUtility.Crawler, WebSpark.HttpClientUtility.Testing and WebSpark.Bootswatch.
3. WebSpark.HttpClientUtility.OpenTelemetry and WebSpark.TaskListProcessor were absent from the NuGet.org flat-container index during review. The first release may create these IDs under the same account; the publishing policy must permit creating them.

The GitHub Actions variable **NUGET_USER=markhazleton** is configured. The owner created the matching policy, and [release run 49050284978](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49050284978) successfully exchanged its GitHub OIDC token for a NuGet API key. **All seven 5.0.0 packages are published and publicly downloadable.** All seven symbol uploads were accepted. Their NuGet.org contents match the original release artifacts, and the [GitHub release](https://github.com/MakeBoldSolutions/NuGet/releases/tag/v5.0.0) includes all fourteen packages and the checksum manifest. Original package repositories remain available during consumer and documentation-hosting cutover.

## Trusted publishing policy

Under the NuGet.org account **markhazleton**, create the policy with these exact GitHub coordinates:

| Policy field | Value |
|---|---|
| Repository owner | `MakeBoldSolutions` |
| Repository | `NuGet` |
| Workflow file | `publish-nuget.yml` — filename only |
| Environment | Leave empty; the workflow does not use a named environment |
| Package scope | All twelve IDs in `eng/packages.json`, including WebSpark.Barcode; separate ApiTestSpark and WebSpark scopes if the UI requires one glob per policy |
| Permissions | New versions for existing catalog IDs and permission to create new catalog package IDs |

The configured NUGET_USER is the NuGet profile name, not an email address or the GitHub organization. No long-lived NuGet API key is needed. The login step receives a short-lived token only in the publishing job after full verification.

NuGet documents the [policy fields and GitHub setup](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing). This policy identifies the new organization repository; policies tied to the old source repositories do not establish permission for this one.

## First release

1. Confirm the intended NuGet.org ownership and policy are active and NUGET_USER is set.
2. Review the CI artifacts, seven-package `release-manifest.json` and [migration notes](MIGRATION-5.0.md). The initial common candidate is 5.0.0; no package with a 5.x version was found during review.
3. Tag the reviewed `main` commit `v5.0.0` and push that tag. Only a matching version tag on main can enter the publishing workflow.
4. The workflow rebuilds/tests/packages the suite and checks package consumers before the publishing job. It uploads the exact release artifacts, publishes dependencies before dependents, and creates a GitHub release with packages, symbols and the manifest.
5. Confirm all seven version pages are indexed by NuGet.org. Then adopt the suite in DemoSite through package references and run its application tests before preparing a new IIS ZIP.

## Partial publication

NuGet.org versions are immutable, and the service can index packages at different times. Preserve the original release artifacts and manifest. Retry the failed publishing job from the same workflow run so it reuses those verified files; do not rebuild different binaries under an already published version. The publishing script checks the catalog, tag and original manifest before pushing and uses skip-duplicate for packages already uploaded. It compares the contents of any existing version (allowing NuGet's repository signature) and waits up to twenty minutes for all catalog packages to be indexed before creating the GitHub release. `-IndexWaitSeconds` can adjust that wait. This accommodates NuGet's [documented validation/indexing period](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package#package-validation-and-indexing), which usually takes less than fifteen minutes. The original v5.0.0 tag retains its five-minute check; rerun its failed publishing job with the same artifacts after indexing completes.

For a corrected package after an immutable version has been published, update the shared suite version and publish all twelve packages again. Keep the previous owners/policies available until the new route has been verified, then retire old publisher workflows explicitly.
