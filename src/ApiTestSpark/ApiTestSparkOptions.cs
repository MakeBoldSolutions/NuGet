using System.Net.Http;

namespace ApiTestSpark;

/// <summary>
/// Configuration for one remote API shown by the API Test Spark remote explorer.
/// </summary>
public class RemoteApiProfile
{
    /// <summary>
    /// Stable identifier used in browser routes and server proxy requests.
    /// New profiles receive a GUID by default.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Human-friendly name displayed in remote API navigation and documentation screens.
    /// </summary>
    public string Name { get; set; } = "Remote API";

    /// <summary>
    /// Optional short description displayed with this remote API.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Base URL used for endpoint calls for this remote API. It can include a path, such as
    /// <c>https://host/tenant-a</c>: endpoint paths are appended to it, and the remote-call proxy
    /// rejects calls that would leave it.
    /// </summary>
    public string? RemoteBaseUrl { get; set; }

    /// <summary>
    /// URL of the OpenAPI v3 JSON document for this remote API.
    /// </summary>
    public string? RemoteOpenApiUrl { get; set; }

    /// <summary>
    /// Header name used to send an API key when fetching the remote OpenAPI document.
    /// </summary>
    public string? RemoteOpenApiApiKeyHeader { get; set; }

    /// <summary>
    /// API key value held on the server for proxy fetches. Never returned by config.
    /// </summary>
    public string? RemoteOpenApiApiKeyValue { get; set; }

    /// <summary>
    /// Bearer token held on the server for proxy fetches. Never returned by config.
    /// </summary>
    public string? RemoteOpenApiBearerToken { get; set; }

    /// <summary>
    /// Optional OAuth2 client_credentials configuration used to acquire a bearer token for this
    /// remote API on the server. The client secret and the acquired access token are held only
    /// on the server and are never returned by <c>/api-test-spark/config</c> — the browser only
    /// sees <c>remoteOAuthConfigured: true</c>. The token is applied only when fetching the
    /// remote OpenAPI document and when proxying calls through
    /// <c>/api-test-spark/remote-call</c> (requires <see cref="ApiTestSparkOptions.EnableRemoteCallProxy"/>);
    /// it is never sent to the browser for direct (non-proxied) calls.
    /// </summary>
    public RemoteApiProfileOAuth? OAuth { get; set; }

    /// <summary>
    /// Headers injected into endpoint calls for this remote API. Values support per-request
    /// expansion of <c>{user-name}</c>, <c>{user-email}</c>, and <c>{user-id}</c> when the
    /// config endpoint is requested; unresolved values become an empty string.
    /// </summary>
    public Dictionary<string, string> RemoteDefaultHeaders { get; set; } = new();
}

/// <summary>
/// OAuth2 client_credentials configuration for a <see cref="RemoteApiProfile"/>. The server
/// acquires and caches the access token itself using <see cref="ClientId"/>/<see cref="ClientSecret"/>;
/// neither the secret nor the acquired token is ever returned to the browser.
/// </summary>
public class RemoteApiProfileOAuth
{
    /// <summary>OAuth2 token endpoint URL (must be http:// or https://).</summary>
    public string TokenEndpointUrl { get; set; } = "";

    /// <summary>Client ID for the client_credentials grant.</summary>
    public string ClientId { get; set; } = "";

    /// <summary>Client secret for the client_credentials grant. Never returned by config.</summary>
    public string ClientSecret { get; set; } = "";
}

/// <summary>
/// Configuration for the API Test Spark middleware.
/// Pass an action to <see cref="ApiTestSparkExtensions.MapApiTestSpark"/> to customise.
/// </summary>
public class ApiTestSparkOptions
{
    /// <summary>
    /// Relative or absolute URL to the host app's OpenAPI v3 JSON document.
    /// Default: "/openapi/v1.json", which <c>app.MapOpenApi()</c> serves. Set to null to disable endpoint autodiscovery.
    /// </summary>
    public string? OpenApiUrl { get; set; } = "/openapi/v1.json";

    /// <summary>
    /// Auth scheme advertised to the SPA (e.g. "Bearer", "ApiKey", "Basic").
    /// This is metadata only — never a token value.
    /// </summary>
    public string? AuthScheme { get; set; }

    /// <summary>
    /// Default headers injected into every SPA request to host app endpoints.
    /// MUST NOT contain actual credentials or tokens — values are served publicly
    /// via the config endpoint.
    /// Supports per-request expansion of <c>{user-name}</c>, <c>{user-email}</c>, and
    /// <c>{user-id}</c> when config is requested. Values are resolved from the authenticated
    /// user claims; unresolved values become an empty string.
    /// </summary>
    public Dictionary<string, string> DefaultHeaders { get; set; } = new();

    /// <summary>
    /// Environments in which the harness is active. Empty array (the default) = Development only.
    /// Example: new[] { "Development", "Staging" }
    /// Ignored when <see cref="AllowAllEnvironments"/> is true.
    /// </summary>
    public string[] Environments { get; set; } = [];

    /// <summary>
    /// When true, the harness is active in every environment, including Production, and
    /// <see cref="Environments"/> is ignored. Default: false (Development only).
    /// A startup warning is logged when the harness is active in Production.
    /// </summary>
    public bool AllowAllEnvironments { get; set; }

    /// <summary>
    /// When true, emits ILogger.LogDebug for every static asset request and SPA fallback.
    /// Default: false. To enable diagnostics without redeploying, set
    /// Logging:LogLevel:ApiTestSpark.ApiTestHarness=Debug in appsettings at runtime.
    /// </summary>
    public bool EnableVerboseLogging { get; set; } = false;

    /// <summary>
    /// Additional origins allowed to call the config endpoint and the remote-call proxy beyond
    /// same-origin. A listed origin can make remote calls that use server-held credentials.
    /// Default: empty (same-origin only).
    /// Use for local development when the SPA dev server and .NET API run on different ports,
    /// e.g. new[] { "http://localhost:5151" }.
    /// </summary>
    public string[] CorsOrigins { get; set; } = [];

    /// <summary>
    /// When true, the SPA shows the built-in demo integrations (JokeAPI and JSONPlaceholder)
    /// in the home screen and registers their routes. Set to false to hide these demos
    /// and present only your host API and the API Doc Builder.
    /// Default: true.
    /// </summary>
    public bool EnableDemoIntegrations { get; set; } = true;

    /// <summary>
    /// When true, all API Test Spark routes require an authenticated user.
    /// This includes the embedded SPA assets and the <c>/api-test-spark/config</c>,
    /// <c>/api-test-spark/remote-spec</c>, and <c>/api-test-spark/remote-call</c> endpoints.
    /// Default: false.
    /// </summary>
    public bool RequireAuthenticatedUser { get; set; }

    /// <summary>
    /// Remote APIs shown in the remote explorer and documentation builder.
    /// Values configured here are served as metadata only; credential values are redacted
    /// from <c>/api-test-spark/config</c> and used only by the server-side proxies.
    /// </summary>
    public List<RemoteApiProfile> RemoteApiProfiles { get; set; } = new();

    /// <summary>
    /// When true, endpoint calls for server-configured remote API profiles are sent through
    /// <c>/api-test-spark/remote-call</c> instead of directly from the browser. This avoids
    /// remote-server CORS requirements and keeps server-held credentials out of the browser.
    /// Only enable this for trusted profiles: the host application becomes a proxy to each
    /// configured remote API and forwards user-initiated requests to it. Default: false.
    /// </summary>
    public bool EnableRemoteCallProxy { get; set; }

    /// <summary>
    /// Headers injected into every SPA request when calling a remote API
    /// (i.e. when <see cref="RemoteBaseUrl"/> is set).
    /// These headers are separate from <see cref="DefaultHeaders"/> and only apply
    /// to remote calls — they do not affect requests to the local host app.
    /// Values are served via <c>/api-test-spark/config</c>; the harness MUST NOT be
    /// exposed to the public internet.
    /// Supports per-request expansion of <c>{user-name}</c>, <c>{user-email}</c>, and
    /// <c>{user-id}</c> when config is requested. Values are resolved from the authenticated
    /// user claims; unresolved values become an empty string.
    ///
    /// For server-proxied remote calls (<see cref="EnableRemoteCallProxy"/>), values may also
    /// contain <c>{request-guid}</c> and <c>{session-guid}</c>. These are resolved per request
    /// by the server before forwarding to the remote API.
    /// </summary>
    public Dictionary<string, string> RemoteDefaultHeaders { get; set; } = new();

    /// <summary>
    /// Optional base URL used for all API calls when testing a remote API.
    /// When set, the SPA uses this URL as the base for every endpoint request instead
    /// of the host app's own origin. Must begin with <c>http://</c> or <c>https://</c>.
    /// Default: null (use the host app's own origin).
    /// </summary>
    public string? RemoteBaseUrl { get; set; }

    /// <summary>
    /// Optional URL of a remote OpenAPI v3 JSON document.
    /// When set, the SPA fetches this document via the server-side proxy at
    /// <c>/api-test-spark/remote-spec</c> instead of discovering endpoints locally.
    /// Must begin with <c>http://</c> or <c>https://</c>.
    /// Default: null (use local endpoint discovery).
    /// </summary>
    public string? RemoteOpenApiUrl { get; set; }

    /// <summary>
    /// Header name used to send an API key when fetching the remote OpenAPI document
    /// (e.g. <c>"X-Api-Key"</c>). Requires <see cref="RemoteOpenApiApiKeyValue"/> to also be set.
    /// Default: null.
    /// </summary>
    public string? RemoteOpenApiApiKeyHeader { get; set; }

    /// <summary>
    /// API key value sent in the <see cref="RemoteOpenApiApiKeyHeader"/> header when fetching
    /// the remote OpenAPI document. This value is held on the server and redacted from
    /// the <c>/api-test-spark/config</c> response.
    /// Default: null.
    /// </summary>
    public string? RemoteOpenApiApiKeyValue { get; set; }

    /// <summary>
    /// Bearer token sent as <c>Authorization: Bearer {token}</c> when fetching the remote
    /// OpenAPI document. This value is held on the server and redacted from
    /// the <c>/api-test-spark/config</c> response.
    /// Default: null.
    /// </summary>
    public string? RemoteOpenApiBearerToken { get; set; }

    /// <summary>
    /// Optional <see cref="System.Net.Http.HttpClient"/> override for the remote spec and call proxies.
    /// Intended for integration testing only — allows injecting a test <c>HttpClient</c>
    /// without replacing the shared static instance.
    /// Leave <c>null</c> in production; the harness uses its own shared client by default.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public HttpClient? TestHttpClient { get; set; }
}
