using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.Test.Pipeline;

/// <summary>
/// Behavior tests that send requests through the library's real registration and a real
/// <see cref="HttpClient"/> pipeline. Only the primary (network) handler is replaced, so retries,
/// circuit breaking, streaming, authentication and caching are observed at the wire, not through a
/// mocked inner service.
/// </summary>
[TestClass]
public class HttpPipelineBehaviorTests
{
    private const string Url = "https://api.test.local/items/1";

    public sealed class Item
    {
        public int Value { get; set; }
    }

    private static ServiceProvider BuildProvider(
        StubPrimaryHandler stub,
        Action<HttpClientUtilityOptions> configure,
        Dictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build());
        services.AddHttpClientUtility(configure);
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => stub));
        return services.BuildServiceProvider();
    }

    private static async Task<HttpRequestResult<T>> SendInNewScopeAsync<T>(ServiceProvider provider, HttpRequestResult<T> request)
    {
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>();
        return await service.HttpSendRequestResultAsync(request);
    }

    private static HttpRequestResult<Item> NewRequest(int cacheMinutes = 0) =>
        new() { RequestPath = Url, CacheDurationMinutes = cacheMinutes };

    [TestMethod]
    public async Task Resilience_TransientServiceUnavailable_IsRetriedThenSucceeds()
    {
        // Arrange
        var stub = new StubPrimaryHandler()
            .ThenStatus(HttpStatusCode.ServiceUnavailable)
            .ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(stub, options =>
        {
            options.EnableResilience = true;
            options.ResilienceOptions.MaxRetryAttempts = 2;
            options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(10);
        });

        // Act
        var result = await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.AreEqual(2, stub.CallCount, "A transient 503 should be retried once.");
        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
        Assert.AreEqual(1, result.ResponseResults?.Value);
        Assert.AreEqual(1, result.RequestContext.GetValueOrDefault("RetryCount"), "The result should report how many retries the pipeline made.");
    }

    [TestMethod]
    public async Task Resilience_RetriesExhausted_ReportsRetryCountOnTheFailedResult()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
        await using var provider = BuildProvider(stub, options =>
        {
            options.EnableResilience = true;
            options.ResilienceOptions.MaxRetryAttempts = 2;
            options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(1);
            options.ResilienceOptions.CircuitBreakerThreshold = 50;
        });

        // Act
        var result = await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.AreEqual(3, stub.CallCount);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, result.StatusCode);
        Assert.AreEqual(2, result.RequestContext.GetValueOrDefault("RetryCount"));
    }

    [TestMethod]
    public async Task Resilience_FirstAttemptSucceeds_ReportsNoRetryCount()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(stub, options => options.EnableResilience = true);

        // Act
        var result = await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.IsFalse(result.RequestContext.ContainsKey("RetryCount"));
    }

    [TestMethod]
    public async Task Resilience_FailuresAcrossScopes_OpenTheSharedCircuit()
    {
        // Arrange: every call fails; the breaker should open after the threshold, even though each
        // request runs in its own DI scope (one scope per web request in ASP.NET Core).
        var stub = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
        await using var provider = BuildProvider(stub, options =>
        {
            options.EnableResilience = true;
            options.ResilienceOptions.MaxRetryAttempts = 0;
            options.ResilienceOptions.CircuitBreakerThreshold = 2;
            options.ResilienceOptions.CircuitBreakerDuration = TimeSpan.FromMinutes(1);
        });

        // Act
        for (var i = 0; i < 4; i++)
        {
            await SendInNewScopeAsync(provider, NewRequest());
        }

        // Assert
        Assert.AreEqual(2, stub.CallCount, "Once open, the circuit should stop calls from reaching the wire.");
    }

    [TestMethod]
    public async Task Streaming_ResponseOverThreshold_IsStreamedAndDisposedNotBuffered()
    {
        // Arrange
        var content = new BufferingProbeContent("""{"value":7}""");
        var stub = new StubPrimaryHandler().Then(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        await using var provider = BuildProvider(
            stub,
            _ => { },
            new Dictionary<string, string?> { ["HttpClient:StreamingThreshold"] = "4" });

        // Act
        var result = await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.AreEqual(7, result.ResponseResults?.Value);
        Assert.IsFalse(content.WasBuffered, "A body over the streaming threshold must not be buffered into memory.");
        Assert.IsTrue(content.WasStreamed, "The body should be read from the network stream.");
        Assert.IsTrue(content.WasDisposed, "The response should be disposed once processed.");
    }

    [TestMethod]
    public async Task Streaming_ThresholdNotConfigured_SmallResponseIsBuffered()
    {
        // Arrange: no HttpClient:StreamingThreshold, so the documented 10 MB default applies.
        var content = new BufferingProbeContent("""{"value":7}""");
        var stub = new StubPrimaryHandler().Then(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        await using var provider = BuildProvider(stub, _ => { });

        // Act
        var result = await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.AreEqual(7, result.ResponseResults?.Value);
        Assert.IsTrue(content.WasBuffered, "A small body under the default threshold should be read in full.");
        Assert.IsFalse(content.WasStreamed);
    }

    [TestMethod]
    public async Task Authentication_ProviderOnRequest_AddsItsHeaderOnTheWire()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(stub, _ => { });
        var request = NewRequest();
        request.AuthenticationProvider = new BearerTokenAuthenticationProvider(
            "test-token",
            NullLogger<BearerTokenAuthenticationProvider>.Instance);

        // Act
        await SendInNewScopeAsync(provider, request);

        // Assert
        Assert.IsTrue(stub.CapturedHeaders.TryPeek(out var headers));
        Assert.IsTrue(headers.TryGetValue("Authorization", out var authorization), "No Authorization header reached the wire.");
        Assert.AreEqual("Bearer test-token", authorization);
    }

    [TestMethod]
    public async Task Caching_CallerMutatingResult_DoesNotAffectOtherCallers()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(stub, options => options.EnableCaching = true);
        var firstRequest = NewRequest(cacheMinutes: 5);
        var secondRequest = NewRequest(cacheMinutes: 5);

        // Act
        var first = await SendInNewScopeAsync(provider, firstRequest);
        first.ResponseResults!.Value = 99;
        first.RequestContext["MutatedByFirstCaller"] = true;
        var second = await SendInNewScopeAsync(provider, secondRequest);

        // Assert
        Assert.AreEqual(1, stub.CallCount, "The second call should be served from the cache.");
        Assert.AreNotSame(first, second, "Each caller should receive its own result.");
        Assert.AreEqual(1, second.ResponseResults?.Value, "A cache hit must not expose another caller's changes.");
        Assert.IsFalse(second.RequestContext.ContainsKey("MutatedByFirstCaller"));
        Assert.AreEqual(secondRequest.CorrelationId, second.CorrelationId, "A cache hit should carry the caller's own correlation ID.");
    }

    [TestMethod]
    public async Task Registration_ConsumerHandler_RunsOnTheLibraryClient()
    {
        // Arrange
        var stub = new StubPrimaryHandler().ThenJson("""{"value":1}""");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpClientUtility(
            _ => { },
            client => client.AddHttpMessageHandler(() => new StampHeaderHandler("X-Consumer", "yes")));
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => stub));
        await using var provider = services.BuildServiceProvider();

        // Act
        await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.IsTrue(stub.CapturedHeaders.TryPeek(out var headers));
        Assert.AreEqual("yes", headers.GetValueOrDefault("X-Consumer"), "A handler added by the application should run on the library's client.");
    }

    [TestMethod]
    public async Task Registration_CalledTwice_DoesNotStackResilienceHandlers()
    {
        // Arrange: with one retry, a single pipeline makes 2 attempts; two stacked pipelines make 4.
        var stub = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
        var services = new ServiceCollection();
        services.AddLogging();
        void Configure(HttpClientUtilityOptions options)
        {
            options.EnableResilience = true;
            options.ResilienceOptions.MaxRetryAttempts = 1;
            options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(1);
            options.ResilienceOptions.CircuitBreakerThreshold = 50;
        }

        services.AddHttpClientUtility(Configure);
        services.AddHttpClientUtility(Configure);
        services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => stub));
        await using var provider = services.BuildServiceProvider();

        // Act
        await SendInNewScopeAsync(provider, NewRequest());

        // Assert
        Assert.AreEqual(2, stub.CallCount);
    }

    private sealed class StampHeaderHandler(string name, string value) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.TryAddWithoutValidation(name, value);
            return base.SendAsync(request, cancellationToken);
        }
    }

    [TestMethod]
    public async Task Caching_RequestWithoutCacheDuration_IsNotCached()
    {
        // Arrange: caching is enabled for the app, but the request does not opt in.
        var stub = new StubPrimaryHandler()
            .ThenJson("""{"value":1}""")
            .ThenJson("""{"value":2}""");
        await using var provider = BuildProvider(stub, options => options.EnableCaching = true);

        // Act
        await SendInNewScopeAsync(provider, new HttpRequestResult<Item> { RequestPath = Url });
        var second = await SendInNewScopeAsync(provider, new HttpRequestResult<Item> { RequestPath = Url });

        // Assert
        Assert.AreEqual(2, stub.CallCount, "Enabling caching must not cache requests that did not set CacheDurationMinutes.");
        Assert.AreEqual(2, second.ResponseResults?.Value);
    }

    [TestMethod]
    public async Task Caching_PostsWithDifferentBodies_BothReachTheBackend()
    {
        // Arrange: caching is on and both requests ask for it, as they would with the default duration.
        var stub = new StubPrimaryHandler()
            .ThenJson("""{"value":1}""")
            .ThenJson("""{"value":2}""");
        await using var provider = BuildProvider(stub, options => options.EnableCaching = true);
        HttpRequestResult<Item> NewPost(int value) => new()
        {
            RequestPath = Url,
            RequestMethod = HttpMethod.Post,
            RequestBody = new StringContent($$"""{"value":{{value}}}""", System.Text.Encoding.UTF8, "application/json"),
            CacheDurationMinutes = 5,
        };

        // Act
        var first = await SendInNewScopeAsync(provider, NewPost(1));
        var second = await SendInNewScopeAsync(provider, NewPost(2));

        // Assert
        Assert.AreEqual(2, stub.CallCount, "A POST has side effects and must never be answered from the cache.");
        Assert.AreEqual(1, first.ResponseResults?.Value);
        Assert.AreEqual(2, second.ResponseResults?.Value, "The second POST must get its own response, not the first one's.");
    }

    [TestMethod]
    [DataRow("PUT")]
    [DataRow("PATCH")]
    [DataRow("DELETE")]
    public async Task Caching_UnsafeMethod_IsNeverCached(string method)
    {
        // Arrange
        var stub = new StubPrimaryHandler()
            .ThenJson("""{"value":1}""")
            .ThenJson("""{"value":2}""");
        await using var provider = BuildProvider(stub, options => options.EnableCaching = true);
        HttpRequestResult<Item> NewRequestFor() => new()
        {
            RequestPath = Url,
            RequestMethod = new HttpMethod(method),
            CacheDurationMinutes = 5,
        };

        // Act
        await SendInNewScopeAsync(provider, NewRequestFor());
        var second = await SendInNewScopeAsync(provider, NewRequestFor());

        // Assert
        Assert.AreEqual(2, stub.CallCount, $"{method} must reach the backend every time.");
        Assert.AreEqual(2, second.ResponseResults?.Value);
    }

    [TestMethod]
    public async Task Caching_ConcurrentMisses_MakeOneBackendCall()
    {
        // Arrange
        var stub = new StubPrimaryHandler { Delay = TimeSpan.FromMilliseconds(200) }.ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(stub, options => options.EnableCaching = true);

        // Act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendInNewScopeAsync(provider, NewRequest(cacheMinutes: 5))));

        // Assert
        Assert.AreEqual(1, stub.CallCount, "Concurrent misses for the same key should share one backend call.");
        Assert.IsTrue(results.All(r => r.ResponseResults?.Value == 1));
    }
}
