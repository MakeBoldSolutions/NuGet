namespace WebSpark.HttpClientUtility.Authentication;

/// <summary>
/// Applies the <see cref="IAuthenticationProvider"/> attached to a request to every attempt that
/// reaches the wire.
/// </summary>
/// <remarks>
/// Registered inside the resilience handler, so each retry asks the provider for its current
/// credentials (a refreshed bearer token, for example) instead of resending stale ones.
/// A request without an attached provider passes through unchanged.
/// </remarks>
public sealed class AuthenticationHandler : DelegatingHandler
{
    /// <summary>
    /// The request option that carries the provider for a single request.
    /// </summary>
    public static readonly HttpRequestOptionsKey<IAuthenticationProvider> ProviderOption = new("WebSpark.AuthenticationProvider");

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Options.TryGetValue(ProviderOption, out var provider))
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            await provider.AddAuthenticationAsync(headers, cancellationToken).ConfigureAwait(false);

            foreach (var header in headers)
            {
                request.Headers.Remove(header.Key);
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
