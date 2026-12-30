using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.Crawler;

namespace WebSpark.HttpClientUtility.Test.Crawler;

/// <summary>Both crawlers have to find the same links.</summary>
[TestClass]
public class SiteCrawlerLinkTests
{
    private static async Task<List<CrawlResult>> CrawlAsync(FakeSite site, bool simple, string start = "https://site.test/")
    {
        await using var provider = site.Services();
        await using var scope = provider.CreateAsyncScope();
        ISiteCrawler crawler = simple
            ? scope.ServiceProvider.GetRequiredService<SimpleSiteCrawler>()
            : scope.ServiceProvider.GetRequiredService<ISiteCrawler>();
        var result = await crawler.CrawlAsync(start, new CrawlerOptions { RequestDelayMs = 0, DiscoverFromSitemapAndRss = false });
        return [.. result.CrawlResults];
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PageThatRedirectsToAnotherSite_ItsLinksAreNotAddedToThisSite(bool simple)
    {
        var site = new FakeSite(followRedirects: true)
            .Page("https://site.test/", "<a href='/moved'>Moved</a>")
            .Redirect("https://site.test/moved", "https://other.test/new/")
            .Page("https://other.test/new/", "<a href='/only-there'>x</a>");

        var pages = await CrawlAsync(site, simple);

        CollectionAssert.AreEquivalent(new[] { "https://site.test/", "https://site.test/moved" }, pages.Select(page => page.RequestPath).ToList());
        Assert.AreEqual("https://other.test/new/", pages.Single(page => page.Depth == 2).FinalUrl);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PageThatRedirectsToAnotherFolder_RelativeLinksBelongToTheNewFolder(bool simple)
    {
        var site = new FakeSite(followRedirects: true)
            .Page("https://site.test/", "<a href='/docs'>Docs</a>")
            .Redirect("https://site.test/docs", "/docs/v2/")
            .Page("https://site.test/docs/v2/", "<a href='start'>Start</a>")
            .Page("https://site.test/docs/v2/start", "ok");

        var pages = await CrawlAsync(site, simple);

        Assert.IsTrue(pages.All(page => page.StatusCode == HttpStatusCode.OK), string.Join(", ", pages));
        Assert.AreEqual("https://site.test/docs/v2/", pages.Single(page => page.RequestPath.EndsWith("start", StringComparison.Ordinal)).FoundUrl);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Links_KeepTheirCaseQueryAndEncodedCharacters(bool simple)
    {
        var site = new FakeSite(followRedirects: true)
            .Page("https://site.test/", "<a href='/About/Team?Id=5&amp;Tab=A#staff'>x</a><a href='/Show/1980&#x27;s%20Music'>x</a>")
            .Page("https://site.test/About/Team?Id=5&Tab=A", "ok")
            .Page("https://site.test/Show/1980's%20Music", "ok");

        var pages = await CrawlAsync(site, simple);

        Assert.HasCount(3, pages);
        Assert.IsTrue(pages.All(page => page.StatusCode == HttpStatusCode.OK), string.Join(", ", pages));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task BrokenPage_ReportsThePageThatLinksToIt(bool simple)
    {
        var site = new FakeSite(followRedirects: true)
            .Page("https://site.test/", "<a href='/a'>x</a>")
            .Page("https://site.test/a", "<a href='/gone'>x</a>");

        var pages = await CrawlAsync(site, simple);

        var broken = pages.Single(page => page.StatusCode == HttpStatusCode.NotFound);
        Assert.AreEqual("https://site.test/a", broken.FoundUrl);
    }
}
