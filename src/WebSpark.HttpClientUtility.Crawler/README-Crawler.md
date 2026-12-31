# WebSpark.HttpClientUtility.Crawler

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Crawl websites, discover sitemaps and track progress with the WebSpark HTTP pipeline.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.HttpClientUtility.Crawler.svg)](https://www.nuget.org/packages/WebSpark.HttpClientUtility.Crawler/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.Crawler/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/crawler/) | [API reference](https://nuget.makeboldspark.com/api/crawler/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/http/Crawler)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.HttpClientUtility.Crawler) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.9.0**. Install only the packages your application needs.
<!-- package-branding:end -->

A site crawler and broken-link checker for [WebSpark.HttpClientUtility](https://www.nuget.org/packages/WebSpark.HttpClientUtility). It honours robots.txt, reads sitemaps and feeds, limits depth and pages, and reports progress over SignalR.

Supports .NET 10 and .NET 11. Use the same version as the base package.

## Install

```bash
dotnet add package WebSpark.HttpClientUtility.Crawler --version 5.9.0
```

## Register

```csharp
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.Crawler;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClientUtility();
builder.Services.AddHttpClientCrawler();

var app = builder.Build();
app.MapHub<CrawlHub>("/crawlHub"); // Only if you want live progress
app.Run();
```

The crawler has its own HTTP client, which follows redirects and keeps cookies. It does not change the `IHttpRequestResultService` your app uses.

## Find broken links

```csharp
public class LinkReport(ISiteLinkChecker checker)
{
    public async Task WriteAsync(string url, CancellationToken ct)
    {
        LinkCheckReport report = await checker.CheckAsync(url, new LinkCheckOptions { MaxPages = 200 }, ct);

        foreach (LinkIssue issue in report.Issues)
        {
            Console.WriteLine($"{issue.Kind} {issue.StatusCode} {issue.Url}");
            Console.WriteLine($"  on {string.Join(", ", issue.FoundOn)}");
        }
    }
}
```

It reads the pages of one site and requests every address they link to once: pages, images, scripts, style sheets and links to other sites. Each issue lists the pages to correct.

| `Kind` | Meaning |
|---|---|
| `Broken` | The server answered with an error, such as 404 |
| `Unreachable` | No answer: unknown server, certificate problem or timeout |
| `TooManyRedirects` | Usually a circle |
| `MissingAnchor` | The page exists, but not the part named after `#` |
| `Invalid` | Not a valid address |
| `MovedPermanently` | Works. Link to `FinalUrl` instead |
| `Unverified` | The server refused, for example because it needs a sign-in or blocks automated requests |

`report.HasErrors` ignores the last two. The report converts to JSON as it is.

- Pages that robots.txt disallows are skipped and counted in `SkippedByRobotsTxt`. For your own site you can set `RespectRobotsTxt = false`.
- `SkippedByLimit` is above zero when `MaxPages` or `MaxLinks` stopped the check early.
- Pages are read without running scripts, so links and names that a script adds are not seen. A `#name` that only a script uses is reported as missing.
- A busy server (429 or 503) is asked again after the time it gives, up to a minute.

`LinkCheckOptions` also turns off checks for other sites, files or `#name` links, and takes `ExcludePatterns`.

## Crawl

```csharp
public class SiteReader(ISiteCrawler crawler)
{
    public async Task<List<string>> ListPagesAsync(string url, CancellationToken ct)
    {
        var options = new CrawlerOptions
        {
            MaxDepth = 3,
            MaxPages = 100,
            UserAgent = "ContosoReader/1.0 (+https://contoso.com/bot)"
        };

        CrawlDomainViewModel site = await crawler.CrawlAsync(url, options, ct);

        return site.CrawlResults
            .Select(page => $"{(int)page.StatusCode} {page.RequestPath} (from {page.FoundUrl})")
            .ToList();
    }
}
```

Each `CrawlResult` has the page's `StatusCode`, `FinalUrl` (the address after redirects), `Depth`, `FoundUrl` (the page that linked to it), `CrawlLinks`, `Errors` and the parsed `ResponseHtmlDocument`.

`SimpleSiteCrawler` has the same `CrawlAsync` method without SignalR progress.

## Options

| Option | Default | Meaning |
|---|---|---|
| `MaxPages` | 500 | Stop after this many pages |
| `MaxDepth` | 3 | 1 is the start page only |
| `RequestDelayMs` | 200 | Pause between requests |
| `MaxConcurrentRequests` | 3 | Requests in flight |
| `TimeoutSeconds` | 30 | Per request |
| `UserAgent` | `HttpClientCrawler/1.0` | Sent to the site and matched against robots.txt |
| `RespectRobotsTxt` | `true` | |
| `DiscoverFromSitemapAndRss` | `true` | Also start from sitemap and feed entries |
| `FollowExternalLinks` | `false` | |
| `IncludePatterns`, `ExcludePatterns` | none | Limit which URLs are crawled |
| `GenerateSitemap` | | Build a sitemap from the pages found |

## Live progress

The crawler sends text updates to every client connected to `CrawlHub`:

```javascript
const connection = new signalR.HubConnectionBuilder().withUrl("/crawlHub").build();
connection.on("UrlFound", message => console.log(message));
await connection.start();
```

## Save results

```csharp
SiteCrawlerHelpers.WriteToCsv(site.CrawlResults.Select(page => new { page.RequestPath, page.StatusCode }), "crawl.csv");
```

## If users choose the address

The crawler and the link checker follow links and redirects from your server, inside your network. If visitors can enter the URL, limit it to public addresses, or it can be pointed at internal services. The check has to happen when the connection opens, because a public page can redirect to a private address. [See how](https://nuget.makeboldspark.com/packages/http-client/examples/crawler-harvested-scenarios/).

## Links

- [Documentation](https://nuget.makeboldspark.com/packages/http-client/examples/crawler-harvested-scenarios/)
- [Upgrade to 4.0](https://nuget.makeboldspark.com/packages/http-client/whats-new/)
- [Issues](https://github.com/MakeBoldSolutions/NuGet/issues)

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.HttpClientUtility.Crawler/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
