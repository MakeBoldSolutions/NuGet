# Publish from MakeBoldSolutions

The source repository is `https://github.com/MakeBoldSolutions/NuGet`. GitHub organization ownership and NuGet.org package ownership are separate. Changing package author/company metadata does not transfer ownership of existing NuGet.org packages.

## NuGet.org ownership

1. Sign in to NuGet.org using the package-maintaining account. Existing workflows use the profile `markhazleton`.
2. If the packages should be owned by the NuGet.org organization **MakeBoldSolutions**, create that organization if necessary and add the maintaining account. Its existence has not been confirmed during consolidation.
3. Add MakeBoldSolutions as an owner of the existing ApiTestSpark, WebSpark.HttpClientUtility, WebSpark.HttpClientUtility.Crawler, WebSpark.HttpClientUtility.Testing and WebSpark.Bootswatch packages and complete the ownership acceptance. Retain the current owner through the first successful release.
4. WebSpark.HttpClientUtility.OpenTelemetry and WebSpark.TaskListProcessor were absent from the NuGet.org flat-container index during review. The first release may create these package IDs; ensure the selected publishing policy permits creating them.

These operations are performed in the package owner's NuGet.org account. No NuGet.org account session or policy-management connector is available to the assistant in this workspace. Original repositories remain available until this cutover is complete.

## Trusted publishing policy

Create the policy under the intended NuGet.org package owner with these exact GitHub coordinates:

| Policy field | Value |
|---|---|
| Repository owner | `MakeBoldSolutions` |
| Repository | `NuGet` |
| Workflow file | `publish-nuget.yml` — filename only |
| Environment | Leave empty; the workflow does not use a named environment |
| Package scope | All seven catalog IDs; separate ApiTestSpark and WebSpark scopes if the UI requires one glob per policy |
| Permissions | New versions for the existing IDs; new packages for the two unpublished IDs |

Set GitHub repository Actions variable **NUGET_USER** to the NuGet profile used for the matching policy login. It is the profile name, not an email address or the GitHub repository owner. No long-lived NuGet API key is needed. The login step receives a short-lived token only in the publishing job after full verification.

NuGet documents the [policy fields and GitHub setup](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) and [organization account management](https://learn.microsoft.com/en-us/nuget/nuget-org/organizations-on-nuget-org). With a private repository, a new policy can initially have a seven-day activation window; complete the first publication while it is active, or reactivate it before publishing.

## First release

1. Confirm the intended NuGet.org ownership and policy are active and NUGET_USER is set.
2. Review the CI artifacts, seven-package `release-manifest.json` and [migration notes](MIGRATION-5.0.md). The initial common candidate is 5.0.0; no package with a 5.x version was found during review.
3. Tag the reviewed `main` commit `v5.0.0` and push that tag. Only a matching version tag on main can enter the publishing workflow.
4. The workflow rebuilds/tests/packages the suite and checks package consumers before the publishing job. It uploads the exact release artifacts, publishes dependencies before dependents, and creates a GitHub release with packages, symbols and the manifest.
5. Confirm all seven version pages are indexed by NuGet.org. Then adopt the suite in DemoSite through package references and run its application tests before preparing a new IIS ZIP.

## Partial publication

NuGet.org versions are immutable, and the service can index packages at different times. Preserve the original release artifacts and manifest. Retry the failed publishing job from the same workflow run so it reuses those verified files; do not rebuild different binaries under an already published version. The publishing script checks the catalog, tag and original manifest before pushing and uses skip-duplicate for packages already uploaded. It compares the contents of any existing version (allowing NuGet's repository signature) and waits up to five minutes for all seven packages to be indexed before creating the GitHub release. If indexing takes longer, rerun the failed publishing job with the original artifacts after indexing completes.

For a corrected package after an immutable version has been published, update the shared suite version and publish all seven packages again. Keep the previous owners/policies available until the new route has been verified, then retire old publisher workflows explicitly.
