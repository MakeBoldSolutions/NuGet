---
layout: layouts/doc.njk
title: "Crawler registration and operation"
package: crawler
tags: [docs]
order: 10
---

Register the base HTTP services and `AddHttpClientCrawler()` before resolving `ISiteCrawler`. For live progress, map `CrawlHub` in your ASP.NET Core host.

## Choose crawl limits

Set page/depth limits, request delays, concurrency and cancellation according to the site you are allowed to crawl. Decide whether to respect robots.txt and discover pages through sitemaps or feeds. The [overview](/packages/crawler/) includes a full request example.

The crawler uses its own HTTP client for redirects and cookies. It does not replace the `IHttpRequestResultService` used by the rest of your application.

## Public user-entered addresses

A crawler follows addresses from your server's network. If visitors supply the starting URL, validate resolved destinations when connecting and on redirects. An initially public URL can redirect to a private address.

See the [crawler scenarios and public-network validation example](/packages/http-client/examples/crawler-harvested-scenarios/).

## Export and progress

The package supports page results, CSV export and sitemap generation. SignalR integration reports progress without polling every completed page.

Browse the [API reference](/api/crawler/) for crawler options, result models, helpers and hub methods.
