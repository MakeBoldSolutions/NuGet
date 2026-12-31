# Package branding and attribution

All twelve packages belong to **MakeBoldSpark**, the .NET package suite from **Make Bold Solutions**. Credit **Mark Hazleton and Make Bold Solutions** consistently. The GitHub organization is `MakeBoldSolutions`; NuGet.org ownership remains `markhazleton`. Established package IDs, namespaces, signing identities and original licenses are retained.

## Icons and logos

The approved [128 × 128 PNG](branding/make-bold-solutions.png) is embedded as `make-bold-solutions.png` in every package. Every README links to the same asset through its absolute `raw.githubusercontent.com` URL. Its approved SHA-256 is `0136c1e7e85e0f16d65f6401a1314a63d3856e459aa8c45f21f708970ad1820c`.

The icon has a white background so the red and black Make Bold Solutions mark remains legible in light and dark NuGet galleries. The [favicon](branding/make-bold-solutions.ico) is the approved mark already used by DemoSite and the Bootswatch layout. Reuse these assets rather than generating a different logo for each package.

The live audit of 5.8.0 confirmed that all twelve public icon URLs return the approved PNG, and every rendered README uses the shared logo and linked credits. A screenshot taken during release propagation can show NuGet's fallback icon or mix previous and current version metadata even when the package contains the correct icon. Check the actual public responses before changing an approved asset.

## Voice and shared message

Use one short, complete sentence describing what the package helps a developer do. Start with an active verb, use concrete capabilities, and keep detailed feature lists and setup instructions in the package guide. Avoid superlatives and blanket setup claims.

Use **MakeBoldSpark** for the package family, **Make Bold Solutions** for the company, and **DemoSite by MakeBoldSpark** for demonstrations. The shared metadata suffix is:

> Part of MakeBoldSpark. Developed by Mark Hazleton and Make Bold Solutions.

Each README includes the same logo, catalog summary, family identity, linked author/company credits, badges, documentation/API/demo/source/issues links and suite release number. Package-specific technical explanations follow that shared introduction.

## One catalog and enforced checks

`eng/packages.json` owns the twelve capability summaries, documentation slugs and demo destinations. Run `python eng/package_branding.py` to synchronize every README and generate `eng/PackageDescriptions.props`. Each project keeps its own `Title`, written as `PackageId - Short purpose`. Every README has an `Install` and a `License` section. Project files do not keep competing `Description` or `Summary` values. `Directory.Build.targets` imports the generated metadata and supplies the shared icon, source URL, release notes and branding tags. `Directory.Build.props` owns author/company/product/copyright metadata.

- `python eng/package_branding.py --check` detects source and generated-header drift.
- `eng/verify-packages.py` checks the actual package descriptions, original licenses, exact README headers, approved icon hash and payload, source links, credits and release versions. Bootswatch layout assets and third-party notices are also checked.
- `python -m unittest discover -s eng/tests` tests the public publishing gate against fallback icons, missing README logos, stale profile versions, linked credit text and inconsistent descriptions.
- `python eng/verify-public-branding.py artifacts/packages --wait-seconds 1200 --output artifacts/public-branding.json` checks all twelve public profile icons, version pages, rendered README logos/credits and NuGet Package Manager search descriptions against the immutable release artifacts. It also downloads the public README logo and verifies its bytes. It accepts valid approved PNG bytes when the CDN serves a generic content type.

The release workflow runs the public check after packages are indexed and retains the JSON evidence. Allow time for NuGet image and metadata propagation. For a partial release, preserve the original artifacts and retry the failed publishing job; never rebuild different contents under an already published version.

## Demonstrations

| Package | Live demonstration |
|---|---|
| WebSpark.HttpClientUtility | https://demo.makeboldspark.com/http/ |
| WebSpark.HttpClientUtility.Crawler | https://demo.makeboldspark.com/http/Crawler |
| WebSpark.HttpClientUtility.OpenTelemetry | https://demo.makeboldspark.com/http/ |
| WebSpark.HttpClientUtility.Testing | https://demo.makeboldspark.com/Home/Packages#testing-example |
| WebSpark.Bootswatch | https://demo.makeboldspark.com/themes/ |
| WebSpark.TaskListProcessor | https://demo.makeboldspark.com/tasks/ |
| ApiTestSpark | https://demo.makeboldspark.com/api-test-spark/host-api |
| WebSpark.Slurper | https://demo.makeboldspark.com/slurper/ |
| WebSpark.PrismSpark | https://demo.makeboldspark.com/prism/ |
| WebSpark.TailwindThemes | https://demo.makeboldspark.com/Home/Packages |
| WebSpark.DataSpark | https://demo.makeboldspark.com/data |
| WebSpark.Barcode | https://demo.makeboldspark.com/barcode |

## Attribution and releases

Original source licenses, third-party notices and historical changelogs retain their attribution. This includes Slurper's Jim (Dimitrios) Andrakakis license, Bootswatch's Control Origins notice, Bootstrap/Bootswatch credits and the bundled PrismJS and ZXing.Net provenance. Branding updates do not replace those notices.

NuGet versions are immutable. The initial shared branding shipped in 5.0.1; 5.8.1 centralizes the twelve-package message and adds the public verification gate. See [publication procedures](PUBLISHING.md), [release notes](RELEASE-NOTES.md) and [historical release evidence](../VERIFICATION.md).
