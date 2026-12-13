using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Xml.Linq;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.RequestResult;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// View model representing the results of a crawl operation
/// </summary>
public class CrawlDomainViewModel
{
    /// <summary>
    /// Collection of crawl results from the operation
    /// </summary>
    public ICollection<CrawlResult> CrawlResults { get; set; } = [];

    /// <summary>
    /// Indicates if the crawler is currently running
    /// </summary>
    public bool IsCrawling { get; set; }

    /// <summary>
    /// Maximum number of pages crawled or to be crawled
    /// </summary>
    public int MaxPagesCrawled { get; set; } = 500;

    /// <summary>
    /// XML content of the generated sitemap
    /// </summary>
    public string Sitemap { get; set; } = string.Empty;

    /// <summary>
    /// The starting URL for the crawl operation
    /// </summary>
    public string StartPath { get; set; } = string.Empty;
}

/// <summary>
/// Implementation of the ISiteCrawler interface with SignalR support for real-time updates
/// </summary>
public class SiteCrawler : ISiteCrawler
{
    private readonly IHubContext<CrawlHub> _hubContext;
    private readonly IHttpRequestResultService _httpClientService;
    private readonly ILogger<SiteCrawler> _logger;
    private readonly RobotsTxtParser _robotsTxtParser;
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>
    /// Hub context for real-time communication with clients
    /// </summary>
    public IHubContext<CrawlHub> HubContext => _hubContext;

    /// <summary>
    /// HTTP request service used for making requests
    /// </summary>
    public IHttpRequestResultService Service => _httpClientService;

    /// <summary>
    /// Logger for recording events and errors
    /// </summary>
    public ILogger<SiteCrawler> Logger => _logger;

    /// <summary>
    /// Initializes a new instance of the SiteCrawler
    /// </summary>
    public SiteCrawler(
        IHubContext<CrawlHub> hubContext,
        IHttpRequestResultService httpClientService,
        IHttpClientFactory httpClientFactory,
        ILogger<SiteCrawler> logger)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _httpClientService = httpClientService ?? throw new ArgumentNullException(nameof(httpClientService));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _robotsTxtParser = new RobotsTxtParser(httpClientFactory, "HttpClientCrawler/1.0", logger);
    }

    /// <summary>
    /// Public constructor for SiteCrawler
    /// </summary>
    /// <param name="hubContext">Hub context for real-time communication</param>
    /// <param name="service">HTTP request service</param>
    /// <param name="logger">Logger for recording events and errors</param>
    public SiteCrawler(IHubContext<CrawlHub> hubContext, IHttpRequestResultService service, ILogger<SiteCrawler> logger)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _httpClientService = service ?? throw new ArgumentNullException(nameof(service));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Create a default HttpClientFactory if none is provided
        _httpClientFactory = new DefaultHttpClientFactory();
        _robotsTxtParser = new RobotsTxtParser(_httpClientFactory, "HttpClientCrawler/1.0", logger);
    }

    /// <summary>
    /// Crawls a single page and returns the result.
    /// </summary>
    /// <param name="url">The URL to crawl</param>
    /// <param name="depth">Current depth in the crawl hierarchy</param>
    /// <param name="userAgent">User agent string to use for the request</param>
    /// <param name="ct">Cancellation token to stop the operation</param>
    /// <returns>A CrawlResult containing information about the crawled page</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Suppressed at IHttpRequestResultService interface boundary")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Suppressed at IHttpRequestResultService interface boundary")]
    private async Task<CrawlResult> CrawlPageAsync(string url, int depth, string userAgent, CancellationToken ct = default)
    {
        var crawlRequest = new CrawlResult
        {
            CacheDurationMinutes = 0,
            RequestPath = url,
            Iteration = depth,
            Depth = depth
        };

        try
        {
            if (!string.IsNullOrEmpty(userAgent))
            {
                crawlRequest.RequestHeaders ??= [];
                crawlRequest.RequestHeaders["User-Agent"] = userAgent;
            }

            var response = await _httpClientService.HttpSendRequestResultAsync((HttpRequestResult<string>)crawlRequest, ct: ct).ConfigureAwait(false);
            crawlRequest = new CrawlResult(response)
            {
                Depth = depth,
                FoundUrl = url
            };
        }
        catch (HttpRequestException ex)
        {
            crawlRequest.StatusCode = ex.StatusCode ?? HttpStatusCode.ServiceUnavailable;
            _logger.LogWarning("HttpRequestException accessing page: {Url}. StatusCode: {StatusCode}. Exception: {Message}",
                LoggingUtility.SanitizeUrl(url), crawlRequest.StatusCode, ex.Message);
            crawlRequest.Errors.Add($"HTTP error: {ex.Message}");
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            crawlRequest.StatusCode = HttpStatusCode.RequestTimeout;
            _logger.LogWarning("Timeout accessing page: {Url}. Exception: {Message}", LoggingUtility.SanitizeUrl(url), ex.Message);
            crawlRequest.Errors.Add($"Timeout error: {ex.Message}");
        }
        catch (Exception ex)
        {
            crawlRequest.StatusCode = HttpStatusCode.InternalServerError;
            _logger.LogError(ex, "Exception accessing page: {Url}", LoggingUtility.SanitizeUrl(url));
            crawlRequest.Errors.Add($"General error: {ex.Message}");
        }

        return crawlRequest;
    }

    /// <summary>
    /// Enqueues new links to be crawled.
    /// </summary>
    private void EnqueueNewLinks(
        CrawlResult crawlResult,
        ConcurrentQueue<(string Url, int Depth)> linksToCrawl,
        ConcurrentDictionary<string, CrawlResult> crawlResults,
        CrawlerOptions options)
    {
        if (crawlResult?.CrawlLinks == null)
        {
            return;
        }

        foreach (var crawlLink in crawlResult.CrawlLinks)
        {
            try
            {
                var normalizedLink = NormalizeUrl(crawlLink);

                // Skip if already crawled or in queue, or if depth would exceed max
                if (string.IsNullOrEmpty(normalizedLink) ||
                    crawlResults.ContainsKey(normalizedLink) ||
                    linksToCrawl.Any(item => item.Url == normalizedLink) ||
                    crawlResult.Depth >= options.MaxDepth)
                {
                    continue;
                }

                // Check robots.txt if enabled
                if (options.RespectRobotsTxt && !_robotsTxtParser.IsAllowed(normalizedLink))
                {
                    _logger.LogInformation("Skipping {Url} - disallowed by robots.txt", LoggingUtility.SanitizeUrl(normalizedLink));
                    continue;
                }

                linksToCrawl.Enqueue((normalizedLink, crawlResult.Depth + 1));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error processing link: {Link}", LoggingUtility.SanitizeUrl(crawlLink));
            }
        }
    }

    /// <summary>
    /// Generates the sitemap XML string from the given URLs.
    /// </summary>
    private static string GenerateSitemapXml(IEnumerable<string> urls)
    {
        if (urls == null || !urls.Any())
        {
            return string.Empty;
        }

        try
        {
            // Define the namespace for the sitemap
            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

            // Create the sitemap document with the namespace defined only at the root level
            var sitemap = new XDocument(
                new XDeclaration("1.0", "utf-8", "yes"),
                new XElement(ns + "urlset",
                    urls.Select(url => new XElement(ns + "url",
                        new XElement(ns + "loc", url),
                        new XElement(ns + "lastmod", DateTime.UtcNow.ToString("yyyy-MM-dd")),
                        new XElement(ns + "changefreq", "weekly"),
                        new XElement(ns + "priority", "0.5")))));

            return sitemap.ToString();
        }
        catch (Exception ex)
        {
            // Log but don't throw
            Console.WriteLine($"Error generating sitemap: {ex.Message}");
            return string.Empty;
        }
    }

    /// <summary>
    /// Normalizes URLs to avoid duplicates caused by case sensitivity or trailing slashes.
    /// </summary>
    private static string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return uri.GetLeftPart(UriPartial.Path).TrimEnd('/').ToLowerInvariant() + uri.Query;
            }
            return url.Trim().TrimEnd('/').ToLowerInvariant();
        }
        catch
        {
            return url.Trim().TrimEnd('/').ToLowerInvariant();
        }
    }

    /// <summary>
    /// Sends real-time updates to connected clients via SignalR.
    /// </summary>
    /// <param name="message">The message to send to clients</param>
    /// <param name="ct">Cancellation token to stop the operation</param>
    /// <returns>A task representing the asynchronous operation</returns>
    private async Task NotifyClientsAsync(string message, CancellationToken ct)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("UrlFound", message, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notification to clients");
        }
    }

    /// <summary>
    /// Adds a delay between requests to avoid overloading the server
    /// </summary>
    /// <param name="requestDelayMs">Delay duration in milliseconds</param>
    /// <param name="ct">Cancellation token to stop the operation</param>
    /// <returns>A task representing the asynchronous operation</returns>
    private static async Task DelayRequestAsync(int requestDelayMs, CancellationToken ct)
    {
        if (requestDelayMs > 0)
        {
            await Task.Delay(requestDelayMs, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Crawls a website starting from the given URL and returns the CrawlDomainViewModel.
    /// </summary>
    /// <param name="startUrl">The URL to start crawling from</param>
    /// <param name="options">Options that control the crawling behavior</param>
    /// <param name="ct">Cancellation token to stop the crawling process</param>
    /// <returns>A view model containing the crawl results and sitemap</returns>
    /// <exception cref="ArgumentException">Thrown when the start URL is null or empty</exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled</exception>
    public async Task<CrawlDomainViewModel> CrawlAsync(string startUrl, CrawlerOptions options, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(startUrl))
        {
            throw new ArgumentException("Start URL cannot be null or empty", nameof(startUrl));
        }

        options ??= new CrawlerOptions();

        var linksToCrawl = new ConcurrentQueue<(string Url, int Depth)>();
        var crawlResults = new ConcurrentDictionary<string, CrawlResult>();
        var viewModel = new CrawlDomainViewModel
        {
            StartPath = startUrl,
            MaxPagesCrawled = options.MaxPages,
            IsCrawling = true
        };

        try
        {
            // Process robots.txt first if enabled
            if (options.RespectRobotsTxt)
            {
                await _robotsTxtParser.ProcessRobotsTxtAsync(startUrl, ct).ConfigureAwait(false);
            }

            // Try to discover URLs from sitemap.xml and RSS feeds
            if (options.DiscoverFromSitemapAndRss)
            {
                await DiscoverUrlsFromSitemapAndRssAsync(startUrl, linksToCrawl, crawlResults, ct).ConfigureAwait(false);
            }

            // Add the start URL to the queue
            linksToCrawl.Enqueue((NormalizeUrl(startUrl), 1));

            // Start crawling
            while (linksToCrawl.TryDequeue(out var item) &&
                   crawlResults.Count < options.MaxPages &&
                   !ct.IsCancellationRequested)
            {
                var (link, depth) = item;

                // Skip if already crawled
                if (crawlResults.ContainsKey(link))
                {
                    continue;
                }

                // Skip if depth exceeds max depth
                if (depth > options.MaxDepth)
                {
                    continue;
                }

                // Add delay between requests
                await DelayRequestAsync(options.RequestDelayMs, ct).ConfigureAwait(false);

                // Crawl the page
                var crawlResult = await CrawlPageAsync(link, depth, options.UserAgent, ct).ConfigureAwait(false);
                crawlResults.TryAdd(link, crawlResult);

                // Add new links to the queue
                EnqueueNewLinks(crawlResult, linksToCrawl, crawlResults, options);

                // Notify clients after each page
                await NotifyClientsAsync($"Crawled: {crawlResults.Count} | Queue: {linksToCrawl.Count} | Found: {link}", ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Crawl operation was cancelled");
            throw; // Re-throw to allow proper cancellation handling
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred during crawling");
            throw; // Re-throw to allow proper exception handling
        }
        finally
        {
            viewModel.IsCrawling = false;
            await NotifyClientsAsync($"Crawl Complete: Crawled {crawlResults.Count} links", ct).ConfigureAwait(false);
        }

        viewModel.CrawlResults = crawlResults.Values.ToList();
        viewModel.Sitemap = GenerateSitemapXml(crawlResults.Values
            .Where(r => r.StatusCode == HttpStatusCode.OK)
            .Select(result => result.RequestPath)
            .Distinct());

        return viewModel;
    }

    /// <summary>
    /// Discovers URLs from sitemap.xml and RSS feeds to find pages hidden behind JavaScript navigation
    /// </summary>
    private async Task DiscoverUrlsFromSitemapAndRssAsync(
        string startUrl,
        ConcurrentQueue<(string Url, int Depth)> linksToCrawl,
        ConcurrentDictionary<string, CrawlResult> crawlResults,
        CancellationToken ct)
    {
        try
        {
            var baseUri = new Uri(startUrl);
            var baseUrl = $"{baseUri.Scheme}://{baseUri.Host}";
            
            // Common sitemap and RSS locations
            var discoveryUrls = new[]
            {
                $"{baseUrl}/sitemap.xml",
                $"{baseUrl}/rss.xml",
                $"{baseUrl}/feed.xml",
                $"{baseUrl}/atom.xml"
            };

            foreach (var discoveryUrl in discoveryUrls)
            {
                try
                {
                    _logger.LogDebug("Attempting to discover URLs from: {Url}", LoggingUtility.SanitizeUrl(discoveryUrl));
                    
                    var httpClient = _httpClientFactory.CreateClient("SiteCrawler");
                    var response = await httpClient.GetAsync(discoveryUrl, ct).ConfigureAwait(false);
                    
                    if (!response.IsSuccessStatusCode)
                    {
                        continue;
                    }

                    var content = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    
                    // Parse XML to extract URLs
                    var urls = ExtractUrlsFromXml(content, baseUrl);
                    
                    var addedCount = 0;
                    foreach (var url in urls)
                    {
                        var normalizedUrl = NormalizeUrl(url);
                        
                        // Only add if not already in queue or crawled, and is same domain
                        if (!string.IsNullOrEmpty(normalizedUrl) &&
                            !crawlResults.ContainsKey(normalizedUrl) &&
                            !linksToCrawl.Any(item => item.Url == normalizedUrl) &&
                            SiteCrawlerHelpers.IsSameDomain(normalizedUrl, startUrl))
                        {
                            // Add with depth 2 (treat as if discovered from homepage)
                            linksToCrawl.Enqueue((normalizedUrl, 2));
                            addedCount++;
                        }
                    }
                    
                    if (addedCount > 0)
                    {
                        _logger.LogInformation("Discovered {Count} URLs from {Source}", addedCount, LoggingUtility.SanitizeUrl(discoveryUrl));
                        await NotifyClientsAsync($"Discovered {addedCount} URLs from {Path.GetFileName(discoveryUrl)}", ct).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Could not fetch or parse {Url}", LoggingUtility.SanitizeUrl(discoveryUrl));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error during sitemap/RSS discovery");
        }
    }

    /// <summary>
    /// Extracts URLs from XML content (sitemap or RSS/Atom feed)
    /// </summary>
    private static List<string> ExtractUrlsFromXml(string xmlContent, string baseUrl)
    {
        var urls = new List<string>();
        
        try
        {
            var doc = XDocument.Parse(xmlContent);
            
            // Check for sitemap format
            var sitemapNs = doc.Root?.Name.Namespace;
            var locElements = doc.Descendants().Where(e => e.Name.LocalName == "loc");
            urls.AddRange(locElements.Select(e => e.Value).Where(v => !string.IsNullOrWhiteSpace(v)));
            
            // Check for RSS/Atom feed format
            var linkElements = doc.Descendants().Where(e => e.Name.LocalName == "link");
            foreach (var linkElement in linkElements)
            {
                // RSS: <link>url</link>
                if (!string.IsNullOrWhiteSpace(linkElement.Value))
                {
                    urls.Add(linkElement.Value);
                }
                
                // Atom: <link href="url" />
                var hrefAttr = linkElement.Attribute("href");
                if (hrefAttr != null && !string.IsNullOrWhiteSpace(hrefAttr.Value))
                {
                    urls.Add(hrefAttr.Value);
                }
            }
        }
        catch (Exception)
        {
            // If XML parsing fails, return empty list
        }
        
        return urls.Distinct().ToList();
    }
}

/// <summary>
/// Default implementation of IHttpClientFactory for use when a factory isn't provided
/// </summary>
internal class DefaultHttpClientFactory : IHttpClientFactory
{
    /// <summary>
    /// Creates a new HttpClient instance
    /// </summary>
    /// <param name="name">The name of the client</param>
    /// <returns>A new HttpClient instance</returns>
    public HttpClient CreateClient(string name)
    {
        return new HttpClient();
    }
}
