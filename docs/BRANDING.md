# Package branding and attribution

All eight packages use the **Make Bold Solutions** logo and credit **Mark Hazleton and Make Bold Solutions**. The GitHub organization is spelled `MakeBoldSolutions`; NuGet.org package ownership remains `markhazleton`.

The approved 128 × 128 PNG is [branding/make-bold-solutions.png](branding/make-bold-solutions.png), copied unchanged from the existing ApiTestSpark package icon. The favicon is the approved Make Bold mark already used by DemoSite. Package icons are embedded PNGs; README images use absolute raw.githubusercontent.com URLs supported by NuGet.org.

`Directory.Build.props` owns authors, company, product and current copyright metadata. `Directory.Build.targets` supplies every package's icon, source URL, description attribution and branding tags. Each README uses the same logo, linked author/company credits, badges, source/demo/issues links and MIT license reference. Package IDs, namespaces and signing identities retain their established names.

| Package | Live demonstration |
|---|---|
| ApiTestSpark | https://demo.makeboldspark.com/api-test-spark/host-api |
| WebSpark.HttpClientUtility | https://demo.makeboldspark.com/http/ |
| WebSpark.HttpClientUtility.Crawler | https://demo.makeboldspark.com/http/ |
| WebSpark.HttpClientUtility.OpenTelemetry | https://demo.makeboldspark.com/http/ |
| WebSpark.HttpClientUtility.Testing | https://demo.makeboldspark.com/http/ |
| WebSpark.Bootswatch | https://demo.makeboldspark.com/themes/ |
| WebSpark.TaskListProcessor | https://demo.makeboldspark.com/tasks/ |
| WebSpark.Slurper | https://demo.makeboldspark.com/slurper/ |

Existing source licenses, third-party notices and historical changelogs retain their original attribution. This includes the Control Origins copyright in Bootswatch's original MIT license; a brand refresh does not remove that notice. Current Bootstrap and Bootswatch credits remain in the packaged `NOTICE.txt`.

`eng/verify-packages.py` validates the actual packed icons, README branding, author/description/copyright metadata and source URLs for every package. It also checks the Bootswatch favicon and third-party notices. These checks run on Windows and Linux before publication.

NuGet.org package contents are immutable. Branding fixes are released together at **5.0.1** rather than replacing the published 5.0.0 files. See [NuGet's README guidance](https://learn.microsoft.com/en-us/nuget/nuget-org/package-readme-on-nuget-org).
