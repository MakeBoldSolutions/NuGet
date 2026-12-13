using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.Crawler;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.StringConverter;

namespace WebSpark.HttpClientUtility.Test.Crawler;

[TestClass]
public class CrawlerServiceCollectionExtensionsTests
{
    [TestMethod]
    public void AddHttpClientCrawler_RegistersCoreCrawlerServices()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddHttpClientCrawler();
        using var provider = services.BuildServiceProvider();

        // Assert
        Assert.IsNotNull(provider.GetService<IHttpClientFactory>());
        Assert.IsNotNull(provider.GetService<IConfiguration>());
        Assert.IsNotNull(provider.GetService<IStringConverter>());
        Assert.IsNotNull(provider.GetService<IHttpRequestResultService>());
        Assert.IsNotNull(provider.GetService<ISiteCrawler>());
        Assert.IsNotNull(provider.GetService<SimpleSiteCrawler>());
    }

    [TestMethod]
    public void AddHttpClientCrawler_WithOptions_RegistersConfiguredOptions()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddHttpClientCrawler(options =>
        {
            options.RespectRobotsTxt = false;
            options.MaxDepth = 5;
        });

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<CrawlerOptions>();

        // Assert
        Assert.IsFalse(options.RespectRobotsTxt);
        Assert.AreEqual(5, options.MaxDepth);
        Assert.IsNotNull(provider.GetService<ISiteCrawler>());
    }

    [TestMethod]
    public void AddHttpClientCrawler_WithNullConfigureOptions_ThrowsArgumentNullException()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        Action<CrawlerOptions>? configure = null;
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            services.AddHttpClientCrawler(configure!));
    }

    [TestMethod]
    public async Task AddHttpClientCrawler_CrawlerClient_AppliesTheRequestAuthenticationProvider()
    {
        // Arrange: only the crawler client's network handler is replaced.
        var capture = new HeaderCaptureHandler();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientCrawler();
        services.AddHttpClient(WebSpark.HttpClientUtility.Crawler.ServiceCollectionExtensions.SiteCrawlerServiceKey)
            .ConfigurePrimaryHttpMessageHandler(() => capture);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var crawlerService = scope.ServiceProvider
            .GetRequiredKeyedService<IHttpRequestResultService>(WebSpark.HttpClientUtility.Crawler.ServiceCollectionExtensions.SiteCrawlerServiceKey);

        // Act
        await crawlerService.HttpSendRequestResultAsync(new HttpRequestResult<string>
        {
            RequestPath = "https://site.test.local/",
            AuthenticationProvider = new BearerTokenAuthenticationProvider(
                "crawl-token",
                NullLogger<BearerTokenAuthenticationProvider>.Instance)
        });

        // Assert
        Assert.AreEqual("Bearer crawl-token", capture.Authorization, "The crawler client must apply the request's authentication provider.");
    }

    private sealed class HeaderCaptureHandler : HttpMessageHandler
    {
        public string? Authorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("ok") });
        }
    }

    [TestMethod]
    public void AddHttpClientCrawler_KeepsExistingIHttpRequestResultServiceRegistration()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IHttpRequestResultService, FakeHttpRequestResultService>();

        // Act
        services.AddHttpClientCrawler();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var registered = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

        // Assert
        Assert.IsInstanceOfType<FakeHttpRequestResultService>(registered);
    }

    [TestMethod]
    public void AddHttpClientCrawler_AfterAddHttpClientUtility_KeepsDecoratorChain()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientUtility(options =>
        {
            options.EnableCaching = true;
            options.EnableResilience = true;
            options.EnableTelemetry = true;
        });

        // Act
        services.AddHttpClientCrawler();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var registered = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();

        // Assert
        Assert.IsInstanceOfType<HttpRequestResultServiceTelemetry>(registered);
    }

    [TestMethod]
    public void AddHttpClientCrawler_SiteCrawler_UsesCrawlerPipelineNotAppService()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IHttpRequestResultService, FakeHttpRequestResultService>();

        // Act
        services.AddHttpClientCrawler();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var crawler = (SiteCrawler)scope.ServiceProvider.GetRequiredService<ISiteCrawler>();
        var crawlerPipeline = scope.ServiceProvider.GetRequiredKeyedService<IHttpRequestResultService>(
            WebSpark.HttpClientUtility.Crawler.ServiceCollectionExtensions.SiteCrawlerServiceKey);

        // Assert
        Assert.IsInstanceOfType<HttpRequestResultService>(crawler.Service);
        Assert.AreSame(crawlerPipeline, crawler.Service);
    }

    [TestMethod]
    public void AddHttpClientCrawler_BeforeAddHttpClientUtility_SiteCrawlerStillUsesCrawlerPipeline()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        services.AddHttpClientCrawler();
        services.AddHttpClientUtility(options => options.EnableTelemetry = true);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var appService = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
        var crawler = (SiteCrawler)scope.ServiceProvider.GetRequiredService<ISiteCrawler>();

        // Assert
        Assert.IsInstanceOfType<HttpRequestResultServiceTelemetry>(appService);
        Assert.IsInstanceOfType<HttpRequestResultService>(crawler.Service);
    }

    private sealed class FakeHttpRequestResultService : IHttpRequestResultService
    {
        public Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
            HttpRequestResult<T> httpSendResults,
            string memberName = "",
            string filePath = "",
            int lineNumber = 0,
            CancellationToken ct = default)
        {
            return Task.FromResult(httpSendResults);
        }
    }
}
