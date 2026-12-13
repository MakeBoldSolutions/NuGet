# First consolidated suite release

Version: **5.0.0**. See `VERIFICATION.md` for the build evidence and current publishing status.

- Seven existing package IDs now build from one MakeBoldSolutions repository and share one release version.
- All packages record the organization repository, company identity, source commit and source links, with individual readmes, documentation and symbols.
- Existing .NET targets, namespaces, signing identities, API baselines, source licenses and package tests are retained.
- The embedded API workbench stays a package-owned asset and passes strict TypeScript, lint and production-build checks.
- Central dependency management replaces project-local dependency versions; owned dependencies use in-repository project references.
- CI verifies Windows and Linux builds, package contents, the complete release manifest, and isolated package consumers on .NET 10 and .NET 11.
- Tagged releases publish dependencies before dependents using NuGet trusted publishing. Existing package/version pairs are immutable; see the publication recovery procedure before retrying a partial release.

See [compatibility details](MIGRATION-5.0.md) and the preserved historical changelogs for the API/runtime behavior inherited from the selected sources.
