using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace WebSpark.HttpClientUtility.Test.Pipeline;

/// <summary>
/// Primary (innermost) handler for tests that drive a real <see cref="HttpClient"/> pipeline.
/// Returns scripted responses in order (the last one repeats) and records what reached the wire.
/// </summary>
internal sealed class StubPrimaryHandler : HttpMessageHandler
{
    private readonly ConcurrentQueue<Func<HttpResponseMessage>> _scripted = new();
    private Func<HttpResponseMessage> _last = static () => new HttpResponseMessage(HttpStatusCode.OK);
    private int _callCount;

    /// <summary>Number of requests that reached the wire.</summary>
    public int CallCount => Volatile.Read(ref _callCount);

    /// <summary>Request headers captured per call, in arrival order.</summary>
    public ConcurrentQueue<Dictionary<string, string>> CapturedHeaders { get; } = new();

    /// <summary>Delay applied before each response, to make overlapping calls overlap.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    public StubPrimaryHandler Then(Func<HttpResponseMessage> response)
    {
        _scripted.Enqueue(response);
        _last = response;
        return this;
    }

    public StubPrimaryHandler ThenStatus(HttpStatusCode status) =>
        Then(() => new HttpResponseMessage(status) { Content = new StringContent(string.Empty) });

    public StubPrimaryHandler ThenJson(string json) =>
        Then(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _callCount);
        CapturedHeaders.Enqueue(request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase));

        if (Delay > TimeSpan.Zero)
        {
            await Task.Delay(Delay, cancellationToken).ConfigureAwait(false);
        }

        var factory = _scripted.TryDequeue(out var next) ? next : _last;
        var response = factory();
        response.RequestMessage = request;
        return response;
    }
}

/// <summary>
/// Response content that records whether HttpClient buffered it into memory or handed its stream
/// straight to the reader, and whether it was disposed.
/// </summary>
internal sealed class BufferingProbeContent : HttpContent
{
    private readonly byte[] _payload;

    public BufferingProbeContent(string json)
    {
        _payload = Encoding.UTF8.GetBytes(json);
        Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        Headers.ContentLength = _payload.Length;
    }

    /// <summary>True when the whole body was copied into a buffer.</summary>
    public bool WasBuffered { get; private set; }

    /// <summary>True when a reader received the body stream directly.</summary>
    public bool WasStreamed { get; private set; }

    public bool WasDisposed { get; private set; }

    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
    {
        WasBuffered = true;
        return stream.WriteAsync(_payload, 0, _payload.Length);
    }

    protected override Task<Stream> CreateContentReadStreamAsync()
    {
        WasStreamed = true;
        return Task.FromResult<Stream>(new MemoryStream(_payload, writable: false));
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _payload.Length;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        WasDisposed = true;
        base.Dispose(disposing);
    }
}
