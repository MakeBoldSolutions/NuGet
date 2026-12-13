using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.Testing.Fakes;

namespace WebSpark.HttpClientUtility.Testing;

/// <summary>
/// Registration helpers for testing code that uses WebSpark.HttpClientUtility.
/// </summary>
public static class FakeHttpClientServiceCollectionExtensions
{
    /// <summary>
    /// Sends the library's HTTP client to <paramref name="handler"/> instead of the network.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="handler">The fake that answers requests.</param>
    /// <param name="clientName">
    /// The named client to replace. Defaults to the client registered by
    /// <c>AddHttpClientUtility</c>.
    /// </param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// Only the network (primary) handler is replaced. Everything the library adds to the client
    /// (resilience, authentication, and any handlers the application adds) still runs, so tests
    /// observe the same retries and headers as production. Call it before or after
    /// <c>AddHttpClientUtility</c>.
    /// </remarks>
    public static IServiceCollection UseFakeHttpResponseHandler(
        this IServiceCollection services,
        FakeHttpResponseHandler handler,
        string clientName = ServiceCollectionExtensions.HttpClientName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);

        services.AddHttpClient(clientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }
}
