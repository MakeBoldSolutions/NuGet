# Changelog

All notable changes to the ApiTestSpark project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [v4.0.0] - 2026-12-12

Adds .NET 11, fixes requests that differed from what the tester showed, and hardens the remote-call proxy. The C# API surface is unchanged; the breaking changes are in default values and proxy behavior.

### Breaking Changes

- **`OpenApiUrl` now defaults to `/openapi/v1.json`**, the URL `app.MapOpenApi()` serves, so the README quickstart works without options. It was `/openapi.json`.
  - **Migration:** if your document is at `/openapi.json` and you relied on the default, set `options.OpenApiUrl = "/openapi.json"`.
- **`RemoteBaseUrl` paths are kept and enforced.** With `https://host/tenant-a`, a call to `/pets` now goes to `https://host/tenant-a/pets`; it used to go to `https://host/pets`. The proxy returns 400 for paths that would leave the base path. Profiles without a path are not affected.
  - **Migration:** if the paths in the remote OpenAPI document already include the base path, remove it from `RemoteBaseUrl`. Code that calls `remote-call` directly must send `path` relative to `RemoteBaseUrl`.
- **Cross-origin remote calls are rejected** with 403 unless the origin is listed in `CorsOrigins`. The harness UI, `curl` and other non-browser clients are not affected. Only applies when `EnableRemoteCallProxy` is on.
  - **Migration:** if a page on another origin, such as a Vite dev server, calls `remote-call`, add that origin to `options.CorsOrigins`.
- **Semver:** MAJOR.

### Added

- **Header parameters** have input fields and are sent.
- **File upload and form bodies** (`multipart/form-data`, `application/x-www-form-urlencoded`) have form fields, including file pickers, in the tester and the doc builders.
- **.NET 11 target**: the package now contains `net10.0` and `net11.0` builds with the same public API. Integration tests run on both.

### Changed

- **Building the repository requires the .NET 11 SDK** (`global.json` 11.0.100). Package consumers on .NET 10 are not affected.
- **SPA build runs once per build**, before any target framework compiles, and the assets are collected afterwards. Previously the SPA was built after the C# compile, so a plain `dotnet build` could embed the previous SPA output.
- **Package size** grew from about 0.5 MB to 1.0 MB because each target framework embeds the SPA.
- **Documentation brought up to date**: the READMEs, the demo site home page, the in-app Help and About pages, and `OPENAPI-DOTNET.md` (.NET 11 GA, Swashbuckle 11).

### Fixed

- **Requests that silently differed from what was shown**: path-level parameters, `$ref` parameters, schemas and request bodies, and undocumented `{placeholders}` now get fields. Required enum and boolean fields start at "select" instead of showing a value that was not sent, and defaults shown for query parameters are sent.
- **`allOf`, array and scalar request bodies** get a scaffold instead of `{}`.
- **64-bit integers** above 9007199254740991 keep their exact value in requests, responses and generated docs (needs Chrome 114, Firefox 135 or Safari 18.4).
- **OpenAPI load errors** name the URL that was tried and the option to set.
- **Malformed `Content-Type` on proxied bodies**: the proxy sent the value twice (`application/json, application/json`), which strict APIs can reject.
- **Request bodies without `Content-Length`** (chunked or HTTP/2) are forwarded instead of being dropped silently.
- **OAuth token endpoint timeout** no longer returns HTTP 500 from `remote-call` and `remote-spec`. It is logged and the call proceeds without a token, like other token failures.
- **`304 Not Modified`** from a remote API is passed through instead of being reported as a rejected redirect.

### Security

- **Remote API cookies are no longer shared**: the proxy kept cookies in one jar for all callers, so one user's remote session could be sent with another user's calls. The proxy now ignores remote cookies.
- **Other websites can no longer trigger remote calls** that use server-held credentials (see Breaking Changes).
- **npm audit**: lockfile-only update of `cross-spawn` (critical) and `minimatch` (low). Both are build and lint tooling; neither ships in the SPA. The critical advisory was failing the audit step in `pack.ps1` and CI.

### Contributors

- Mark Hazleton

## [v3.0.0] - 2026-11-29

### Breaking Changes

- **Harness is now active only in Development by default.** `MapApiTestSpark()` with no `Environments` set previously mounted the SPA, config endpoint and remote-call proxy in every environment, including Production. It now mounts only when `IHostEnvironment.EnvironmentName` is `Development`; in any other environment the routes return 404 and an information message is logged.
  - **Migration:** to keep the harness active outside Development, set `options.Environments = ["Development", "Staging"]` (list the environments you want) or `options.AllowAllEnvironments = true` for every environment. Hosts that relied on the old all-environments default (for example a public demo site) must opt in explicitly.
  - **Semver:** MAJOR.

### Added

- **`ApiTestSparkOptions.AllowAllEnvironments`** — explicit opt-in to enable the harness in every environment; takes precedence over `Environments`.
- **Production startup warning** — a warning is logged when the harness is active in the Production environment.

### Changed

- **Dependencies brought to the latest safe versions** — no known vulnerabilities before or after (`npm audit` and the NuGet vulnerability check report none). Every package moved to its newest release within its current major line; the three major jumps stay out on purpose (TypeScript 7, the .NET 11 line, `Microsoft.OpenApi` 3).
  - npm: `react` / `react-dom` 19.2.7 → 19.3.1, `vite` 8.0.16 → 8.4.0, `eslint` 10.5.0 → 10.16.0, `typescript-eslint` 8.61.1 → 8.74.0, `@tanstack/react-query` 5.101.0 → 5.108.4, `zustand` 5.0.14 → 5.1.0, `react-router-dom` 7.18.2 → 7.18.7, `tailwindcss` / `@tailwindcss/postcss` 4.3.3 → 4.3.5, `@vitejs/plugin-react` 6.0.2 → 6.3.0, plus the Application Insights, `@types/*`, `postcss`, `autoprefixer`, `globals`, `uuid`, `rimraf` and `eslint-plugin-react-refresh` packages. `typescript` stays on 6.0.x.
  - NuGet: `Microsoft.AspNetCore.OpenApi` and `Microsoft.AspNetCore.Mvc.Testing` 10.0.12 → 10.0.15, `Microsoft.OpenApi` 2.12.2 → 2.13.1, `Microsoft.SourceLink.GitHub` 10.0.401 → 10.0.404, `MSTest.*` 4.4.1 → 4.5.3, `Microsoft.NET.Test.Sdk` 18.10.1 → 18.12.0.
  - Embedded SPA size: JS and CSS grew about 4.8% raw (548,904 → 575,551 bytes; 169,427 → 177,397 gzipped), all in the `vendor-react` chunk, from `react-dom` 19.3.
  - No public API changes.

### Fixed

- **Harness routes hidden from the host's OpenAPI document** — the config, remote-spec and remote-call routes are excluded from API description, so a host's `/openapi/v1.json` no longer lists `/api-test-spark` paths in any environment.

### Security

- **Log forging in SPA fallback debug log** — CR/LF characters are stripped from the request path before it is written to the verbose log (CodeQL `cs/log-forging`).
- **CI workflow token scope** — `ci.yml` now declares `permissions: contents: read` (CodeQL `actions/missing-workflow-permissions`).
- **Pinned release action** — `softprops/action-gh-release` in `publish-nuget.yml` is pinned to a commit SHA instead of the `v2` tag (CodeQL `actions/unpinned-tag`).

## [v2.1.0] - 2026-09-23

Package and security maintenance release. No public API changes to the `ApiTestSpark` package; `PublicAPI.Unshipped.txt` is empty.

### Fixed

- **Library build broken by NuGet audit** — bumped `Microsoft.SourceLink.GitHub` from `10.0.301` to `10.0.401`. The transitive `Microsoft.Build.Tasks.Git` 10.0.301 is affected by CVE-2026-62900 ([GHSA-23fw-v26w-5fgq](https://github.com/advisories/GHSA-23fw-v26w-5fgq)), which failed `dotnet build ApiTestSpark` with `NU1902` under `TreatWarningsAsErrors`. Build-time only; no change to the shipped package contents.
- **npm audit alerts blocking CI** — lockfile-only updates (`npm audit fix`, `autoprefixer` 10.5.0 → 10.6.1 within its existing range) resolve Dependabot alerts #11, #13 and #14: `browserslist` 4.28.x → 4.29.0 (high, GHSA-73wf-gq98-2v4g / GHSA-c83g-rgw3-j3cx), `baseline-browser-mapping` → 2.11.25, `@humanfs/node` → 0.16.8. The high-severity `browserslist` advisory was failing the CI `npm audit --audit-level=high` step on every run. All affected packages are build/lint tooling; none ship in the SPA bundle.
- **Nullable object properties from OAS 3.1 documents** — `openApiParser` now sets `nullable` when a schema is wrapped in `oneOf`/`anyOf` with a `{ type: 'null' }` branch (the .NET 10 shape for nullable references, e.g. SampleApi `Customer.address`), so the schema table shows the "nullable" tag for them.
- **SPA parser reads OAS 3.1 `examples`** — `openApiParser` now falls back to `examples[0]` when a schema has no singular `example`, so request-body scaffolds keep their example values for OAS 3.1 documents (including SampleApi after the change below).

### Changed

- **`pack.ps1` audit gate** — now fails on high-severity `npm audit` findings (previously warned), matching `ci.yml` and `publish-nuget.yml`. `-SkipAudit` still bypasses it.
- **CodeQL code scanning** — new `.github/workflows/codeql.yml` analyzes C#, JavaScript/TypeScript and GitHub Actions workflows (`security-and-quality` queries, build-mode none) on PRs and pushes to `main` and weekly.
- **SampleApi OpenAPI packages** — `Microsoft.AspNetCore.OpenApi` `10.0.10` → `10.0.12` and `Microsoft.OpenApi` `2.11.0` → `2.12.2`. Schema transformers migrated from the obsolete `OpenApiSchema.Example` to `Examples`. `Microsoft.OpenApi` stays on 2.x: 3.x still breaks the .NET 10 XML-comment source generator (`CS0200`), and `Microsoft.AspNetCore.OpenApi` 10.0.11+ now declares `< 3.0.0` ([dotnet/aspnetcore#64317](https://github.com/dotnet/aspnetcore/issues/64317)).
- **Test dependencies** — `Microsoft.AspNetCore.Mvc.Testing` 10.0.10 → 10.0.12, `Microsoft.NET.Test.Sdk` 18.8.1 → 18.10.1, `MSTest.TestAdapter` / `MSTest.TestFramework` 4.3.3 → 4.4.1.
- **`OPENAPI-DOTNET.md`** — September 2026 revision: .NET 10 → 10.0.12, .NET 11 → rc.1, the v3 incompatibility and upstream dependency cap documented, and corrections to the .NET 10 output description (it emits OAS 3.1 with `type`-array / `oneOf` nullables, not OAS 3.0 with `nullable: true`).
- **SampleApi build warnings eliminated** — deprecated `.WithOpenApi(op => ...)` parameter-description calls (`ASPDEPR002`) in the Customer, Product and Order endpoints replaced with `[Description]` attributes on the handler parameters, which also removes the related `CS8602` warnings. All three .NET projects build with 0 warnings.

### Contributors

- Mark Hazleton

## [v2.0.1] - 2026-08-10

### Fixed

- **Double slash in constructed request URLs** — added a `joinUrl(base, path)` helper (`src/utils/urlUtils.ts`) and replaced ad-hoc `` `${baseUrl}${path}` `` string concatenation with it in the request pipeline (`ApiClient.request`, `createRestCaller`) and the API Doc Builder capture forms. A base URL configured with a trailing slash combined with an endpoint path starting with a leading slash — a common shape from OpenAPI-imported paths — previously produced a doubled `//` in the request URL.

### Contributors

- Mark Hazleton

## [v2.0.0] - 2026-07-16

### Added

- **OAuth Token Configuration (browser-side)** — configure OAuth2 `client_credentials` or `password` grant token acquisition per Environment on the Config screen. Tokens are acquired via the shared request pipeline (never a raw `fetch`), cached per Environment, and secrets/passwords are redacted before they reach the debug panel or telemetry. Remote API profiles can opt in to using the environment's OAuth token instead of a static Bearer token (`remoteUseOAuthToken`); `EndpointTester` blocks the request rather than silently falling back to a static token if no valid token can be acquired.
- **OAuth Token Configuration (server-side)** — new `RemoteApiProfile.OAuth` (`RemoteApiProfileOAuth`: `TokenEndpointUrl`, `ClientId`, `ClientSecret`) lets a remote API profile use an OAuth2 `client_credentials` bearer token acquired and cached entirely on the server. The token is injected into the remote spec proxy and, when `EnableRemoteCallProxy` is enabled, into proxied endpoint calls. The client secret and acquired token are never returned to the browser — `/api-test-spark/config` exposes only `remoteOAuthConfigured: true/false`, and the Config screen shows a read-only "configured on server" indicator for these profiles.

### Migration Notes

- No breaking changes to existing configuration — this is an additive release. Existing `RemoteOpenApiBearerToken`/`RemoteOpenApiApiKeyValue` profiles are unaffected.
- To configure browser-side OAuth: open the Config screen, select an Environment, enter a token endpoint URL and client credentials, then check "Use environment OAuth token" on any Remote API profile that needs it.
- To configure server-side OAuth: set `options.RemoteApiProfiles[].OAuth = new RemoteApiProfileOAuth { TokenEndpointUrl = ..., ClientId = ..., ClientSecret = ... }` in `Program.cs`. Requires `EnableRemoteCallProxy = true` for the profile's proxied endpoint calls to carry the token.

### Contributors

- Mark Hazleton

## [v1.8.0] - 2026-06-21

### Added

- **Optional harness auth gate** — new `RequireAuthenticatedUser` option on `ApiTestSparkOptions`. When enabled, all routes under `/api-test-spark` require an authenticated user, including SPA assets, `/api-test-spark/config`, `/api-test-spark/remote-spec`, and `/api-test-spark/remote-call`.
- **Server-side proxy correlation tokens** — proxied remote calls now resolve `{request-guid}` and `{session-guid}` tokens in `RemoteDefaultHeaders` on the server before forwarding requests.

### Changed

- **Fail-fast CI frontend gate** — GitHub workflows now run `npm run verify` (lint + typecheck + build) before .NET build/test and publish steps.
- **Config endpoint CORS cache safety** — responses that emit `Access-Control-Allow-Origin` now also emit `Vary: Origin`.

### Fixed

- **Remote spec proxy resource management** — `HttpResponseMessage` is now properly disposed after proxy reads; `ConfigureAwait(false)` added throughout; response body is buffered via `ArrayPool` for efficient memory use.
- **Endpoint list sticky header overlap** — the first namespace group header no longer visually overlaps the first endpoint item in the list (`sticky top-9` corrected to `sticky top-0`).
- **Rendering cleanup** — minor UI rendering fixes across the host API explorer.

### Migration Notes

- To enforce auth on the embedded harness in any environment, set `options.RequireAuthenticatedUser = true` in your `MapApiTestSpark(...)` configuration.
- If your server-proxied remote profiles use correlation headers, you can now safely use `{request-guid}` and `{session-guid}` in `RemoteDefaultHeaders` and expect per-request server-side expansion.

### Contributors

- Mark Hazleton

## [v1.7.0] - 2026-06-21

### Added

- **Server-side remote call proxy** — new `EnableRemoteCallProxy` option routes endpoint calls for server-configured remote API profiles through `GET /api-test-spark/remote-call`, avoiding browser CORS requirements while keeping server-held credentials out of the browser.
- **Expanded identity-aware config payload** — `/api-test-spark/config` now returns resolved `userName`, `userEmail`, and `userId` values, and configured host/remote headers can expand `{user-name}`, `{user-email}`, and `{user-id}` tokens.

### Changed

- **Remote profile management model** — Program.cs server profiles now remain authoritative, while browser customization creates distinct local copies instead of overriding the proxied server entry.
- **Frontend bootstrap and build hygiene** — host runtime config is separated from remote-profile hydration, and Vite now suppresses the known Application Insights pure-annotation warning so release builds stay actionable.

### Fixed

- **Remote explorer CORS regression** — stale browser profiles can no longer shadow server-configured profiles and force browser-direct OpenAPI fetches that bypass the proxy.
- **Required path parameter validation** — host and remote endpoint testers now block requests with missing required path parameters and surface inline validation before sending malformed URLs.

### Breaking Changes

None. This release is backwards-compatible and the new remote call proxy is opt-in.

### Contributors

- Mark Hazleton

## [v1.6.0] - 2026-06-20

### Added

- **User-name token expansion** — profiles and request templates now expand `{userName}` tokens at request time, enabling personalized header and body content for multi-user environments.
- **SampleApi publish package** — added a dedicated SampleApi publish output package for simplified deployment workflows.

### Fixed

- **CSP logo rendering** — resolved Content Security Policy violations preventing inline logo rendering in the harness UI.
- **Base-path build-info fetches** — fixed fetch requests for build metadata when the app is deployed at a non-root base path (e.g., `/api-test-spark/`).

### Changed

- **Package reference updates** — upgraded Microsoft.AspNetCore.OpenApi and Microsoft.OpenApi to the latest stable versions for improved OpenAPI v3 compatibility and maintenance.
- **Make Bold branding metadata** — aligned branding icons and metadata across all delivered assets for consistent product identity.

### Breaking Changes

None. This is a fully backwards-compatible patch release.

### Contributors

- Mark Hazleton

## [v1.5.0] - 2026-06-12

### Changed

- **Make Bold Solutions brand alignment** — refreshed the embedded React UI with the Make Bold Spark product family, Make Bold Solutions ownership, brand colors, Inter Tight typography, updated header/home/footer treatments, and consistent red/black/gray accent states across the app.
- **Favicon and visual assets** — generated a multi-size `favicon.ico`, refreshed PNG favicons, added local Make Bold Solutions logo/font assets to the SPA build, and regenerated the NuGet package icon from the brand asset.
- **NuGet package identity** — updated NuGet authors, company, copyright, title, description, tags, repository casing, package README, root README, packaging walkthrough, and license attribution to consistently present API Test Spark as a Make Bold Spark product owned and managed by Make Bold Solutions.

### Breaking Changes

None. This release does not change the public .NET API surface or runtime configuration model.

### Contributors

- Mark Hazleton

## [v1.4.0] - 2026-06-09

### Added

- **Remote API Profiles** — the remote API experience now supports a collection of named profiles instead of one global remote target. Each profile has a stable id, name, description, base URL, OpenAPI URL, credentials, and profile-scoped headers.
- **Program.cs multi-profile defaults** — host apps can seed multiple remote APIs with `RemoteApiProfiles`. The legacy single-remote options remain supported and seed one compatibility profile when no profile collection is configured.
- **Browser profile management** — the Config page can add, edit, delete, hide, reset, and persist browser-managed remote API profiles. New browser profiles receive GUID ids, and duplicate visible names are blocked with a clear validation alert before save.
- **Profile-specific explorer and documentation routes** — the home screen, Remote API Explorer, and Remote API Doc Builder now render one entry per visible profile using each profile's name and description.
- **Server-profile-only remote spec proxy** — `GET /api-test-spark/remote-spec?profileId=...` resolves only server-provided profile ids. Browser-created profiles fetch OpenAPI documents directly from the browser, preventing browser-submitted URLs from driving server-side fetches.
- **Credential redaction for server profiles** — server-provided API key values and bearer tokens are no longer serialized in `/api-test-spark/config`; configured flags tell the browser that credentials exist without exposing values.

### Changed

- **Remote configuration persistence** — existing single-remote browser configuration migrates into one GUID-backed profile where feasible, while hidden server profile ids and browser overrides preserve the prior reload-surviving behavior.
- **SampleApi demo content** — the demo app now documents the remote profile model, server-default personalization, duplicate-name validation, and profile-specific API/documentation sections.

### Breaking Changes

None. The new `RemoteApiProfiles` collection and `RemoteApiProfile` model are additive. Existing `RemoteBaseUrl`, `RemoteOpenApiUrl`, `RemoteOpenApiApiKeyHeader`, `RemoteOpenApiApiKeyValue`, `RemoteOpenApiBearerToken`, and `RemoteDefaultHeaders` options remain supported for this release.

### Contributors

- Mark Hazleton

## [v1.3.0] - 2026-06-06

### Added

- **Remote API Explorer** — a new screen (`/remote-api`) that loads, browses, and tests endpoints from a remote OpenAPI JSON document. The remote URL, API key, and Bearer token are configured via `MapApiTestSpark()` in `Program.cs` and are editable on the Config page.
- **Remote spec proxy** — `GET /api-test-spark/remote-spec` is a new .NET endpoint that fetches the remote OpenAPI document server-side. API key and Bearer token are injected at the proxy level; credentials never appear in the browser network tab or DevTools.
- **SSRF guard** — the proxy validates that `RemoteOpenApiUrl` uses `http://` or `https://` and rejects all other schemes (`file://`, `ldap://`, etc.) with a `400` response.
- **`ApiTestSparkOptions` additions** — four new properties: `RemoteBaseUrl`, `RemoteOpenApiUrl`, `RemoteOpenApiApiKeyHeader`, `RemoteOpenApiApiKeyValue`, `RemoteOpenApiBearerToken`, and `RemoteDefaultHeaders` (dictionary of headers injected into every browser-side request to the remote API).
- **Remote API Doc Builder** — captures live remote endpoint calls and exports markdown documentation, mirroring the host API Doc Builder.
- **Config page — Remote API section** — dedicated configuration panel for all remote API settings; credential fields are masked (password inputs) by default.
- **Header token expansion** — header values support `{session-guid}` (one UUID per page load) and `{request-guid}` (fresh UUID per call), expanded at request-send time. Works for both default headers and per-request extra headers.
- **Harness version and build date** — `GET /api-test-spark/config` now includes `harnessVersion` (NuGet package version) and `harnessBuiltAt` (ISO-8601 assembly build timestamp); displayed on the About page.
- **`useRemoteConfigStore`** — new dedicated Zustand persist store (key `api-test-spark-remote-config`) holding all remote API configuration. Reads live in `useHostApi` so Config page saves take effect immediately without page reload.
- **CSP auto-extension** — `RemoteBaseUrl` is automatically added to `Content-Security-Policy connect-src`, allowing direct browser-to-remote-API calls without modifying the remote server.

### Changed

- **About page** — Version and Build Date now sourced from the `harnessConfig` store (populated from the config endpoint) instead of a separate `build-info.json` fetch that fails in NuGet embedded mode.
- **Config page HeadersEditor** — typing a header key no longer loses focus on each keystroke (isolated via uncontrolled `KeyInput` sub-component that commits on blur). Newly saved headers are sent in the next request without a page reload.
- **Constitution v1.1.2** — `useRemoteConfigStore` added to the §V canonical store registry; ratification history and sync impact report updated.

### Architectural Decisions

- **ADR-008**: Server-side proxy for remote OpenAPI spec fetch — credentials off browser, SSRF guard, `useRemoteConfigStore` for live remote config reads

### Contributors

- Mark Hazleton

## [v1.2.0] - 2026-06-02

### Added

- **Editable depth-1 nested objects** — primitive fields inside nested response objects render as collapsible editable sub-forms (collapsed by default); edited values are merged back into the "Copy as JSON" output with correct type coercion. Arrays of objects inside nested objects render as read-only sortable tables; flat primitive arrays render as read-only JSON blocks.
- **Copy as cURL in response panel** — a "Copy as cURL" button appears in the response panel after each successful API call, generating the same cURL format already available on the request side. Captured at `onSuccess` time (not fire time) to guarantee the command always corresponds to the response shown.
- **Pretty / minified JSON toggle** — raw JSON display contexts now offer a toggle between 2-space-indented (pretty) and single-line (minified) views. The active view is reflected when copying JSON. Toggle is absent on sortable table views.
- **Session-persistent toggle preference** — the pretty/minified preference persists across all API calls within the same browser session via `useHarnessConfigStore`; resets to pretty-print on page reload.
- **JSONPath field tooltips** — every field in the response form displays its dot-notation JSONPath address (`$.field`, `$.parent.field`, `$[*].col`) as a hover/focus tooltip. Clicking the label copies the path to the clipboard.
- **2-row table truncation** — sortable tables (top-level and nested arrays of objects) show only the first 2 rows by default. A "Show all N items" control reveals the rest inline; "Show less" collapses back. Expanded state resets with each new API call.
- **`buildCurl` shared utility** — extracted from `DebugPanel.tsx` into `src/utils/curlBuilder.ts`; re-exported from `src/utils/index.ts`. Both `DebugPanel.tsx` and `EndpointTester.tsx` now share one authoritative cURL format.

### Architectural Decisions

- **ADR-005**: Session-only UI preference stored in `useHarnessConfigStore` — no new store, no `persist` middleware
- **ADR-006**: `buildCurl` extracted to `src/utils/curlBuilder.ts` — single authoritative cURL format for request and response panels
- **ADR-007**: Native `<details>`/`<summary>` for collapsible nested object sections — zero JS, browser-native, matches existing `LazyDetails` pattern

### Contributors

- Mark Hazleton

## [v1.1.0] - 2026-05-31

### Added

- **`EnableDemoIntegrations` option** — new `bool` property on `ApiTestSparkOptions` (default `true`). Set to `false` to hide the built-in JokeAPI and JSONPlaceholder demo screens from the home page and disable their routes entirely, leaving only the Host API Explorer and API Doc Builder. Ideal for production or team installs where the sample integrations add noise.

### Changed

- **`ErrorCategory` type expanded** — added `'React'` variant to the `ErrorCategory` union (`'Network' | 'API' | 'Configuration' | 'React' | 'Unknown'`). `'React'` is the correct category for unhandled render errors caught by `ErrorBoundary`.
- **`ErrorRecord.category` and `ErrorResponse.category`** — both fields now typed as `ErrorCategory` (was loosely typed as `string`). Eliminates an unsafe `as` cast in `debugStore.addError`.
- **`ErrorBoundary` observability** — `componentDidCatch` now uses `category: 'React'` (was `'Unknown'`) and routes exclusively through `useDebugStore.addError()`. The redundant direct `trackException()` call (which bypassed the debug panel) has been removed. `addError` already auto-forwards to App Insights via `trackCategorizedError`.
- **Constitution v1.1.1** — three clarifications applied via full-repo review: §IV recognises `createRestCaller` as a second valid client pattern; §V adds `useHarnessConfigStore` to the canonical store registry (non-persisted); §VI expands `ErrorCategory` union definition and documents the App Insights integration relationship.

### Contributors

- Mark Hazleton

## [v1.0.2] - 2026-05-30

### Fixed

- **CSP blocking harness in Development** — the `Content-Security-Policy` header on the SPA fallback `index.html` response now adds `ws://localhost:* ws://127.0.0.1:* http://localhost:* http://127.0.0.1:*` to `connect-src` when the host app is running in the `Development` environment. This allows ASP.NET Core Browser Link and hot-reload WebSocket connections to succeed without being blocked. In non-Development environments the CSP is unchanged. The blank/empty harness page seen after upgrading to v1.0.1 in a Development project was caused by this CSP violation.

### Contributors

- Mark Hazleton

## [v1.0.1] - 2026-05-30

### Added

- **API Doc Builder** (`/api-docs`): new screen that lets developers select endpoints, capture live curl commands and real HTTP responses, annotate sections with prose notes, then generate complete markdown documentation targeted at front-end developer agents — includes table of contents, parameters table, request body schema table, response codes table, and fenced curl + JSON response blocks
- **OpenAPI metadata renderer**: full markdown renderer (`renderMarkdown.tsx`) supporting `**bold**`, `*italic*`, `` `code` ``, `## headings`, `- bullet lists`, `1. numbered lists`, ` ```fenced code blocks``` `, and `| markdown tables |`
- **operationId chip**: copyable `operationId` button shown in the endpoint tester header — useful for SDK codegen and cross-referencing API docs
- **Response codes panel**: all documented status codes shown as coloured badges (green 2xx, yellow 4xx, red 5xx); click a badge to expand the inline response schema
- **Schema constraints in UI**: `default`, `nullable`, `minimum`/`maximum`, `minLength`/`maxLength` from OpenAPI schema now shown in property tables and property chips; scaffold pre-fills `default` values
- **API info header**: `info.contact.email` (mailto link) and `info.license` (name + URL) now rendered in the HostApiScreen header
- **Accordion default-collapsed**: endpoint list starts collapsed when 3+ namespaces are present; "expand all / collapse all" buttons appear in the search bar
- **Relational seed data** in SampleApi: `Customer` gains `Address` (street/city/state/postal/country) and `Company` fields; `Product` gains `Category`, `Description`, `StockQuantity`; `OrderCache` seeded with 7 orders across all 5 customers covering every `OrderStatus` value
- **New SampleApi endpoints**: `GET /products/categories`, `GET /products/category/{cat}`, `GET /orders/status/{status}`
- **Tag-based accordion grouping**: SampleApi endpoint tags changed to `"Products: Catalog"`, `"Customers: Accounts"`, `"Orders: Lifecycle"` — feeds the `splitTag()` accordion logic for clean three-level grouping
- **NuGet badges**: `[![NuGet](...)]` version and download count badges added to root `README.md` and `ApiTestSpark/README.md`

### Changed

- **EndpointTester description rendering** now uses the shared `renderMarkdown` utility — fenced code blocks, markdown tables, and italic text in OpenAPI descriptions render correctly instead of as raw text
- **`buildJsonScaffold`**: priority order changed to `example → default → enum[0] → type placeholder`; nested objects and arrays now recursively scaffolded; nullable strings scaffold as `null` instead of `""`
- **`openApiParser`**: `default` and `nullable` extracted from schemas; `operationId` and `requestBodyDescription` parsed from operations; `info.license` and `contact.email` extracted by `parseApiInfo()`; `null` type in arrays normalised with `nullable: true` flag
- **HostApiScreen empty state**: shows full markdown-rendered API `info.description` when no endpoint is selected
- **`harnessConfigStore`**: gains `apiInfo` field populated from the OpenAPI `info` block after fetch

### Fixed

- **`Microsoft.OpenApi` version**: upgraded from `2.0.0` to `2.7.6` (latest non-deprecated 2.x; `3.x` breaks the `Microsoft.AspNetCore.OpenApi` 10.0.8 source generator)
- **`Microsoft.SourceLink.GitHub`**: updated to `10.0.300`

### Contributors

- Mark Hazleton

## [v1.0.0] - 2026-05-30

### Added

- **Portable NuGet Harness**: `MapApiTestSpark()` extension on `WebApplication` — single-call registration embeds the React SPA into any .NET Minimal API project at `/api-test-spark/`
- **Config endpoint**: `GET /api-test-spark/config` bridges host .NET options to the SPA (OpenAPI URL, auth scheme, default headers, base URL)
- **OpenAPI v3 autodiscovery**: SPA fetches the host app's OpenAPI document on startup and renders discovered endpoints grouped by tag with operation summaries
- **`ApiTestSparkOptions`**: `OpenApiUrl`, `AuthScheme`, `DefaultHeaders`, `Environments`, `EnableVerboseLogging`, `CorsOrigins`
- **Environment gating**: restrict harness to specific environments (e.g., `Development` only)
- **Built-in CORS support**: no host `AddCors()` required — controlled via `CorsOrigins` option
- **Content-Security-Policy** headers on SPA fallback responses (includes App Insights `connect-src`)
- **`EnableVerboseLogging`** option for per-asset debug output via `ILogger`
- **MSBuild targets**: `BuildReactSpa` (auto-build before `dotnet build`), `ValidateSpaAssets` (guard `dotnet pack` against empty `build/`)
- **Dual-build strategy**: `VITE_BASE_PATH` env var produces standalone (`/`) and NuGet (`/api-test-spark/`) builds from one source
- **Smart response rendering**: array → sortable table, object → editable form, other → raw pre block
- **`$ref` resolution**: full dereferencing including .NET 10 nullable wrapper (`oneOf: [null, $ref]`)
- **Integration tests**: `ApiTestSpark.Tests` with MSTest + `WebApplicationFactory` covering 200/404/SPA-fallback/config-shape/embedded-resource-prefix
- `Microsoft.SourceLink.GitHub` integration — consumers can step through source in debugger
- `.snupkg` symbol package published alongside the main package
- Azure Application Insights integration via `@microsoft/applicationinsights-react-js`
- Route-level lazy loading for all screens
- Sample integrations: JokeAPI v2, JSONPlaceholder

### Architectural Decisions

- **ADR-001**: Embedded Resource SPA serving via `EmbeddedFileProvider`
- **ADR-002**: Dual-build strategy via `VITE_BASE_PATH` environment variable
- **ADR-003**: Config endpoint as Minimal API `MapGet`
- **ADR-004**: Lightweight bespoke OpenAPI v3 parser (no third-party dependency)

### Internal

- Initial project configuration: React 19, Vite 8, TypeScript 6, Zustand 5, TanStack Query 5, Tailwind CSS 4 (2026-05-18)
- API layer refactor: `createRestCaller` factory replaces `ApiClient` subclass pattern (2026-05-18)
- Section config engine: single source of truth for all API metadata (2026-05-18)
- Performance: route-level lazy loading; build tools moved to devDependencies (2026-05-18)
- Config co-located with each section screen; Configuration nav link removed (2026-05-27)
- First NuGet package implementation as `WebSpark.ApiTestHarness`; upgraded to .NET 10; xUnit → MSTest (2026-05-29)
- Renamed from `WebSpark.ApiTestHarness` / `MapApiTestHarness` / `/api-test-harness/` to `ApiTestSpark` / `MapApiTestSpark` / `/api-test-spark/` (2026-05-30)
- OpenAPI decorator enrichment, smart response rendering, SampleApi vertical slices (2026-05-30)

### Contributors

- Mark Hazleton

[Unreleased]: https://github.com/MarkHazleton/ApiTestSpark/compare/v3.0.0...HEAD
[v4.0.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v3.0.0...v4.0.0
[v3.0.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v2.1.0...v3.0.0
[v2.1.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v2.0.1...v2.1.0
[v2.0.1]: https://github.com/MarkHazleton/ApiTestSpark/compare/v2.0.0...v2.0.1
[v2.0.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.8.0...v2.0.0
[v1.8.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.7.0...v1.8.0
[v1.7.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.6.0...v1.7.0
[v1.6.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.5.0...v1.6.0
[v1.5.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.4.0...v1.5.0
[v1.4.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.3.0...v1.4.0
[v1.3.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.2.0...v1.3.0
[v1.2.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.1.0...v1.2.0
[v1.1.0]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.0.2...v1.1.0
[v1.0.2]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.0.1...v1.0.2
[v1.0.1]: https://github.com/MarkHazleton/ApiTestSpark/compare/v1.0.0...v1.0.1
[v1.0.0]: https://github.com/MarkHazleton/ApiTestSpark/releases/tag/v1.0.0
