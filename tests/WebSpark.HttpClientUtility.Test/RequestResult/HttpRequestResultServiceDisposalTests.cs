using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using WebSpark.HttpClientUtility.OpenTelemetry;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.Test.RequestResult;

/// <summary>
/// Verifies that disposing <see cref="HttpRequestResultService"/> (directly or through a DI scope)
/// writes cURL command records still waiting in the batch, which were previously lost.
/// </summary>
[TestClass]
public class HttpRequestResultServiceDisposalTests
{
    private string _tempDirectory = null!;
    private IConfiguration _configuration = null!;

    private string CurlLogPath => Path.Combine(_tempDirectory, "curl_commands.jsonl");

    [TestInitialize]
    public void Setup()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDirectory);

        // Batching is on by default, so a single record stays queued until flush or dispose.
        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CsvOutputFolder"] = _tempDirectory,
                ["CsvFileName"] = "curl_commands"
            })
            .Build();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, true);
        }
    }

    [TestMethod]
    public async Task DisposeAsync_AfterRequest_WritesPendingCurlRecords()
    {
        // Arrange
        var service = new HttpRequestResultService(
            new Mock<ILogger<HttpRequestResultService>>().Object, _configuration, new HttpClient(new OkHandler()));
        await service.HttpSendRequestResultAsync(CreateRequest("/api/direct-async"));
        Assert.IsFalse(File.Exists(CurlLogPath), "Record should still be pending before dispose");

        // Act
        await service.DisposeAsync();

        // Assert
        StringAssert.Contains(File.ReadAllText(CurlLogPath), "/api/direct-async");
    }

    [TestMethod]
    public async Task Dispose_AfterRequest_WritesPendingCurlRecords()
    {
        // Arrange
        var service = new HttpRequestResultService(
            new Mock<ILogger<HttpRequestResultService>>().Object, _configuration, new HttpClient(new OkHandler()));
        await service.HttpSendRequestResultAsync(CreateRequest("/api/direct-sync"));

        // Act
        service.Dispose();

        // Assert
        StringAssert.Contains(File.ReadAllText(CurlLogPath), "/api/direct-sync");
    }

    [TestMethod]
    public async Task Dispose_DoesNotDisposeInjectedHttpClient()
    {
        // Arrange
        using var client = new HttpClient(new OkHandler());
        var service = new HttpRequestResultService(
            new Mock<ILogger<HttpRequestResultService>>().Object, _configuration, client);

        // Act
        await service.DisposeAsync();

        // Assert: the caller-owned client is still usable
        var response = await client.GetAsync(new Uri("https://example.test/still-usable"));
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task AddHttpClientUtility_ScopeDisposal_WritesPendingCurlRecords()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_configuration);
        services.AddHttpClientUtility();
        services.AddHttpClient("WebSparkHttpClient").ConfigurePrimaryHttpMessageHandler(() => new OkHandler());
        await using var provider = services.BuildServiceProvider();

        // Act
        await using (var scope = provider.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
            await service.HttpSendRequestResultAsync(CreateRequest("/api/di-scope"));
            Assert.IsFalse(File.Exists(CurlLogPath), "Record should still be pending inside the scope");
        }

        // Assert
        StringAssert.Contains(File.ReadAllText(CurlLogPath), "/api/di-scope");
    }

    [TestMethod]
    public async Task AddWebSparkHttpRequestResultServiceWithOpenTelemetry_ScopeDisposal_DisposesWrappedService()
    {
        // Arrange: the OpenTelemetry registration builds the base service inline, so only the
        // wrapper is tracked by the container and must dispose the inner service itself.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_configuration);
        services.AddSingleton(new HttpClient(new OkHandler()));
        services.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
        await using var provider = services.BuildServiceProvider();

        // Act
        await using (var scope = provider.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
            Assert.IsInstanceOfType<OpenTelemetryHttpRequestResultService>(service);
            await service.HttpSendRequestResultAsync(CreateRequest("/api/otel-scope"));
        }

        // Assert
        StringAssert.Contains(File.ReadAllText(CurlLogPath), "/api/otel-scope");
    }

    private static HttpRequestResult<string> CreateRequest(string path) => new()
    {
        RequestPath = "https://example.test" + path,
        RequestMethod = HttpMethod.Get
    };

    private sealed class OkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") });
    }
}
