using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using WebSpark.HttpClientUtility.Authentication;
using WebSpark.HttpClientUtility.OpenTelemetry;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility.Test.Pipeline;

/// <summary>
/// One caller's data must not reach another, secrets must not reach logs or traces, and a failed
/// download must not look successful. All through the real pipeline; only the network is replaced.
/// </summary>
[TestClass]
public class DataProtectionTests
{
    private const string Url = "https://api.test.local/me";

    public sealed class Profile
    {
        public string? Owner { get; set; }
    }

    private static ServiceProvider BuildProvider(
        HttpMessageHandler network,
        Action<HttpClientUtilityOptions> configure,
        ILoggerProvider? logs = null,
        Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(b =>
        {
            b.SetMinimumLevel(LogLevel.Trace);
            if (logs is not null)
            {
                b.AddProvider(logs);
            }
        });
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClientUtility(configure);
        extra?.Invoke(services);
        services.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => network));
        return services.BuildServiceProvider();
    }

    private static async Task<HttpRequestResult<T>> SendAsync<T>(ServiceProvider provider, HttpRequestResult<T> request, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IHttpRequestResultService>().HttpSendRequestResultAsync(request, ct: ct);
    }

    private static HttpRequestResult<Profile> RequestAs(string user, bool useProvider, string? partition = null) => new()
    {
        RequestPath = Url,
        CacheDurationMinutes = 5,
        CachePartitionKey = partition,
        AuthenticationProvider = useProvider
            ? new BearerTokenAuthenticationProvider(user, NullLogger<BearerTokenAuthenticationProvider>.Instance)
            : null,
        RequestHeaders = useProvider ? [] : new() { ["authorization"] = "Bearer " + user },
    };

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Caching_TwoUsersSameUrl_NeverShareAResponse(bool useProvider)
    {
        var network = new EchoUserHandler();
        await using var provider = BuildProvider(network, o => o.EnableCaching = true);

        await SendAsync(provider, RequestAs("alice", useProvider));
        var bob = await SendAsync(provider, RequestAs("bob", useProvider));

        Assert.AreEqual("Bearer bob", bob.ResponseResults?.Owner);
        Assert.AreEqual(2, network.Calls);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Caching_PartitionKey_CachesPerPartition(bool useProvider)
    {
        var network = new EchoUserHandler();
        await using var provider = BuildProvider(network, o => o.EnableCaching = true);

        await SendAsync(provider, RequestAs("alice", useProvider, "alice"));
        var aliceAgain = await SendAsync(provider, RequestAs("alice", useProvider, "alice"));
        var bob = await SendAsync(provider, RequestAs("bob", useProvider, "bob"));

        Assert.AreEqual(true, aliceAgain.RequestContext["CacheHit"]);
        Assert.AreEqual("Bearer bob", bob.ResponseResults?.Owner);
        Assert.AreEqual(2, network.Calls);
    }

    [TestMethod]
    public async Task Logging_SecretsInUrlHeadersAndBody_NeverReachAnyLogLevel()
    {
        var logs = new RecordingLoggerProvider();
        await using var provider = BuildProvider(
            new EchoUserHandler(),
            o =>
            {
                o.EnableCaching = true;
                o.SensitiveQueryParameters.Add("shhh");
            },
            logs);
        var request = new HttpRequestResult<Profile>
        {
            RequestPath = Url + "?appid=LEAK1&api_key=LEAK2&shhh=LEAK3&city=Wichita",
            CacheDurationMinutes = 5,
            RequestHeaders = new() { ["X-Api-Key"] = "LEAK4" },
        };

        await SendAsync(provider, request);
        await SendAsync(provider, request);
        await SendAsync(provider, new HttpRequestResult<Profile>
        {
            RequestPath = Url,
            RequestMethod = HttpMethod.Post,
            RequestBody = new StringContent("""{"ssn":"LEAK5"}"""),
        });

        Assert.IsTrue(logs.Lines.Any(l => l.Contains("city=Wichita")), "Ordinary parameters should still be logged.");
        Assert.AreEqual(string.Empty, string.Join('\n', logs.Lines.Where(l => l.Contains("LEAK"))));
    }

    [TestMethod]
    public async Task Tracing_SecretInUrl_IsRedactedInEveryTag()
    {
        var tags = new ConcurrentQueue<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name.StartsWith("WebSpark.HttpClientUtility", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                foreach (var tag in a.TagObjects)
                {
                    tags.Enqueue($"{tag.Key}={tag.Value}");
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        await using var provider = BuildProvider(new EchoUserHandler(), _ => { }, null, s =>
        {
            s.AddWebSparkHttpRequestResultServiceWithOpenTelemetry();
            s.AddWebSparkHttpClientServiceWithOpenTelemetry();
        });

        await SendAsync(provider, new HttpRequestResult<Profile> { RequestPath = Url + "?appid=LEAK-TRACE" });
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WebSpark.HttpClientUtility.ClientService.IHttpClientService>()
            .GetAsync<Profile>(new Uri(Url + "?appid=LEAK-TRACE"), CancellationToken.None);

        Assert.IsTrue(tags.Any(t => t.Contains("appid=***REDACTED***")));
        Assert.IsFalse(tags.Any(t => t.Contains("LEAK-TRACE")));
        Assert.AreEqual(2, tags.Count(t => t.StartsWith("url.full=", StringComparison.Ordinal)));
        Assert.AreEqual(2, tags.Count(t => t == "http.request.method=GET"));
        Assert.AreEqual(2, tags.Count(t => t == "http.response.status_code=200"));
    }

    [TestMethod]
    [DataRow("https://x.test/a?appid=1&q=b", "https://x.test/a?appid=***REDACTED***&q=b")]
    [DataRow("https://x.test/a?api%5Fkey=1", "https://x.test/a?api%5Fkey=***REDACTED***")]
    [DataRow("https://x.test/a?token=a=b", "https://x.test/a?token=***REDACTED***")]
    [DataRow("https://u:p@x.test/a", "https://x.test/a")]
    [DataRow("https://x.test?redirect=u@h", "https://x.test?redirect=u@h")]
    [DataRow("https://x.test/cb#access_token=1", "https://x.test/cb")]
    [DataRow("/relative?apikey=1&page=2", "/relative?apikey=***REDACTED***&page=2")]
    [DataRow("https://x.test/a?flag&q=1", "https://x.test/a?flag&q=1")]
    public void SanitizeUrl_RemovesSecretsAndKeepsTheRest(string url, string expected) =>
        Assert.AreEqual(expected, LoggingUtility.SanitizeUrl(url));

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Body_ConnectionLostWhileReading_IsNotSuccess(bool overStreamingThreshold)
    {
        await using var provider = BuildProvider(
            new BodyHandler(() => new BrokenStream(_ => throw new HttpRequestException("connection lost")), overStreamingThreshold), _ => { });

        var result = await SendAsync(provider, new HttpRequestResult<Profile> { RequestPath = Url });

        Assert.IsFalse(result.IsSuccessStatusCode, $"Status was {result.StatusCode}.");
        Assert.AreNotEqual(0, result.ErrorList.Count);
    }

    [TestMethod]
    public async Task Body_CallerCancelsWhileReading_IsNotSuccess()
    {
        await using var provider = BuildProvider(
            new BodyHandler(() => new BrokenStream(ct => Task.Delay(Timeout.Infinite, ct)), false), _ => { });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var result = await SendAsync(provider, new HttpRequestResult<Profile> { RequestPath = Url }, cts.Token);

        Assert.IsFalse(result.IsSuccessStatusCode, $"Status was {result.StatusCode}.");
    }

    private sealed class EchoUserHandler : HttpMessageHandler
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent($$"""{"owner":"{{request.Headers.Authorization}}"}"""),
            });
        }
    }

    private sealed class BodyHandler(Func<Stream> body, bool large) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = new StreamContent(body());
            content.Headers.ContentLength = large ? 20_000_000 : 1000;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = content });
        }
    }

    /// <summary>Delivers the start of a JSON body, then fails or stalls.</summary>
    private sealed class BrokenStream(Func<CancellationToken, Task> then) : Stream
    {
        private bool _started;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_started)
            {
                await then(cancellationToken);
            }

            _started = true;
            "{"u8.CopyTo(buffer.Span);
            return 1;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Dispose() { }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");
    }
}
