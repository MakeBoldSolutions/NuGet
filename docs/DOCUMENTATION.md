# Unified package documentation

The canonical documentation site is **https://nuget.makeboldspark.com**. All eleven package guides, migration notes, searchable API references and licenses belong to this repository. Demonstrations remain at https://demo.makeboldspark.com.

## Build locally

Install PowerShell 7, Node.js 24 and the .NET 10 and 11 SDKs/runtimes, then run:

    ./eng/build-docs.ps1

Use -SkipInstall after dependencies are installed. Serve artifacts/docs-site with any local static HTTP server. The build has no dependency on the original package repositories, DemoSite, IIS or account credentials.

The build compiles and runs examples in eng/DocsApi/Examples.cs using synthetic HTTP handlers and local services. It loads all eleven assemblies and their XML comments to generate namespace/type/member references, then builds the Eleventy site, API-aware search index, sitemap and compatibility pages. Every internal link and anchor is checked. Output and verification evidence stay under the ignored artifacts directory.

## Edit content

- Package overview pages come from the eleven source READMEs.
- Guides, layouts, navigation, search and styles live in docs/site.
- Snippets marked with snippet comments are extracted from compiled C# regions.
- eng/packages.json owns package descriptions, slugs and demo destinations.
- Root migration, release, verification and publishing guides are included automatically.
- Original licenses and third-party notices are preserved on the credits page.

The generated API reference covers exported types and declared public members, including constructors, properties, methods, events and fields. Inherited members remain on their declaring type. It is generated from the currently supported suite targets, .NET 11 for the nine multi-targeted packages and .NET 10 for Bootswatch and TailwindThemes.

## Hosting and releases

GitHub Pages uses the documentation.yml workflow and custom domain nuget.makeboldspark.com. Main updates build and verify documentation; deployment requires the shared SuiteVersion to match the latest published GitHub release. Pull requests build and verify without deploying. Future successful package publications dispatch the documentation workflow.

Documentation corrections may deploy without changing package versions. Published NuGet payloads and release tags remain immutable; new README links appear in future package releases.

## Legacy documentation

docs/documentation-sources.json records the original repositories, commits, file hashes, preserved snapshots and new guide destinations. Selected original HTTP and task guides remain in docs/history as provenance, separate from current installation instructions.

The former HTTP documentation hostname redirects to /packages/http-client/ while keeping guide paths and query strings. DemoSite's /tasks/docs routes redirect to /packages/task-list-processor/. docs/site/legacy-routes.json maps old task paths to current guides, including links with or without .md extensions and original capitalization. Compatibility pages have canonical destinations and are excluded from search and sitemaps.

Only the unified workflow should publish package documentation after cutover. The old HTTP documentation workflow must remain disabled once the redirects are verified. Keep the old hostname's Cloudflare DNS record proxied so redirects continue even after the old repository is archived.
