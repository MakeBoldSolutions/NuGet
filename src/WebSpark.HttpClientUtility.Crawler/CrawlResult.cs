using HtmlAgilityPack;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// Represents the result of a crawl operation for a single URL
/// </summary>
public class CrawlResult : HttpRequestResult<string>
{
    private readonly List<string> _responseLinks = [];

    /// <summary>
    /// List of errors encountered during crawling
    /// </summary>
    public List<string> Errors { get; } = [];

    /// <summary>
    /// The page that linked to this one. For the start page, its own address
    /// </summary>
    public string FoundUrl { get; set; } = string.Empty;

    /// <summary>
    /// The depth of this crawl result in the crawl tree (1 = initial page)
    /// </summary>
    public int Depth { get; set; }

    /// <summary>
    /// True when the page answered from another address than the one requested
    /// </summary>
    internal bool WasRedirected =>
        FinalUrl is not null && FinalUrl != RequestPath &&
        Uri.TryCreate(RequestPath, UriKind.Absolute, out var requested) && requested.AbsoluteUri != FinalUrl;

    /// <summary>
    /// Initializes a new instance of the CrawlResult class
    /// </summary>
    public CrawlResult() : base()
    {
    }

    /// <summary>
    /// Initializes a new instance of the CrawlResult class with values from an existing HttpRequestResult
    /// </summary>
    /// <param name="crawlResponse">The HttpRequestResult to copy values from</param>
    public CrawlResult(HttpRequestResult<string> crawlResponse) : base(crawlResponse)
    {
        if (crawlResponse == null)
        {
            throw new ArgumentNullException(nameof(crawlResponse));
        }

        ResponseResults = crawlResponse.ResponseResults;
        StatusCode = crawlResponse.StatusCode;
        Errors.AddRange(crawlResponse.ErrorList);
        RequestBody = crawlResponse.RequestBody;
        RequestHeaders = crawlResponse.RequestHeaders;
        RequestPath = crawlResponse.RequestPath;
        FinalUrl = crawlResponse.FinalUrl;
        RequestMethod = crawlResponse.RequestMethod;
        Iteration = crawlResponse.Iteration;
        CacheDurationMinutes = crawlResponse.CacheDurationMinutes;
        FailureKind = crawlResponse.FailureKind;
        CompletionDate = crawlResponse.CompletionDate;
        ElapsedMilliseconds = crawlResponse.ElapsedMilliseconds;
        Id = crawlResponse.Id;
    }

    /// <summary>
    /// Initializes a new instance of the CrawlResult class with specified parameters
    /// </summary>
    /// <param name="requestPath">The path of the request</param>
    /// <param name="foundUrl">The URL that was found</param>
    /// <param name="depth">The depth in the crawl tree</param>
    /// <param name="id">The unique identifier</param>
    public CrawlResult(string requestPath, string foundUrl, int depth, int id)
    {
        RequestPath = requestPath ?? throw new ArgumentNullException(nameof(requestPath));
        FoundUrl = foundUrl ?? throw new ArgumentNullException(nameof(foundUrl));
        Depth = depth;
        Id = id;
    }

    /// <summary>
    /// Gets a list of links extracted from the response HTML
    /// </summary>
    public List<string> CrawlLinks
    {
        get
        {
            try
            {
                _responseLinks.Clear();
                if (ResponseHtmlDocument is { } document && Uri.TryCreate(FinalUrl ?? RequestPath, UriKind.Absolute, out var pageUrl))
                {
                    foreach (var target in HtmlLinkReader.ReadLinks(document, pageUrl)
                        .Where(link => link.IsPage && link.Target is not null)
                        .Select(link => link.Target!))
                    {
                        var link = SiteCrawlerHelpers.WithoutFragment(target);
                        if (!_responseLinks.Contains(link) &&
                            SiteCrawlerHelpers.IsValidLink(target.GetLeftPart(UriPartial.Path)) &&
                            SiteCrawlerHelpers.IsSameDomain(link, RequestPath))
                        {
                            _responseLinks.Add(link);
                        }
                    }
                }
                return _responseLinks;
            }
            catch (Exception)
            {
                // Return empty list if there's an error parsing links
                return [];
            }
        }
    }

    /// <summary>
    /// Gets the parsed HTML document from the response results
    /// </summary>
    public HtmlDocument? ResponseHtmlDocument
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ResponseResults))
            {
                return null;
            }

            try
            {
                HtmlDocument htmlDoc = new();
                htmlDoc.LoadHtml(ResponseResults);
                return htmlDoc;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Returns a string representation of this crawl result
    /// </summary>
    /// <returns>A string containing the ID, depth, status code, and request path</returns>
    public override string ToString()
    {
        return $"ID:{Id} Depth:{Depth} Status:{StatusCode} URL:{RequestPath}";
    }
}
