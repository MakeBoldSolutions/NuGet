using System.Collections.Concurrent;
using System.Net;
#if NET11_0_OR_GREATER
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
#endif
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging.Abstractions;
using Polly;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.ClientService;
using WebSpark.HttpClientUtility.OpenTelemetry;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.Test.Pipeline;

/// <summary>
/// Retry safety, isolation, timeouts and failure reporting, observed at the wire through the
/// library's real registration.
/// </summary>
[TestClass]
public class ResiliencePipelineTests
{
    private const string Url = "https://api.test.local/items";

    public sealed class Item
    {
        public int Value { get; set; }
    }

    private static ServiceProvider BuildProvider(
        HttpMessageHandler network,
        Action<HttpClientUtilityOptions> configure,
        Action<IHttpClientBuilder>? client = null,
        Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClientUtility(configure, client);
        extra?.Invoke(services);
        services.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => network));
        return services.BuildServiceProvider();
    }

    private static void FastRetries(HttpClientUtilityOptions options)
    {
        options.EnableResilience = true;
        options.ResilienceOptions.RetryDelay = TimeSpan.FromMilliseconds(1);
        options.ResilienceOptions.CircuitBreakerThreshold = 100;
    }

    private static async Task<HttpRequestResult<Item>> SendAsync(ServiceProvider provider, HttpRequestResult<Item>? request = null, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>()
            .HttpSendRequestResultAsync(request ?? new() { RequestPath = Url }, ct: ct);
    }

    [TestMethod]
    [DataRow("POST", false, 1)]
    [DataRow("PUT", false, 1)]
    [DataRow("PATCH", false, 1)]
    [DataRow("DELETE", false, 1)]
    [DataRow("GET", false, 4)]
    [DataRow("HEAD", false, 4)]
    [DataRow("POST", true, 4)]
    public async Task Retry_ByMethod_OnlyReplaysUnsafeMethodsWhenAllowed(string method, bool retryUnsafe, int expectedCalls)
    {
        foreach (var standard in new[] { false, true })
        {
            var network = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
            await using var provider = BuildProvider(network, o =>
            {
                FastRetries(o);
                o.ResilienceOptions.RetryUnsafeHttpMethods = retryUnsafe;
                if (standard)
                {
                    o.UseStandardResilience();
                }
            });

            await SendAsync(provider, new() { RequestPath = Url, RequestMethod = new HttpMethod(method) });

            Assert.AreEqual(expectedCalls, network.CallCount, $"standard handler: {standard}");
        }
    }

    [TestMethod]
    public async Task CircuitBreaker_OneHostDown_OtherHostsStillReached()
    {
        var network = new FuncHandler((r, _) => Task.FromResult(
            r.RequestUri!.Host == "down.test" ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : Json(1)));
        await using var provider = BuildProvider(network, o =>
        {
            o.EnableResilience = true;
            o.ResilienceOptions.MaxRetryAttempts = 0;
            o.ResilienceOptions.CircuitBreakerThreshold = 2;
        });

        HttpRequestResult<Item> down = null!;
        for (var i = 0; i < 3; i++)
        {
            down = await SendAsync(provider, new() { RequestPath = "https://down.test/" });
        }

        var healthy = await SendAsync(provider, new() { RequestPath = "https://healthy.test/" });

        Assert.AreEqual(HttpFailureKind.CircuitOpen, down.FailureKind);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, healthy.StatusCode);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AttemptTimeout_FirstAttemptHangs_IsRetried(bool standard)
    {
        var calls = 0;
        var network = new FuncHandler(async (_, ct) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                await Task.Delay(Timeout.Infinite, ct);
            }

            return Json(7);
        });
        await using var provider = BuildProvider(network, o =>
        {
            FastRetries(o);
            o.ResilienceOptions.AttemptTimeout = TimeSpan.FromMilliseconds(200);
            if (standard)
            {
                o.UseStandardResilience();
            }
        });

        var result = await SendAsync(provider);

        Assert.AreEqual(7, result.ResponseResults?.Value);
        Assert.AreEqual(1, result.RequestContext["RetryCount"]);
        Assert.AreEqual(HttpFailureKind.None, result.FailureKind);
    }

    [TestMethod]
    public async Task StandardResilience_CallerConfiguration_IsApplied()
    {
        var network = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
        await using var provider = BuildProvider(network, o =>
        {
            FastRetries(o);
            o.UseStandardResilience(s => s.Retry.MaxRetryAttempts = 1);
        });

        await SendAsync(provider);

        Assert.AreEqual(2, network.CallCount);
    }

    [TestMethod]
    public async Task StandardResilience_ZeroRetries_SendsOnce()
    {
        var network = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable);
        await using var provider = BuildProvider(network, o =>
        {
            o.ResilienceOptions.MaxRetryAttempts = 0;
            o.UseStandardResilience();
        });

        await SendAsync(provider);

        Assert.AreEqual(1, network.CallCount);
    }

    [TestMethod]
    public void AttemptTimeout_NotPositive_IsRejectedAtRegistration()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ServiceCollection().AddHttpClientUtility(o =>
        {
            o.EnableResilience = true;
            o.ResilienceOptions.AttemptTimeout = TimeSpan.Zero;
        }));
    }

    [TestMethod]
    public async Task FailureKind_AttemptTimeout_Is504()
    {
        await using var provider = BuildProvider(Hang(), o =>
        {
            o.EnableResilience = true;
            o.ResilienceOptions.MaxRetryAttempts = 0;
            o.ResilienceOptions.AttemptTimeout = TimeSpan.FromMilliseconds(100);
        });

        var result = await SendAsync(provider);

        Assert.AreEqual(HttpFailureKind.Timeout, result.FailureKind);
        Assert.AreEqual(HttpStatusCode.GatewayTimeout, result.StatusCode);
    }

    [TestMethod]
    public async Task FailureKind_ClientTimeout_Is504()
    {
        await using var provider = BuildProvider(Hang(), _ => { }, c => c.ConfigureHttpClient(h => h.Timeout = TimeSpan.FromMilliseconds(100)));

        var result = await SendAsync(provider);

        Assert.AreEqual(HttpFailureKind.Timeout, result.FailureKind);
        Assert.AreEqual(HttpStatusCode.GatewayTimeout, result.StatusCode);
    }

    [TestMethod]
    public async Task FailureKind_CallerCancels_IsCanceledNotTimeout()
    {
        await using var provider = BuildProvider(Hang(), _ => { });
        using var cts = new CancellationTokenSource(100);

        var result = await SendAsync(provider, ct: cts.Token);

        Assert.AreEqual(HttpFailureKind.Canceled, result.FailureKind);
        Assert.IsFalse(result.IsSuccessStatusCode);
    }

    [TestMethod]
    public async Task FailureKind_BodyStallsPastClientTimeout_IsTimeout()
    {
        var network = new FuncHandler((_, _) => Task.FromResult(new HttpResponseMessage { Content = new StallingContent() }));
        await using var provider = BuildProvider(network, _ => { }, c => c.ConfigureHttpClient(h => h.Timeout = TimeSpan.FromMilliseconds(200)));
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var result = await SendAsync(provider, ct: guard.Token);

        Assert.AreEqual(HttpFailureKind.Timeout, result.FailureKind);
    }

    [TestMethod]
    public async Task FailureKind_ConnectionFails_Is503Connection()
    {
        await using var provider = BuildProvider(new FuncHandler((_, _) => throw new HttpRequestException("refused")), _ => { });

        var result = await SendAsync(provider);

        Assert.AreEqual(HttpFailureKind.Connection, result.FailureKind);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, result.StatusCode);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.NotFound, "", HttpFailureKind.HttpStatus)]
    [DataRow(HttpStatusCode.OK, "not json", HttpFailureKind.InvalidResponse)]
    [DataRow(HttpStatusCode.OK, """{"value":1}""", HttpFailureKind.None)]
    [DataRow(HttpStatusCode.NoContent, "", HttpFailureKind.None)]
    public async Task FailureKind_ServerAnswered_DescribesTheAnswer(HttpStatusCode status, string body, HttpFailureKind expected)
    {
        var network = new StubPrimaryHandler().Then(() => new HttpResponseMessage(status) { Content = new StringContent(body) });
        await using var provider = BuildProvider(network, o => o.EnableCaching = true);

        foreach (var cacheMinutes in new[] { 0, 5 })
        {
            var result = await SendAsync(provider, new() { RequestPath = Url, CacheDurationMinutes = cacheMinutes });

            Assert.AreEqual(expected, result.FailureKind);
            Assert.AreEqual(status, result.StatusCode);
            Assert.AreEqual(expected == HttpFailureKind.None, result.ErrorList.Count == 0, string.Join(';', result.ErrorList));
        }
    }

    [TestMethod]
    public async Task Authentication_RetryHandlerAddedByCaller_RefreshesCredentialsOnEachAttempt()
    {
        var tokens = new ConcurrentQueue<string>();
        var network = new FuncHandler((r, _) =>
        {
            tokens.Enqueue(r.Headers.Authorization!.Parameter!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        var issued = 0;
        var auth = new BearerTokenAuthenticationProvider(
            _ => Task.FromResult($"t{++issued}"),
            NullLogger<BearerTokenAuthenticationProvider>.Instance,
            tokenExpiryDuration: TimeSpan.FromMilliseconds(1));
        await using var provider = BuildProvider(network, _ => { }, c => c.AddResilienceHandler("app", p => p.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromMilliseconds(30),
            UseJitter = false,
        })));

        await SendAsync(provider, new() { RequestPath = Url, AuthenticationProvider = auth });

        CollectionAssert.AreEqual(new[] { "t1", "t2", "t3" }, tokens.ToArray());
    }

    [TestMethod]
    public async Task HttpClientService_UsesTheLibraryClient_SoResilienceAndHandlersApply()
    {
        var network = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable).ThenJson("""{"Value":3}""");
        await using var provider = BuildProvider(network, FastRetries, c => c.ConfigureHttpClient(h => h.DefaultRequestHeaders.Add("X-App", "yes")));
        await using var scope = provider.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<IHttpClientService>().GetAsync<Item>(new Uri(Url), CancellationToken.None);

        Assert.AreEqual(3, result.Content?.Value);
        Assert.AreEqual(2, network.CallCount);
        Assert.IsTrue(network.CapturedHeaders.All(h => h.GetValueOrDefault("X-App") == "yes"));
    }

    [TestMethod]
    public async Task OpenTelemetryWrapper_AfterAddHttpClientUtility_KeepsThePipeline()
    {
        var network = new StubPrimaryHandler().ThenStatus(HttpStatusCode.ServiceUnavailable).ThenJson("""{"value":1}""");
        await using var provider = BuildProvider(network, FastRetries, null, s => s.AddWebSparkHttpRequestResultServiceWithOpenTelemetry());

        var result = await SendAsync(provider, new()
        {
            RequestPath = Url,
            AuthenticationProvider = new BearerTokenAuthenticationProvider("t", NullLogger<BearerTokenAuthenticationProvider>.Instance),
        });

        Assert.AreEqual(HttpStatusCode.OK, result.StatusCode);
        Assert.AreEqual(2, network.CallCount);
        Assert.IsTrue(network.CapturedHeaders.All(h => h.GetValueOrDefault("Authorization") == "Bearer t"));
    }

    [TestMethod]
    [DataRow("application/xml", "application/xml; charset=utf-8")]
    [DataRow("application/x-www-form-urlencoded", "application/x-www-form-urlencoded; charset=utf-8")]
    [DataRow(null, "application/json")]
    public async Task RequestBody_ContentType_IsTheCallersChoice(string? mediaType, string expected)
    {
        string? sent = null;
        var network = new FuncHandler((r, _) =>
        {
            sent = r.Content!.Headers.ContentType!.ToString();
            return Task.FromResult(Json(1));
        });
        await using var provider = BuildProvider(network, _ => { });

        await SendAsync(provider, new()
        {
            RequestPath = Url,
            RequestMethod = HttpMethod.Post,
            RequestBody = mediaType is null ? new StringContent("{}") : new StringContent("x", System.Text.Encoding.UTF8, mediaType),
        });

        Assert.AreEqual(expected, sent);
    }

#if NET11_0_OR_GREATER // The only target that references the ASP.NET Core and hosting packages
    [TestMethod]
    public void Configuration_HostBuilders_BindTheResilienceSection()
    {
        var settings = new Dictionary<string, string?> { ["HttpRequestResultPollyOptions:MaxRetryAttempts"] = "7" };
        var web = WebApplication.CreateSlimBuilder();
        web.Configuration.AddInMemoryCollection(settings);
        var host = Host.CreateApplicationBuilder();
        host.Configuration.AddInMemoryCollection(settings);

        foreach (var services in new[] { web.Services, host.Services })
        {
            services.AddHttpClientUtility();
            using var provider = services.BuildServiceProvider();
            Assert.AreEqual(7, provider.GetRequiredService<HttpClientUtilityOptions>().ResilienceOptions.MaxRetryAttempts);
        }
    }
#endif

    private static FuncHandler Hang() => new(async (_, ct) =>
    {
        await Task.Delay(Timeout.Infinite, ct);
        return new HttpResponseMessage();
    });

    private static HttpResponseMessage Json(int value) => new() { Content = new StringContent($$"""{"value":{{value}}}""") };

    private sealed class FuncHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private sealed class StallingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.Delay(Timeout.Infinite);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken) => Task.Delay(Timeout.Infinite, cancellationToken);

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => Never(cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        private static async Task<Stream> Never(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return Stream.Null;
        }
    }
}
