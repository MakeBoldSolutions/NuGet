using System.Diagnostics;
using System.Net;
using System.Reflection;

namespace WebSpark.HttpClientUtility.OpenTelemetry;

/// <summary>
/// The tags both wrappers set, named as in the OpenTelemetry HTTP semantic conventions.
/// </summary>
internal static class HttpActivityTags
{
    /// <summary>The package version, without the source revision.</summary>
    internal static string LibraryVersion { get; } =
        typeof(HttpActivityTags).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    /// <param name="activity">The span.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="redactedUrl">The URL, already redacted.</param>
    internal static void SetRequest(this Activity activity, string method, string redactedUrl)
    {
        activity.SetTag("http.request.method", method);
        activity.SetTag("url.full", redactedUrl);

        if (Uri.TryCreate(redactedUrl, UriKind.Absolute, out var uri))
        {
            activity.SetTag("server.address", uri.Host);
            activity.SetTag("server.port", uri.Port);
        }
    }

    internal static void SetResponse(this Activity activity, HttpStatusCode statusCode) =>
        activity.SetTag("http.response.status_code", (int)statusCode);

    internal static void SetFailure(this Activity activity, string errorType, string? description)
    {
        activity.SetTag("error.type", errorType);
        activity.SetStatus(ActivityStatusCode.Error, description);
    }
}
