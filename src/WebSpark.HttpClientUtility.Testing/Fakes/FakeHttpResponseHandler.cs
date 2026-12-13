using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;

namespace WebSpark.HttpClientUtility.Testing.Fakes;

/// <summary>
/// Fake HTTP message handler for testing HTTP requests without making actual network calls.
/// Allows configuring responses based on request patterns.
/// </summary>
/// <remarks>
/// Every response gets its own copy of the configured content, so callers may dispose responses
/// (as <c>WebSpark.HttpClientUtility</c> does) and the same configuration can answer again.
/// The handler is safe to use from concurrent requests.
/// </remarks>
public class FakeHttpResponseHandler : HttpMessageHandler
{
    private readonly object _gate = new();
    private readonly List<ResponseConfiguration> _configurations = new();
    private readonly List<HttpRequestMessage> _requests = new();

    /// <summary>
    /// Gets a snapshot of the requests that have been sent through this handler.
    /// </summary>
    public IReadOnlyList<HttpRequestMessage> Requests
    {
        get
        {
            lock (_gate)
            {
                return _requests.ToArray();
            }
        }
    }

    /// <summary>
    /// Configure a response for requests matching a specific pattern.
    /// </summary>
    /// <param name="requestPath">The request path to match (can be partial)</param>
    /// <returns>A fluent configuration builder</returns>
    public ResponseConfigurationBuilder ForRequest(string requestPath)
    {
        return new ResponseConfigurationBuilder(this, req => req.RequestUri?.AbsolutePath.Contains(requestPath) == true);
    }

    /// <summary>
    /// Configure a response for requests matching a predicate.
    /// </summary>
    /// <param name="predicate">The predicate to match requests</param>
    /// <returns>A fluent configuration builder</returns>
    public ResponseConfigurationBuilder ForRequest(Func<HttpRequestMessage, bool> predicate)
    {
        return new ResponseConfigurationBuilder(this, predicate);
    }

    /// <summary>
    /// Verify that a request was made matching the predicate.
    /// </summary>
    /// <param name="predicate">The predicate to match</param>
    /// <param name="times">Expected number of times (null for at least once)</param>
    public void VerifyRequest(Func<HttpRequestMessage, bool> predicate, Times? times = null)
    {
        var count = Requests.Count(predicate);

        if (times == null && count == 0)
        {
            throw new InvalidOperationException("Expected at least one matching request, but found none.");
        }

        if (times != null && !times.Matches(count))
        {
            throw new InvalidOperationException($"Expected {times}, but found {count} matching request(s).");
        }
    }

    /// <summary>
    /// Verify that a specific header was sent.
    /// </summary>
    /// <param name="headerName">The header name.</param>
    /// <param name="expectedValue">The expected header value.</param>
    public void VerifyHeader(string headerName, string expectedValue)
    {
        var matchingRequest = Requests.FirstOrDefault(r =>
            r.Headers.TryGetValues(headerName, out var values) && values.Contains(expectedValue));

        if (matchingRequest == null)
        {
            throw new InvalidOperationException($"Expected header '{headerName}: {expectedValue}' was not found in any request.");
        }
    }

    /// <summary>
    /// Verify the number of requests made to a specific path.
    /// </summary>
    /// <param name="path">The path to match (can be partial).</param>
    /// <param name="times">The expected number of requests.</param>
    public void VerifyRequestCount(string path, Times times)
    {
        ArgumentNullException.ThrowIfNull(times);

        var count = Requests.Count(r => r.RequestUri?.AbsolutePath.Contains(path) == true);

        if (!times.Matches(count))
        {
            throw new InvalidOperationException($"Expected {times} requests to '{path}', but found {count}.");
        }
    }

    /// <summary>
    /// Clear all recorded requests and configurations.
    /// </summary>
    public void Reset()
    {
        lock (_gate)
        {
            _requests.Clear();
            _configurations.Clear();
        }
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ResponseConfiguration? config;
        lock (_gate)
        {
            _requests.Add(request);

            var index = _configurations.FindIndex(c => c.Predicate(request));
            config = index >= 0 ? _configurations[index] : null;

            // Sequential responses: the next request that matches gets the next configuration.
            // The last configuration in a sequence keeps answering.
            if (config?.NextConfig != null)
            {
                _configurations[index] = config.NextConfig;
            }
        }

        if (config == null)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                RequestMessage = request,
                Content = new StringContent("No mock configuration found for this request")
            };
        }

        if (config.Delay.HasValue)
        {
            await Task.Delay(config.Delay.Value, cancellationToken).ConfigureAwait(false);
        }

        var response = new HttpResponseMessage(config.StatusCode)
        {
            RequestMessage = request,
            Content = await CreateContentAsync(config, cancellationToken).ConfigureAwait(false)
        };

        foreach (var header in config.Headers)
        {
            response.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return response;
    }

    /// <summary>
    /// Creates a fresh copy of the configured content, so disposing one response does not affect
    /// the next one.
    /// </summary>
    private static async Task<HttpContent?> CreateContentAsync(ResponseConfiguration config, CancellationToken cancellationToken)
    {
        var template = config.Content;
        if (template == null)
        {
            return null;
        }

        // The template is never handed to a caller, so it is still readable here.
        var body = await template.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var copy = new ByteArrayContent(body);
        foreach (var header in template.Headers)
        {
            copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return copy;
    }

    internal void AddConfiguration(ResponseConfiguration config)
    {
        lock (_gate)
        {
            _configurations.Add(config);
        }
    }

    /// <summary>
    /// Response configuration for a specific request pattern.
    /// </summary>
    public class ResponseConfiguration
    {
        /// <summary>Gets or sets which requests this configuration answers.</summary>
        public Func<HttpRequestMessage, bool> Predicate { get; set; } = _ => true;

        /// <summary>Gets or sets the response status code.</summary>
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

        /// <summary>Gets or sets the response content. Each response receives a copy.</summary>
        public HttpContent? Content { get; set; }

        /// <summary>Gets or sets the response headers.</summary>
        public Dictionary<string, string> Headers { get; set; } = new();

        /// <summary>Gets or sets a delay applied before responding.</summary>
        public TimeSpan? Delay { get; set; }

        /// <summary>Gets or sets the configuration that answers the next matching request.</summary>
        public ResponseConfiguration? NextConfig { get; set; }
    }

    /// <summary>
    /// Fluent builder for configuring responses.
    /// </summary>
    public class ResponseConfigurationBuilder
    {
        private readonly FakeHttpResponseHandler _handler;
        private readonly ResponseConfiguration _config;

        // The first configuration in a sequence is registered with the handler; later ones are
        // reached through NextConfig.
        private bool _registerOnRespond;

        internal ResponseConfigurationBuilder(FakeHttpResponseHandler handler, Func<HttpRequestMessage, bool> predicate)
            : this(handler, new ResponseConfiguration { Predicate = predicate }, registerOnRespond: true)
        {
        }

        private ResponseConfigurationBuilder(FakeHttpResponseHandler handler, ResponseConfiguration config, bool registerOnRespond)
        {
            _handler = handler;
            _config = config;
            _registerOnRespond = registerOnRespond;
        }

        /// <summary>
        /// Configure the response to return, serializing <paramref name="data"/> as JSON.
        /// </summary>
        /// <param name="statusCode">The response status code.</param>
        /// <param name="data">The response body, serialized as JSON; null for no body.</param>
        /// <returns>This builder.</returns>
        [RequiresUnreferencedCode("JSON serialization uses reflection. Pass HttpContent to RespondWith for trimmed or AOT test hosts.")]
        [RequiresDynamicCode("JSON serialization may require runtime code generation. Pass HttpContent to RespondWith for AOT test hosts.")]
        public ResponseConfigurationBuilder RespondWith(HttpStatusCode statusCode, object? data = null)
        {
            HttpContent? content = null;
            if (data != null)
            {
                var json = JsonSerializer.Serialize(data);
                content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            return Respond(statusCode, content);
        }

        /// <summary>
        /// Configure the response with custom content.
        /// </summary>
        /// <param name="statusCode">The response status code.</param>
        /// <param name="content">The response content. Each response receives a copy.</param>
        /// <returns>This builder.</returns>
        public ResponseConfigurationBuilder RespondWith(HttpStatusCode statusCode, HttpContent content)
        {
            return Respond(statusCode, content);
        }

        private ResponseConfigurationBuilder Respond(HttpStatusCode statusCode, HttpContent? content)
        {
            _config.StatusCode = statusCode;
            _config.Content = content;

            if (_registerOnRespond)
            {
                _registerOnRespond = false;
                _handler.AddConfiguration(_config);
            }

            return this;
        }

        /// <summary>
        /// Add a delay before returning the response.
        /// </summary>
        /// <param name="delay">The delay.</param>
        /// <returns>This builder.</returns>
        public ResponseConfigurationBuilder WithDelay(TimeSpan delay)
        {
            _config.Delay = delay;
            return this;
        }

        /// <summary>
        /// Add a header to the response.
        /// </summary>
        /// <param name="name">The header name.</param>
        /// <param name="value">The header value.</param>
        /// <returns>This builder.</returns>
        public ResponseConfigurationBuilder WithHeader(string name, string value)
        {
            _config.Headers[name] = value;
            return this;
        }

        /// <summary>
        /// Configure the response for the next matching request. Once a sequence is used up, its
        /// last response keeps answering.
        /// </summary>
        /// <returns>A builder for the next response in the sequence.</returns>
        public ResponseConfigurationBuilder ThenOnNextRequest()
        {
            var nextConfig = new ResponseConfiguration { Predicate = _config.Predicate };
            _config.NextConfig = nextConfig;
            return new ResponseConfigurationBuilder(_handler, nextConfig, registerOnRespond: false);
        }
    }
}

/// <summary>
/// Verification helper for specifying expected call counts.
/// </summary>
public class Times
{
    private readonly int? _exactCount;
    private readonly int? _minCount;
    private readonly int? _maxCount;

    private Times(int? exactCount, int? minCount, int? maxCount)
    {
        _exactCount = exactCount;
        _minCount = minCount;
        _maxCount = maxCount;
    }

    /// <summary>Exactly one call.</summary>
    public static Times Once() => new(1, null, null);

    /// <summary>Exactly <paramref name="count"/> calls.</summary>
    /// <param name="count">The expected count.</param>
    public static Times Exactly(int count) => new(count, null, null);

    /// <summary>One or more calls.</summary>
    public static Times AtLeastOnce() => new(null, 1, null);

    /// <summary><paramref name="count"/> or more calls.</summary>
    /// <param name="count">The minimum count.</param>
    public static Times AtLeast(int count) => new(null, count, null);

    /// <summary><paramref name="count"/> or fewer calls.</summary>
    /// <param name="count">The maximum count.</param>
    public static Times AtMost(int count) => new(null, null, count);

    /// <summary>Between <paramref name="min"/> and <paramref name="max"/> calls, inclusive.</summary>
    /// <param name="min">The minimum count.</param>
    /// <param name="max">The maximum count.</param>
    public static Times Between(int min, int max) => new(null, min, max);

    /// <summary>No calls.</summary>
    public static Times Never() => new(0, null, null);

    /// <summary>
    /// Returns whether <paramref name="actualCount"/> satisfies this expectation.
    /// </summary>
    /// <param name="actualCount">The observed count.</param>
    /// <returns>True when the count matches.</returns>
    public bool Matches(int actualCount)
    {
        if (_exactCount.HasValue)
        {
            return actualCount == _exactCount.Value;
        }

        if (_minCount.HasValue && actualCount < _minCount.Value)
        {
            return false;
        }

        if (_maxCount.HasValue && actualCount > _maxCount.Value)
        {
            return false;
        }

        return true;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        if (_exactCount.HasValue)
        {
            return $"exactly {_exactCount} time(s)";
        }

        if (_minCount.HasValue && _maxCount.HasValue)
        {
            return $"between {_minCount} and {_maxCount} time(s)";
        }

        if (_minCount.HasValue)
        {
            return $"at least {_minCount} time(s)";
        }

        if (_maxCount.HasValue)
        {
            return $"at most {_maxCount} time(s)";
        }

        return "any number of times";
    }
}
