# Package consolidation verification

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

The owner supplied the active trust policy, and its repository ID `1494491121` and organization ID `247883486` match GitHub. The `v5.0.0` tag points to verified code commit `9c1a65804547209552c4623c5a64900d5260eae1`. [Release run 49050284978](https://github.com/MakeBoldSolutions/NuGet/actions/runs/49050284978) passed its full verification job, authenticated successfully through NuGet trusted publishing, and received successful upload acknowledgements for all seven packages and seven symbol packages. **Public validation/indexing is still being verified.** The original artifacts and manifest are preserved locally at `artifacts/releases/v5.0.0`. The workflow's five-minute indexing guard expired after upload, so recovery must reuse that same publishing job and artifact set. Main now allows a twenty-minute wait for future releases; the immutable first tag is unchanged. See the [publishing procedure](docs/PUBLISHING.md).
