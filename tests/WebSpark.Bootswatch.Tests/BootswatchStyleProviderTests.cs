using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.Bootswatch.Model;
using WebSpark.Bootswatch.Provider;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.Bootswatch.Tests;

/// <summary>
/// Offline tests for <see cref="BootswatchStyleProvider"/>: the Bootswatch API is replaced by a fake
/// request service, so these tests verify the merge and fallback behavior without network access.
/// </summary>
[TestClass]
public class BootswatchStyleProviderTests
{
    private static readonly string[] FallbackThemeNames = ["Yeti"];

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiSucceedsWithoutYeti_ReturnsApiThemesFollowedByFallback()
    {
        var service = FakeRequestService.Returning(HttpStatusCode.OK, Theme("Cerulean"), Theme("Darkly"));
        var provider = CreateProvider(service);

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(new[] { "Cerulean", "Darkly", "Yeti" }, styles.Select(s => s.name).ToArray());
        Assert.AreEqual("https://cdn.example/Cerulean.min.css", styles[0].cssCdn);
        Assert.AreEqual("https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css", styles[2].cssCdn);
        Assert.AreEqual("https://bootswatch.com/api/5.json", service.RequestedPath);
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiIncludesYeti_DoesNotAddDuplicateFallback()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly"), Theme("Yeti")));

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(new[] { "Darkly", "Yeti" }, styles.Select(s => s.name).ToArray());
        Assert.AreEqual("https://cdn.example/Yeti.min.css", styles[1].cssCdn);
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiReturnsNonOkStatus_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.ServiceUnavailable, Theme("Cerulean")));

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(FallbackThemeNames, styles.Select(s => s.name).ToArray());
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiReturnsNoThemeList_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, themes: null));

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(FallbackThemeNames, styles.Select(s => s.name).ToArray());
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_RequestThrowsHttpRequestException_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new HttpRequestException("unreachable")));

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(FallbackThemeNames, styles.Select(s => s.name).ToArray());
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_RequestThrowsUnexpectedException_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new InvalidOperationException("bad payload")));

        var styles = await provider.GetSiteStylesAsync();

        CollectionAssert.AreEqual(FallbackThemeNames, styles.Select(s => s.name).ToArray());
    }

    [TestMethod]
    public async Task GetAsync_NameDiffersOnlyByCase_ReturnsMatchingTheme()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly")));

        var style = await provider.GetAsync("DARKLY");

        Assert.AreEqual("Darkly", style.name);
    }

    [TestMethod]
    [DataRow("mom")]
    [DataRow("TexEcon")]
    public async Task GetAsync_RemovedThemeName_ResolvesToYeti(string name)
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly"), Theme("Yeti")));

        var style = await provider.GetAsync(name);

        Assert.AreEqual("Yeti", style.name);
    }

    [TestMethod]
    public async Task GetAsync_RemovedThemeNameWhileApiUnavailable_ResolvesToFallbackYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new HttpRequestException("unreachable")));

        var style = await provider.GetAsync("mom");

        Assert.AreEqual("Yeti", style.name);
        Assert.AreEqual("https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css", style.cssCdn);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("not-a-theme")]
    public async Task GetAsync_NameMissingOrUnknown_ReturnsEmptyModel(string? name)
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly")));

        var style = await provider.GetAsync(name!);

        Assert.IsNull(style.name);
    }

    private static BootswatchStyleProvider CreateProvider(IHttpRequestResultService service) =>
        new(NullLogger<BootswatchStyleProvider>.Instance, service);

    private static BootswatchStyle Theme(string name) => new()
    {
        name = name,
        description = $"{name} theme",
        css = $"https://cdn.example/{name}.css",
        cssMin = $"https://cdn.example/{name}.min.css",
        cssCdn = $"https://cdn.example/{name}.min.css",
    };

    /// <summary>
    /// Test double for the HTTP request service: returns a canned Bootswatch response or throws.
    /// </summary>
    private sealed class FakeRequestService : IHttpRequestResultService
    {
        private readonly HttpStatusCode _status;
        private readonly List<BootswatchStyle>? _themes;
        private readonly Exception? _exception;

        private FakeRequestService(HttpStatusCode status, List<BootswatchStyle>? themes, Exception? exception)
        {
            _status = status;
            _themes = themes;
            _exception = exception;
        }

        public string? RequestedPath { get; private set; }

        public static FakeRequestService Returning(HttpStatusCode status, params BootswatchStyle[]? themes) =>
            new(status, themes?.ToList(), null);

        public static FakeRequestService Throwing(Exception exception) =>
            new(HttpStatusCode.OK, null, exception);

        public Task<HttpRequestResult<T>> HttpSendRequestResultAsync<T>(
            HttpRequestResult<T> statusCall,
            string memberName = "",
            string filePath = "",
            int lineNumber = 0,
            CancellationToken ct = default)
        {
            RequestedPath = statusCall.RequestPath;

            if (_exception is not null)
            {
                throw _exception;
            }

            statusCall.StatusCode = _status;
            if (statusCall is HttpRequestResult<BootswatchResponse> bootswatchCall)
            {
                bootswatchCall.ResponseResults = new BootswatchResponse { themes = _themes! };
            }

            return Task.FromResult(statusCall);
        }
    }
}
