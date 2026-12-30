using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.StringConverter;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// Extension methods for setting up HttpClientCrawler services in an IServiceCollection
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Name of the crawler's <see cref="HttpClient"/> and the service key of the crawler's own
    /// <see cref="IHttpRequestResultService"/> pipeline.
    /// </summary>
    public const string SiteCrawlerServiceKey = "SiteCrawler";

    private static HttpRequestResultService CreateCrawlerRequestService(IServiceProvider provider) =>
        new(
            provider.GetRequiredService<ILogger<HttpRequestResultService>>(),
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IHttpClientFactory>().CreateClient(SiteCrawlerServiceKey));

    /// <summary>
    /// Adds HttpClientCrawler services to the specified IServiceCollection
    /// </summary>
    /// <param name="services">The IServiceCollection to add services to</param>
    /// <returns>The IServiceCollection so that additional calls can be chained</returns>
    /// <remarks>
    /// <para>
    /// The crawler uses its own <see cref="IHttpRequestResultService"/>, registered under
    /// <see cref="SiteCrawlerServiceKey"/>, so an application's existing registration (including
    /// the decorator chain from <c>AddHttpClientUtility</c>) is not replaced. If no
    /// <see cref="IHttpRequestResultService"/> is registered, a default one is added.
    /// </para>
    /// <para>
    /// SignalR is used for real-time crawler progress updates and is not currently compatible with Native AOT.
    /// </para>
    /// </remarks>
    [RequiresUnreferencedCode("SignalR does not currently support trimming or native AOT. See https://aka.ms/aspnet/trimming")]
    public static IServiceCollection AddHttpClientCrawler(this IServiceCollection services)
    {
        // Register SignalR hub
        services.AddSignalR();

        // Register HttpClient factory if not already registered
        services.AddHttpClient();

        // Named HttpClient used by the crawler: follows redirects and keeps cookies across a crawl
        services.AddHttpClient(SiteCrawlerServiceKey)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 50,
                UseCookies = true,
                UseDefaultCredentials = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All
            })
            // Applies a request's IAuthenticationProvider, as on the library's own client.
            .AddHttpMessageHandler(static () => new AuthenticationHandler())
            .SetHandlerLifetime(TimeSpan.FromMinutes(5));

        // Register logging if not already registered
        services.AddLogging();

        // Register a default IConfiguration if not already registered
        services.TryAddSingleton<IConfiguration>(_ => new ConfigurationBuilder().Build());

        // Register default string converter if not already registered
        services.TryAddSingleton<IStringConverter, SystemJsonStringConverter>();

        // The crawler's own request pipeline, built on the crawler client. It is keyed so it never
        // replaces the application's IHttpRequestResultService (and its decorator chain).
        services.AddKeyedScoped<IHttpRequestResultService>(SiteCrawlerServiceKey, (provider, _) =>
            CreateCrawlerRequestService(provider));

        // Applications that register only the crawler still get an IHttpRequestResultService;
        // an existing registration (for example from AddHttpClientUtility) is left untouched.
        services.TryAddScoped<IHttpRequestResultService>(CreateCrawlerRequestService);

        // Register the crawlers
        services.AddTransient<ISiteCrawler>(provider => new SiteCrawler(
            provider.GetRequiredService<IHubContext<CrawlHub>>(),
            provider.GetRequiredKeyedService<IHttpRequestResultService>(SiteCrawlerServiceKey),
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<ILogger<SiteCrawler>>()));
        services.AddTransient<SimpleSiteCrawler>();

        // The link checker follows redirects itself, so it can report them
        services.AddHttpClient(SiteLinkChecker.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = true,
                UseDefaultCredentials = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All
            });
        services.TryAddTransient<ISiteLinkChecker, SiteLinkChecker>();

        // Return the IServiceCollection so that additional calls can be chained
        return services;
    }

    /// <summary>
    /// Adds HttpClientCrawler services with customized options to the specified IServiceCollection
    /// </summary>
    /// <param name="services">The IServiceCollection to add services to</param>
    /// <param name="configureOptions">The action used to configure the crawler options</param>
    /// <returns>The IServiceCollection so that additional calls can be chained</returns>
    public static IServiceCollection AddHttpClientCrawler(
        this IServiceCollection services,
        Action<CrawlerOptions> configureOptions)
    {
        if (configureOptions == null)
        {
            throw new ArgumentNullException(nameof(configureOptions));
        }

        // Create options
        var options = new CrawlerOptions();
        configureOptions(options);

        // Register options
        services.AddSingleton(options);

        // Add the services - suppressed as SignalR warning already at AddHttpClientCrawler
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Suppressed at AddHttpClientCrawler boundary")]
        static IServiceCollection AddCrawlerInternal(IServiceCollection svc) => AddHttpClientCrawler(svc);
        
        return AddCrawlerInternal(services);
    }
}
