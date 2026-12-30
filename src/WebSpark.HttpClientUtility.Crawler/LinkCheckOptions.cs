namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// Settings for <see cref="ISiteLinkChecker"/>.
/// </summary>
public sealed class LinkCheckOptions
{
    /// <summary>Most pages to read links from. Links found before the limit are still checked. Default 500.</summary>
    public int MaxPages { get; set; } = 500;

    /// <summary>Most different addresses to request. Default 5000.</summary>
    public int MaxLinks { get; set; } = 5000;

    /// <summary>Most redirects to follow for one link. Default 10.</summary>
    public int MaxRedirects { get; set; } = 10;

    /// <summary>Shortest time between two requests to the same server, in milliseconds. Default 200.</summary>
    public int RequestDelayMs { get; set; } = 200;

    /// <summary>Most requests at the same time, over all servers. Default 4.</summary>
    public int MaxConcurrentRequests { get; set; } = 4;

    /// <summary>Longest wait for one response, in seconds. Default 30.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Sent to every server, and matched against the site's robots.txt.</summary>
    public string UserAgent { get; set; } = "WebSparkLinkChecker/1.0";

    /// <summary>Skip pages that the site's robots.txt disallows. Skipped links are counted in the report. Default true.</summary>
    public bool RespectRobotsTxt { get; set; } = true;

    /// <summary>Also start from the pages in the site's sitemap.xml. Default true.</summary>
    public bool ReadSitemap { get; set; } = true;

    /// <summary>Check links to other sites. Each is requested once, and its own links are not followed. Default true.</summary>
    public bool CheckExternalLinks { get; set; } = true;

    /// <summary>Check images, scripts, style sheets and other files that pages load. Default true.</summary>
    public bool CheckFiles { get; set; } = true;

    /// <summary>
    /// Check that <c>#name</c> links to pages of this site have something to point to. A name in a script on the
    /// page itself counts, because the script then handles the link. Names in separate script files are reported as missing. Default true.
    /// </summary>
    public bool CheckAnchors { get; set; } = true;

    /// <summary>Regular expressions for addresses to leave out.</summary>
    public IList<string> ExcludePatterns { get; } = [];
}
