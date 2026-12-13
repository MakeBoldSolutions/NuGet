---
layout: "layouts/doc.njk"
title: "Crawler scenarios"
description: "Crawl a site, show live progress, and stay safe when users choose the address."
package: "http-client"
section: "guide"
permalink: "/packages/http-client/examples/crawler-harvested-scenarios/"
tags: ["docs"]
source: "docs/site/content/packages/http-client/examples/crawler-harvested-scenarios.md"
---

The crawler is in its own package:

```bash
dotnet add package WebSpark.HttpClientUtility.Crawler
```

## Register it

```csharp
builder.Services.AddHttpClientUtility();
builder.Services.AddHttpClientCrawler();

var app = builder.Build();
app.MapHub<CrawlHub>("/crawlHub"); // Only if you want live progress
```

## Crawl a site

```csharp
public class SiteChecker(ISiteCrawler crawler)
{
    public async Task<List<string>> FindBrokenPagesAsync(string url, CancellationToken ct)
    {
        var options = new CrawlerOptions
        {
            MaxDepth = 3,
            MaxPages = 250,
            RequestDelayMs = 200,
            RespectRobotsTxt = true,
            UserAgent = "ContosoLinkChecker/1.0 (+https://contoso.com/bot)"
        };

        var site = await crawler.CrawlAsync(url, options, ct);

        return site.CrawlResults
            .Where(page => !page.IsSuccessStatusCode)
            .Select(page => $"{(int)page.StatusCode} {page.RequestPath}")
            .ToList();
    }
}
```

The user agent you set is the one sites receive, so use a name that tells their owners who you are.

## Show progress in the browser

The crawler sends each update to every client connected to `CrawlHub`, as a message named `UrlFound`.

```js
const connection = new signalR.HubConnectionBuilder().withUrl('/crawlHub').build();
connection.on('UrlFound', message => console.log(message));
await connection.start();
```

## If users choose the address

A crawler follows links and redirects from your server, inside your network. If visitors can enter the URL, limit it to public addresses or it can be pointed at internal services.

Check the address when the connection opens. Checking the URL first misses redirects. The crawler uses three named clients, so configure all of them:

```csharp
foreach (var name in new[] { "SiteCrawler", "SimpleSiteCrawler", "RobotsTxtParser" })
{
    builder.Services.AddHttpClient(name)
        .ConfigurePrimaryHttpMessageHandler(PublicNetworkOnly.CreateHandler);
}
```

`PublicNetworkOnly` is a [compiled documentation sample](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/site/samples/PublicNetworkOnly.cs) you can copy into your application. Import its `MakeBoldSolutions.Documentation.Samples` namespace or adapt the namespace to your project; it is application policy rather than a packaged crawler API.

## Good manners

- Keep `MaxPages` and `MaxDepth` low until you know the site.
- Leave `RespectRobotsTxt` on.
- Keep a delay between requests.
