using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.Crawler;

namespace WebSpark.HttpClientUtility.Test.Crawler;

/// <summary>Answers requests from a list of pages. Any other address is a 404.</summary>
internal sealed class FakeSite(bool followRedirects = false) : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _pages = new(StringComparer.Ordinal);

    public ConcurrentQueue<string> Requests { get; } = new();

    public FakeSite Page(string url, string html) =>
        Answer(url, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") });

    public FakeSite File(string url, string text, string type) =>
        Answer(url, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, type) });

    public FakeSite Redirect(string url, string to, HttpStatusCode status = HttpStatusCode.MovedPermanently) =>
        Answer(url, () => new HttpResponseMessage(status) { Headers = { Location = new Uri(to, UriKind.RelativeOrAbsolute) } });

    public FakeSite Status(string url, int status) => Answer(url, () => new HttpResponseMessage((HttpStatusCode)status));

    public FakeSite Answer(string url, Func<HttpResponseMessage> answer)
    {
        _pages[url] = answer;
        return this;
    }

    public ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddHttpClientCrawler();
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => this));
        foreach (var name in new[] { SiteLinkChecker.HttpClientName, WebSpark.HttpClientUtility.Crawler.ServiceCollectionExtensions.SiteCrawlerServiceKey })
        {
            services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => this);
        }

        return services.BuildServiceProvider();
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        while (true)
        {
            var url = request.RequestUri!.AbsoluteUri.Split('#')[0];
            Requests.Enqueue(url);
            var response = _pages.TryGetValue(url, out var page) ? page() : new HttpResponseMessage(HttpStatusCode.NotFound);
            response.RequestMessage = request;
            if (!followRedirects || response.Headers.Location is not { } location)
            {
                return Task.FromResult(response);
            }

            request = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri, location));
        }
    }

    protected override void Dispose(bool disposing)
    {
        // Shared by every client of a test
    }
}
