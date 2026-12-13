namespace WebSpark.HttpClientUtility.RequestResult;

/// <summary>
/// Carries the number of retries the resilience handler made from the request message back to
/// the <see cref="HttpRequestResult{T}"/>.
/// </summary>
internal static class RetryTracking
{
    /// <summary>The <see cref="HttpRequestResultBase.RequestContext"/> key for the retry count.</summary>
    public const string RetryCountKey = "RetryCount";

    private static readonly HttpRequestOptionsKey<int> RetryCountOption = new("WebSpark.RetryCount");

    /// <summary>Counts one retry of <paramref name="request"/>.</summary>
    public static void RecordRetry(HttpRequestMessage? request)
    {
        if (request is null)
        {
            return;
        }

        request.Options.TryGetValue(RetryCountOption, out var retries);
        request.Options.Set(RetryCountOption, retries + 1);
    }

    /// <summary>
    /// Copies the retry count onto the result. Nothing is added when the request was not retried.
    /// </summary>
    public static void CopyTo(HttpRequestMessage? request, IDictionary<string, object> requestContext)
    {
        if (request is not null && request.Options.TryGetValue(RetryCountOption, out var retries) && retries > 0)
        {
            requestContext[RetryCountKey] = retries;
        }
    }
}
