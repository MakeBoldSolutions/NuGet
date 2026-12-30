using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.HttpClientUtility.Crawler;

namespace WebSpark.HttpClientUtility.Test.Crawler;

[TestClass]
public class SiteLinkCheckerTests
{
    private const string Home = "https://site.test/";

    private static async Task<LinkCheckReport> CheckAsync(FakeSite site, Action<LinkCheckOptions>? configure = null, string start = Home)
    {
        var options = new LinkCheckOptions { RequestDelayMs = 0 };
        configure?.Invoke(options);
        await using var provider = site.Services();
        return await provider.GetRequiredService<ISiteLinkChecker>().CheckAsync(start, options);
    }

    private static LinkIssue Only(LinkCheckReport report)
    {
        Assert.HasCount(1, report.Issues, JsonSerializer.Serialize(report.Issues));
        return report.Issues[0];
    }

    [TestMethod]
    public async Task WorkingSite_HasNoIssues()
    {
        var site = new FakeSite()
            .Page(Home, "<link rel='preconnect' href='https://fonts.test'><link rel=stylesheet href=/a.css><a href='/a'>x</a><a href='mailto:a@b.test'>x</a><a href='javascript:void(0)'>x</a><a href='https://other.test/'>x</a><a href='/cdn-cgi/l/email-protection'>x</a>")
            .File("https://site.test/a.css", "", "text/css")
            .Page("https://site.test/a", "<a href='/'>x</a>")
            .Page("https://other.test/", "<a href='/not-ours'>x</a>");

        var report = await CheckAsync(site);

        Assert.IsEmpty(report.Issues, JsonSerializer.Serialize(report.Issues));
        Assert.IsFalse(report.HasErrors);
        Assert.AreEqual(2, report.PagesRead);
        Assert.AreEqual(4, report.LinksChecked);
    }

    [TestMethod]
    public async Task BrokenLink_ListsEveryPageThatHasIt()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/a'>x</a><a href='/gone'>x</a>")
            .Page("https://site.test/a", "<a href='gone'>x</a>");

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual(LinkIssueKind.Broken, issue.Kind);
        Assert.AreEqual(404, issue.StatusCode);
        CollectionAssert.AreEqual(new[] { Home, "https://site.test/a" }, issue.FoundOn.ToList());
        Assert.AreEqual(1, site.Requests.Count(url => url == "https://site.test/gone"));
    }

    [TestMethod]
    [DataRow("<img src='/x.png'>")]
    [DataRow("<img srcset='/ok.png 1x, /x.png 2x'>")]
    [DataRow("<script src='/x.png'></script>")]
    [DataRow("<link rel='icon' href='/x.png'>")]
    [DataRow("<meta property='og:image' content='https://site.test/x.png'>")]
    public async Task MissingFile_IsBroken(string html)
    {
        var site = new FakeSite().Page(Home, html).File("https://site.test/ok.png", "", "image/png");

        Assert.AreEqual("https://site.test/x.png", Only(await CheckAsync(site)).Url);
        Assert.IsEmpty((await CheckAsync(site, options => options.CheckFiles = false)).Issues);
    }

    [TestMethod]
    public async Task TemporaryRedirect_IsCountedButIsNoIssue()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/account'>x</a>")
            .Redirect("https://site.test/account", "/login?ReturnUrl=%2Faccount", HttpStatusCode.Found)
            .Page("https://site.test/login?ReturnUrl=%2Faccount", "ok");

        var report = await CheckAsync(site);

        Assert.IsEmpty(report.Issues);
        Assert.AreEqual(1, report.LinksRedirected);
    }

    [TestMethod]
    public async Task PermanentRedirect_GivesEachStepAndTheNewAddress()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/old'>x</a>")
            .Redirect("https://site.test/old", "/older")
            .Redirect("https://site.test/older", "https://other.test/new", HttpStatusCode.PermanentRedirect)
            .Page("https://other.test/new", "<a href='/not-ours'>x</a>");

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual(LinkIssueKind.MovedPermanently, issue.Kind);
        Assert.IsFalse(issue.IsError);
        Assert.AreEqual("https://other.test/new", issue.FinalUrl);
        CollectionAssert.AreEqual(new[] { 301, 308 }, issue.Redirects.Select(step => step.StatusCode).ToList());
    }

    [TestMethod]
    public async Task RedirectToMissingPage_IsBroken()
    {
        var site = new FakeSite().Page(Home, "<a href='/old'>x</a>").Redirect("https://site.test/old", "/gone");

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual(LinkIssueKind.Broken, issue.Kind);
        Assert.AreEqual("https://site.test/gone", issue.FinalUrl);
    }

    [TestMethod]
    public async Task RedirectCircle_IsReported()
    {
        var site = new FakeSite().Page(Home, "<a href='/a'>x</a>").Redirect("https://site.test/a", "/b").Redirect("https://site.test/b", "/a");

        Assert.AreEqual(LinkIssueKind.TooManyRedirects, Only(await CheckAsync(site)).Kind);
    }

    [TestMethod]
    public async Task SiteThatRedirectsToAnotherName_IsReadUnderThatName()
    {
        var site = new FakeSite()
            .Redirect(Home, "https://www.site.test/")
            .Page("https://www.site.test/", "<a href='/gone'>x</a>");

        var report = await CheckAsync(site);

        Assert.AreEqual("https://www.site.test/gone", Only(report).Url);
        Assert.AreEqual(1, report.PagesRead);
    }

    [TestMethod]
    public async Task Anchors_AreComparedWithThePageTheyPointTo()
    {
        var site = new FakeSite()
            .Page(Home, "<h2 id='here'>x</h2><a name='caf&eacute;'></a><a href='#here'>x</a><a href='#caf%C3%A9'>x</a><a href='#'>x</a><a href='#top'>x</a><a href='#nowhere'>x</a><a href='/a#part'>x</a><a href='/a#lost'>x</a><a href='/a#/route'>x</a><a href='https://other.test/#any'>x</a>")
            .Page("https://site.test/a", "<p id='part'>x</p>")
            .Page("https://other.test/", "ok");

        var report = await CheckAsync(site);

        CollectionAssert.AreEqual(new[] { Home + "#nowhere", "https://site.test/a#lost" }, report.Issues.Select(issue => issue.Url).ToList());
        Assert.IsTrue(report.Issues.All(issue => issue.Kind == LinkIssueKind.MissingAnchor && issue.FoundOn.Single() == Home));
        Assert.AreEqual(5, report.AnchorsChecked);
        Assert.IsEmpty((await CheckAsync(site, options => options.CheckAnchors = false)).Issues);
    }

    [TestMethod]
    public async Task Anchors_ThatAScriptOnThePageHandlesAreNotMissing()
    {
        var site = new FakeSite().Page(Home, """
            <a href='#recent'>x</a><a href='#popular'>x</a><a href='#lost'>x</a>
            <script>
              switch (location.hash) { case "#recent": show(); }
              $('a[href="#popular"]').addClass('active'); // lost
            </script>
            """);

        Assert.AreEqual(Home + "#lost", Only(await CheckAsync(site)).Url);
    }

    [TestMethod]
    public async Task Anchors_AreCheckedAfterARedirect()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/old#part'>x</a><a href='/old#lost'>x</a>")
            .Redirect("https://site.test/old", "/new", HttpStatusCode.Found)
            .Page("https://site.test/new", "<p id='part'>x</p>");

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual("https://site.test/old#lost", issue.Url);
        Assert.AreEqual("https://site.test/new", issue.FinalUrl!.Split('#')[0]);
    }

    [TestMethod]
    public async Task OnPageLink_UsesTheBaseAddressLikeABrowser()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/deep/page'>x</a>")
            .Page("https://site.test/deep/page", "<base href='/'><p id='part'></p><a href='#part'>x</a>");

        // With a base address, "#part" leads to the home page
        Assert.AreEqual(Home + "#part", Only(await CheckAsync(site)).Url);
    }

    [TestMethod]
    [DataRow(401)]
    [DataRow(403)]
    [DataRow(999)]
    public async Task ServerThatRefuses_IsUnverifiedNotBroken(int status)
    {
        var site = new FakeSite().Page(Home, "<a href='https://other.test/'>x</a>").Status("https://other.test/", status);

        var report = await CheckAsync(site);

        Assert.AreEqual(LinkIssueKind.Unverified, Only(report).Kind);
        Assert.IsFalse(report.HasErrors);
    }

    [TestMethod]
    public async Task ServerWithoutAnswer_IsTriedAgainThenUnreachable()
    {
        var site = new FakeSite().Page(Home, "<a href='https://nowhere.test/'>x</a>")
            .Answer("https://nowhere.test/", () => throw new HttpRequestException(HttpRequestError.NameResolutionError));

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual(LinkIssueKind.Unreachable, issue.Kind);
        Assert.AreEqual("NameResolutionError", issue.Detail);
        Assert.AreEqual(2, site.Requests.Count(url => url == "https://nowhere.test/"));
    }

    [TestMethod]
    public async Task BusyServer_IsAskedAgainAfterTheTimeItGives()
    {
        var calls = 0;
        var site = new FakeSite().Page(Home, "<a href='/busy'>x</a>").Answer("https://site.test/busy", () =>
        {
            var response = new HttpResponseMessage(++calls == 1 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK);
            response.Headers.RetryAfter = new(TimeSpan.FromMilliseconds(1000));
            return response;
        });

        var report = await CheckAsync(site);

        Assert.IsEmpty(report.Issues);
        Assert.IsGreaterThan(TimeSpan.FromMilliseconds(900), report.Duration);
    }

    [TestMethod]
    public async Task InvalidAddress_IsReportedAsWritten()
    {
        var issue = Only(await CheckAsync(new FakeSite().Page(Home, "<a href='http://'>x</a>")));

        Assert.AreEqual(LinkIssueKind.Invalid, issue.Kind);
        Assert.AreEqual("http://", issue.Url);
    }

    [TestMethod]
    public async Task Sitemap_AddsPagesThatNothingLinksTo()
    {
        const string urls = "<urlset xmlns='http://www.sitemaps.org/schemas/sitemap/0.9'><url><loc>https://site.test/hidden</loc></url></urlset>";
        const string index = "<sitemapindex xmlns='http://www.sitemaps.org/schemas/sitemap/0.9'><sitemap><loc>https://site.test/pages.xml</loc></sitemap></sitemapindex>";
        var site = new FakeSite().Page(Home, "ok")
            .File("https://site.test/sitemap.xml", index, "application/xml")
            .File("https://site.test/pages.xml", urls, "application/xml");

        var issue = Only(await CheckAsync(site));

        Assert.AreEqual("https://site.test/hidden", issue.Url);
        Assert.AreEqual("https://site.test/pages.xml", issue.FoundOn.Single());
    }

    [TestMethod]
    public async Task WhatIsLeftOut_IsCounted()
    {
        var site = new FakeSite()
            .Page(Home, "<a href='/private/a'>x</a><a href='/a'>x</a><a href='/b'>x</a><a href='/skip'>x</a><a href='https://other.test/gone'>x</a>")
            .Page("https://site.test/a", "<a href='/never'>x</a>")
            .File("https://site.test/robots.txt", "User-agent: *\nDisallow: /private", "text/plain");

        var report = await CheckAsync(site, options =>
        {
            options.MaxPages = 1;
            options.MaxLinks = 2;
            options.CheckExternalLinks = false;
            options.ExcludePatterns.Add("/skip$");
        });

        Assert.IsEmpty(report.Issues);
        Assert.AreEqual(1, report.SkippedByRobotsTxt);
        Assert.AreEqual(2, report.SkippedByLimit); // Page /a was not read, and /b was not requested
    }

    [TestMethod]
    public async Task StartAddress_HasToBeAWebAddress() =>
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => CheckAsync(new FakeSite(), start: "/page"));

    [TestMethod]
    public async Task Cancelling_StopsTheCheck()
    {
        await using var provider = new FakeSite().Page(Home, "ok").Services();
        await Assert.ThrowsAsync<OperationCanceledException>(() => provider.GetRequiredService<ISiteLinkChecker>()
            .CheckAsync(Home, ct: new CancellationToken(canceled: true)));
    }
}
