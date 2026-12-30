# Package branding and attribution

All eleven packages use the **Make Bold Solutions** logo and credit **Mark Hazleton and Make Bold Solutions**. The GitHub organization is spelled `MakeBoldSolutions`; NuGet.org package ownership remains `markhazleton`. Slurper also retains its original Jim (Dimitrios) Andrakakis MIT license.

The approved 128 x 128 PNG is [branding/make-bold-solutions.png](branding/make-bold-solutions.png), copied unchanged from the existing ApiTestSpark package icon. The favicon is the approved Make Bold mark already used by DemoSite. Package icons are embedded PNGs; README images use absolute raw.githubusercontent.com URLs supported by NuGet.org.

`Directory.Build.props` owns authors, company, product and current copyright metadata. `Directory.Build.targets` supplies every package's icon, source URL, description attribution and branding tags. Each README uses the same logo, linked author/company credits, badges, source/demo/issues links and MIT license reference. Package IDs, namespaces and signing identities retain their established names.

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

Existing source licenses, third-party notices and historical changelogs retain their original attribution. This includes the Control Origins copyright in Bootswatch's original MIT license; a brand refresh does not remove that notice. Current Bootstrap and Bootswatch credits remain in the packaged `NOTICE.txt`.

`eng/verify-packages.py` validates the actual packed icons, README branding, author/description/copyright metadata and source URLs for every package. It also checks the Bootswatch favicon and third-party notices. These checks run on Windows and Linux before publication.

NuGet.org package contents are immutable. The initial branding update shipped at **5.0.1**; the current consistency refinements are part of **5.1.0**, without replacing published package versions. See [NuGet's README guidance](https://learn.microsoft.com/en-us/nuget/nuget-org/package-readme-on-nuget-org).


## Consistency in suite 5.1.0

Use **Make Bold Solutions** for the company, **MakeBoldSpark** for the product family, and **DemoSite by MakeBoldSpark** for the demonstration host. Established package IDs and namespaces remain unchanged. Branding changes never replace original source licenses or third-party attribution.

`eng/packages.json` owns package documentation slugs and demo destinations. Run `python eng/package_branding.py` to synchronize the shared README header; `--check` detects drift. The version tool keeps those headers synchronized. CI and the actual `.nupkg` audit check exact headers, current source README content, icons, documentation links, source links and release versions.

The API workbench uses the same company/family names, approved mark, red accent and Inter Tight font. Bootswatch's shipped layout examples include the approved icon, author/company credits and documentation/demo links while retaining theme selection. DemoSite's shared layout owns the site identity and theme; its catalog renders all eleven package navigation entries and a shared package details bar for package areas. Slurper uses theme-aware surfaces, and task demos use the shared red/ember palette.

Suite 5.1.0 is published from tag v5.1.0 at f54644158a2fb82bca08ada131577a4c12fed374 by trusted-publishing run 49131542575. All eight NuGet.org payloads match the original release artifacts. DemoSite retires its temporary feed and validates the published runtime packages with an isolated cache so an older preview cannot mask a change.

Local verification on December 13: all eight package/symbol pairs pass the strengthened audit, 1,607 package tests pass with six inherited skips, and .NET 10/.NET 11 packaged consumers pass. DemoSite passes 455 tests and 32 desktop/mobile Chrome checks, including dark mode and navigation; no horizontal overflow or script/local asset errors remain. The owner deployment handoff is `C:/NUGET/DemoSite/artifacts/suite-5.1.0-release/DemoSite.zip`; earlier `brand-*` files preserve preview evidence. Details and evidence locations are recorded in DemoSite's `docs/BRANDING.md`.
