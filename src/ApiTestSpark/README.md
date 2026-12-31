# ApiTestSpark

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Explore and test OpenAPI endpoints and remote REST APIs in an embedded ASP.NET Core workbench.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/ApiTestSpark.svg)](https://www.nuget.org/packages/ApiTestSpark/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/ApiTestSpark/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/api-test-spark/) | [API reference](https://nuget.makeboldspark.com/api/api-test-spark/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/api-test-spark/host-api)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/ApiTestSpark) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.8.1**. Install only the packages your application needs.
<!-- package-branding:end -->

**ApiTestSpark** is an API testing workbench for ASP.NET Core.

Embed the branded React SPA into any **.NET 10 or .NET 11 Minimal API** with a single method call.
Autodiscovers your OpenAPI v3 endpoints and renders a full-featured interactive test harness at `/api-test-spark/`.

## Install

```bash
dotnet add package ApiTestSpark --version 5.8.1
```

## Quickstart

```csharp
using ApiTestSpark;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();

var app = builder.Build();
app.MapOpenApi();          // /openapi/v1.json
app.MapApiTestSpark();     // /api-test-spark/

app.Run();
```

Navigate to `https://localhost:{port}/api-test-spark/` — the harness autodiscovers all your endpoints.

---

## Workbench capabilities inherited from 4.0

- **Breaking: new `OpenApiUrl` default** — now `/openapi/v1.json`, the URL `app.MapOpenApi()` serves. If your document is at `/openapi.json` and you relied on the default, set it explicitly.
- **Breaking: `RemoteBaseUrl` paths are kept and enforced** — with `https://host/tenant-a`, a call to `/pets` goes to `https://host/tenant-a/pets`. If the paths in the remote OpenAPI document already include the base path, remove it from `RemoteBaseUrl`.
- **Breaking: cross-origin remote calls get 403** unless the origin is in `CorsOrigins`. The harness UI and non-browser clients are not affected.
- **.NET 11** — the package contains `net10.0` and `net11.0` builds with the same API.
- **More request types** — header parameters, file uploads, form bodies, `allOf` and array bodies, and exact 64-bit integers.
- **Proxy fixes** — remote cookies are no longer shared between callers, and request bodies without `Content-Length` are forwarded.

See the [changelog](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/history/ApiTestSpark-CHANGELOG.md) for migration steps and full details.

---

## Configuration

All options are optional. Pass an `Action<ApiTestSparkOptions>` to configure:

```csharp
app.MapApiTestSpark(options =>
{
    options.OpenApiUrl             = "/openapi/v1.json";        // default; set it if yours differs
    options.AuthScheme             = "Bearer";                  // pre-populates auth field
    options.DefaultHeaders["X-Tenant-Id"] = "acme";            // injected into every SPA request
    options.Environments           = ["Development", "Staging"]; // empty = Development only
    options.EnableDemoIntegrations = false;                     // hide JokeAPI + JSONPlaceholder
});
```

### Options reference

| Property | Default | Description |
|---|---|---|
| `OpenApiUrl` | `"/openapi/v1.json"` | URL of your OpenAPI v3 JSON document. `null` disables autodiscovery. |
| `AuthScheme` | `null` | `"Bearer"`, `"ApiKey"`, or `"Basic"` — metadata only, never a token value. |
| `DefaultHeaders` | `{}` | Headers injected into every host API SPA request. Must not contain credentials — values are served publicly via the config endpoint. Supports identity tokens below. |
| `Environments` | `[]` (Development only) | Environment names where the harness is active. Empty = Development only. Example: `["Development", "Staging"]` keeps it off production. Ignored when `AllowAllEnvironments` is `true`. |
| `AllowAllEnvironments` | `false` | Enable the harness in every environment, including Production. Logs a startup warning when active in Production. |
| `CorsOrigins` | `[]` (same-origin) | Extra origins allowed to call the config endpoint and the remote-call proxy (other cross-origin remote calls get 403). Use when the Vite dev server and .NET API run on different ports. |
| `EnableVerboseLogging` | `false` | Emits `ILogger.LogDebug` for every asset served and SPA fallback. Alternatively set `Logging:LogLevel:ApiTestSpark=Debug` in appsettings. |
| `EnableDemoIntegrations` | `true` | When `false`, hides the built-in JokeAPI and JSONPlaceholder demo screens from the home page and disables their routes. Set to `false` to present a clean harness showing only your host API and API Doc Builder. |
| `RequireAuthenticatedUser` | `false` | When `true`, all harness routes under `/api-test-spark` require an authenticated user (SPA assets + config + remote proxy endpoints). |
| `RemoteApiProfiles` | `[]` | List of named remote APIs. Each profile has `Id`, `Name`, `Description`, `RemoteBaseUrl`, `RemoteOpenApiUrl`, credentials, default headers, and an optional `OAuth` (see below) for server-acquired bearer tokens. |
| `EnableRemoteCallProxy` | `false` | Routes endpoint calls for server-configured remote profiles through the host API, avoiding browser CORS requirements. See the security note below. |
| `RemoteBaseUrl` | `null` | Legacy single-remote base URL. Used as one compatibility profile when `RemoteApiProfiles` is empty. |
| `RemoteOpenApiUrl` | `null` | Legacy single-remote OpenAPI URL. Used as one compatibility profile when `RemoteApiProfiles` is empty. |
| `RemoteOpenApiApiKeyHeader` | `null` | Legacy header name for the remote API key. |
| `RemoteOpenApiApiKeyValue` | `null` | Legacy API key value. Used server-side only and redacted from config. |
| `RemoteOpenApiBearerToken` | `null` | Legacy bearer token. Used server-side only and redacted from config. |
| `RemoteDefaultHeaders` | `{}` | Legacy remote headers. Included in browser-side remote requests and, when `EnableRemoteCallProxy = true`, resolved server-side before proxy forwarding. Supports identity tokens below plus `{session-guid}` and `{request-guid}` for proxied calls. |

### Identity header tokens

Use these tokens only in explicitly configured request headers. They are resolved when
`/api-test-spark/config` is requested and may expose identity data to downstream APIs.
Unauthenticated or unresolved values become an empty string.

| Token | Resolution order |
|---|---|
| `{user-name}` | `Identity.Name` → `name` → `preferred_username` |
| `{user-email}` | `ClaimTypes.Email` → `email` → `preferred_username` |
| `{user-id}` | `ClaimTypes.NameIdentifier` → `sub` → `oid` |

For server-proxied remote calls (`EnableRemoteCallProxy = true`), `RemoteDefaultHeaders`
also supports `{request-guid}` and `{session-guid}`. The server resolves these values
per request before forwarding to the remote API.

`preferred_username` is used as an email fallback only when the identity provider
guarantees that it contains an email address or UPN.

### Server-side remote call proxy

By default, remote endpoint calls run directly from the browser and the remote API
must allow the harness origin with CORS. Set `EnableRemoteCallProxy = true` to route
calls for server-configured `RemoteApiProfiles` through
`/api-test-spark/remote-call`; browser-created profiles always remain browser-direct.

```csharp
app.MapApiTestSpark(options =>
{
    options.EnableRemoteCallProxy = true;
    options.RemoteApiProfiles.Add(new RemoteApiProfile
    {
        Id = "make-bold-spark",
        RemoteBaseUrl = "https://makeboldspark.com",
        RemoteOpenApiUrl = "https://makeboldspark.com/openapi/v1.json",
    });
});
```

Security: enabling this makes the host application an HTTP proxy for each configured
profile. The proxy accepts only configured profile IDs and only forwards to that
profile's base origin; it does not accept arbitrary remote URLs. Review every enabled
profile, protect the harness route with your normal application authentication, and do
not enable it for untrusted remote targets. Server-held API credentials are applied by
the host and remain redacted from browser configuration.

### Multiple remote APIs

Configure named profiles in `Program.cs`:

```csharp
app.MapApiTestSpark(options =>
{
    options.RemoteApiProfiles.Add(new RemoteApiProfile
    {
        Id = "orders-api",
        Name = "Orders API",
        Description = "Order management endpoints.",
        RemoteBaseUrl = "https://orders.example.com",
        RemoteOpenApiUrl = "https://orders.example.com/openapi.json",
        RemoteOpenApiApiKeyHeader = "x-api-key",
        RemoteOpenApiApiKeyValue = builder.Configuration["Orders:ApiKey"],
    });
});
```

Server profile credentials are redacted from `/api-test-spark/config` and used only by `/api-test-spark/remote-spec?profileId=...`. When `EnableRemoteCallProxy = true`, server-configured profiles can also send endpoint calls through `/api-test-spark/remote-call` to avoid browser CORS requirements. Browser-created profiles on the Config page are stored locally, fetch OpenAPI documents directly from the browser, and keep endpoint calls browser-direct.

### OAuth-authenticated remote APIs (server-configured only)

`RemoteBaseUrl` can include a path, such as `https://host/tenant-a`. Endpoint paths from the OpenAPI document are appended to it, and the proxy rejects calls that would leave it.

If a remote API requires an OAuth2 `client_credentials` bearer token, set `OAuth` on the profile instead of a static `RemoteOpenApiBearerToken`:

```csharp
app.MapApiTestSpark(options =>
{
    options.EnableRemoteCallProxy = true; // required — see below
    options.RemoteApiProfiles.Add(new RemoteApiProfile
    {
        Id = "partner-api",
        Name = "Partner API",
        RemoteBaseUrl = "https://api.example.com",
        RemoteOpenApiUrl = "https://api.example.com/openapi.json",
        OAuth = new RemoteApiProfileOAuth
        {
            TokenEndpointUrl = "https://login.example.com/oauth/token",
            ClientId = builder.Configuration["Partner:ClientId"]!,
            ClientSecret = builder.Configuration["Partner:ClientSecret"]!,
        },
    });
});
```

The server acquires and caches the access token itself (`client_credentials` grant, ~30s
expiry buffer) and injects `Authorization: Bearer <token>` when fetching the remote OpenAPI
document and when proxying endpoint calls through `/api-test-spark/remote-call`. **The
client secret and the acquired token never reach the browser** — `/api-test-spark/config`
only returns `remoteOAuthConfigured: true`. Because the token is only ever attached
server-side, `EnableRemoteCallProxy` must be `true` for the profile's endpoint calls to
actually carry the token (the same requirement that already applies to a static
`RemoteOpenApiBearerToken` held on the server). The Config page shows `oauth: configured
on server (client_credentials)` for these profiles — no editable OAuth fields are ever
shown in the browser.

---

## Features

- **MakeBoldSpark branded UI** — Make Bold Solutions colors, package icon, favicon, logo assets, and Inter Tight typography are embedded with the harness.
- **OpenAPI autodiscovery** — endpoints grouped by tag in a collapsible accordion; real-time search filter
- **Remote API Explorer** — browse and test one or more named remote REST APIs from their OpenAPI documents; server-configured credentials stay server-side, browser-created profiles stay local, and duplicate visible names are blocked before save
- **Server-side remote call proxy** — enable `EnableRemoteCallProxy` to route endpoint calls for server-configured profiles through the host app instead of requiring the remote API to allow browser CORS
- **Server-side OAuth token acquisition** — set `RemoteApiProfile.OAuth` (`client_credentials`) in `Program.cs` so the server acquires, caches, and injects the bearer token itself; the client secret and token never reach the browser
- **Identity-aware header templates** — configured host and remote headers can expand `{user-name}`, `{user-email}`, and `{user-id}` from the authenticated user when the config payload is generated
- **Full metadata surface** — descriptions rendered as markdown, response codes as coloured badges with expandable inline schemas, `operationId` as a copyable chip, schema constraint tables
- **JSON scaffold** — request body pre-filled from `example → default → enum[0] → type placeholder`; nested objects, arrays and `allOf` scaffolded recursively
- **File uploads and form bodies** — `multipart/form-data` and `application/x-www-form-urlencoded` bodies get form fields and file pickers
- **Every parameter type** — path, query and header parameters, including shared path-level and `$ref` parameters
- **Exact 64-bit integers** — large IDs keep their value in requests, responses and docs (Chrome 114, Firefox 135, Safari 18.4 or later)
- **Response rendering** — arrays as sortable tables, objects as editable forms, primitives in pre blocks
- **API Doc Builder** (`/api-docs`) — select endpoints, capture live curl + responses, annotate sections, export markdown
- **Remote API Doc Builder** (`/remote-docs/{profileId}`) — same documentation capture for remote API endpoints
- **Header token expansion** — `{session-guid}`, `{request-guid}`, `{user-name}`, `{user-email}`, and `{user-id}` tokens in header values are replaced with request/session/user-specific values
- **Debug panel** — drag-resizable, captures every request/response/error/metric; cURL snippet per request; FIFO buffered
- **Environment gating** — one option keeps the harness off production
- **Demo integration toggle** — set `EnableDemoIntegrations = false` to hide the built-in JokeAPI and JSONPlaceholder screens; show only your host API and the API Doc Builder
- **Zero extra dependencies** — branded embedded package, no `wwwroot` changes, nothing copied to your project

### Clean install — your API only

Set `EnableDemoIntegrations = false` to remove the JokeAPI and JSONPlaceholder demo screens entirely.
The home page shows only **Host API Explorer** and **API Doc Builder** — no sample data, no external API noise.

```csharp
app.MapApiTestSpark(options =>
{
    options.OpenApiUrl             = "/openapi/v1.json";
    options.Environments           = ["Development", "Staging"];
    options.EnableDemoIntegrations = false;
});
```

### Remote API Profiles

Point the harness at one or more remote REST APIs by configuring `RemoteApiProfiles`. Each profile gets its own explorer and doc builder route, displayed by `Name` and `Description`. Server-configured specs are fetched through `/api-test-spark/remote-spec?profileId=...` with credential values held server-side and redacted from `/api-test-spark/config`. Browser-created profiles are managed on the Config page, stored in `localStorage`, receive GUID ids, and fetch OpenAPI documents directly from the browser. Visible profile names must be unique, so users get a clear validation message before saving duplicates.

```csharp
app.MapApiTestSpark(options =>
{
    options.OpenApiUrl = "/openapi/v1.json";
    options.RemoteApiProfiles.Add(new RemoteApiProfile
    {
        Id = "partner-api",
        Name = "Partner API",
        Description = "External partner integration endpoints.",
        RemoteBaseUrl = "https://api.example.com", // a path here, e.g. /v2, is added to every call
        RemoteOpenApiUrl = "https://api.example.com/openapi.json",
        RemoteOpenApiApiKeyHeader = "x-api-key",
        RemoteOpenApiApiKeyValue = "your-api-key",
        RemoteDefaultHeaders =
        {
            ["correlationId"] = "{request-guid}",
            ["sessionId"] = "{session-guid}",
        },
    });
});
```

> **Security note**: The harness is intended for local and trusted development environments only. Do not expose it to the public internet.

---

## Getting the most out of API Test Spark

API Test Spark reads your OpenAPI v3 document. Every annotation you add to your API is surfaced directly in the harness. The more metadata you provide, the richer the testing experience.

**Tag endpoints with `"Namespace: Label"` format** — creates a two-level collapsible accordion:

```csharp
app.MapGroup("/products").WithTags("Products: Catalog").MapProducts();
app.MapGroup("/orders").WithTags("Orders: Lifecycle").MapOrders();
```

**Name, summarise, and describe every operation** — summary is the card title; description renders as markdown:

```csharp
group.MapGet("/{id}", GetById)
     .WithName("GetProductById")
     .WithSummary("Get a product by ID")
     .WithDescription("Returns a single product. Seeded IDs are **1–10**. Returns **404** if not found.");
```

**Declare every response code** — each becomes a coloured badge with an expandable inline schema:

```csharp
.Produces<Product>(StatusCodes.Status200OK)
.Produces(StatusCodes.Status404NotFound)
```

Or use `TypedResults` — it infers response types automatically without extra `.Produces()` calls.

**Annotate your schema types** — `[Description]`, `[Required]`, `[Range]`, `[MinLength]`, `[MaxLength]` all appear as columns in the schema property table:

```csharp
public record Product(
    [property: Description("Display name.")][property: Required][property: MaxLength(100)]
    string Name,
    [property: Description("Unit price in USD.")][property: Range(0.01, 99999.99)]
    decimal Price
);
```

**Set examples or defaults** — the JSON scaffold fills from `example → default → enum[0] → type placeholder`. Without examples every field shows a generic placeholder; with them testers can fire requests immediately.

**Add a workflow walkthrough to `info.description`** — renders as markdown in the API info header; ideal for linking resource groups and describing end-to-end flows.

See the [live demo](https://demo.makeboldspark.com/api-test-spark/host-api) and [full best-practices guide](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/ApiTestSpark/README.md#getting-the-most-out-of-api-test-spark) for annotated source examples.

---

## Reverse proxy

Call `UseForwardedHeaders()` **before** `MapApiTestSpark()` so the config endpoint reports the correct public base URL:

```csharp
app.UseForwardedHeaders();
app.MapApiTestSpark();
```

## Local development (Vite dev server)

If your React dev server and .NET API run on different ports, allow the dev origin:

```csharp
app.MapApiTestSpark(options =>
{
    options.CorsOrigins = ["http://localhost:5151"];
});
```

## Diagnostics

```json
{
  "Logging": {
    "LogLevel": {
      "ApiTestSpark": "Debug"
    }
  }
}
```

---

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/ApiTestSpark/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
