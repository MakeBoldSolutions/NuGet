using System.Net;
using FluentAssertions;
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

        styles.Select(s => s.name).Should().Equal("Cerulean", "Darkly", "Yeti");
        styles[0].cssCdn.Should().Be("https://cdn.example/Cerulean.min.css");
        styles[2].cssCdn.Should().Be("https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css");
        service.RequestedPath.Should().Be("https://bootswatch.com/api/5.json");
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiIncludesYeti_DoesNotAddDuplicateFallback()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly"), Theme("Yeti")));

        var styles = await provider.GetSiteStylesAsync();

        styles.Select(s => s.name).Should().Equal("Darkly", "Yeti");
        styles[1].cssCdn.Should().Be("https://cdn.example/Yeti.min.css");
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiReturnsNonOkStatus_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.ServiceUnavailable, Theme("Cerulean")));

        var styles = await provider.GetSiteStylesAsync();

        styles.Select(s => s.name).Should().Equal(FallbackThemeNames);
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_ApiReturnsNoThemeList_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, themes: null));

        var styles = await provider.GetSiteStylesAsync();

        styles.Select(s => s.name).Should().Equal(FallbackThemeNames);
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_RequestThrowsHttpRequestException_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new HttpRequestException("unreachable")));

        var styles = await provider.GetSiteStylesAsync();

        styles.Select(s => s.name).Should().Equal(FallbackThemeNames);
    }

    [TestMethod]
    public async Task GetSiteStylesAsync_RequestThrowsUnexpectedException_FallsBackToYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new InvalidOperationException("bad payload")));

        var styles = await provider.GetSiteStylesAsync();

        styles.Select(s => s.name).Should().Equal(FallbackThemeNames);
    }

    [TestMethod]
    public async Task GetAsync_NameDiffersOnlyByCase_ReturnsMatchingTheme()
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly")));

        var style = await provider.GetAsync("DARKLY");

        style.name.Should().Be("Darkly");
    }

    [TestMethod]
    [DataRow("mom")]
    [DataRow("TexEcon")]
    public async Task GetAsync_RemovedThemeName_ResolvesToYeti(string name)
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly"), Theme("Yeti")));

        var style = await provider.GetAsync(name);

        style.name.Should().Be("Yeti");
    }

    [TestMethod]
    public async Task GetAsync_RemovedThemeNameWhileApiUnavailable_ResolvesToFallbackYeti()
    {
        var provider = CreateProvider(FakeRequestService.Throwing(new HttpRequestException("unreachable")));

        var style = await provider.GetAsync("mom");

        style.name.Should().Be("Yeti");
        style.cssCdn.Should().Be("https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("not-a-theme")]
    public async Task GetAsync_NameMissingOrUnknown_ReturnsEmptyModel(string? name)
    {
        var provider = CreateProvider(FakeRequestService.Returning(HttpStatusCode.OK, Theme("Darkly")));

        var style = await provider.GetAsync(name!);

        style.name.Should().BeNull();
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
