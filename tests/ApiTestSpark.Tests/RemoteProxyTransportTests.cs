using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ApiTestSpark;

namespace ApiTestSpark.Tests;

/// <summary>
/// Remote-call proxy tests over real Kestrel sockets. The upstream and the harness both listen on
/// loopback so the harness's own shared HttpClient and real request framing are exercised.
/// </summary>
[TestClass]
public class RemoteProxyTransportTests
{
    private const string ServerToken = "server-held-token";
    private static WebApplication _upstream = null!;
    private static WebApplication _harness = null!;
    private static HttpClient _client = null!;
    private static int _echoCalls;

    [ClassInitialize]
    public static async Task StartAsync(TestContext _)
    {
        _upstream = CreateApp();
        _upstream.MapGet("/login", (HttpContext ctx) =>
        {
            ctx.Response.Headers.SetCookie = "sid=caller-a; Path=/";
            return "ok";
        });
        _upstream.MapGet("/cookie", (HttpContext ctx) => $"[{ctx.Request.Headers.Cookie}]");
        _upstream.MapMethods("/echo", ["GET", "POST", "PUT", "PATCH", "DELETE"], async (HttpContext ctx) =>
        {
            Interlocked.Increment(ref _echoCalls);
            using var reader = new StreamReader(ctx.Request.Body);
            return $"{ctx.Request.Method}|{ctx.Request.ContentType}|{await reader.ReadToEndAsync()}";
        });
        _upstream.MapGet("/etag", (HttpContext ctx) =>
        {
            ctx.Response.Headers.ETag = "\"v1\"";
            return ctx.Request.Headers.IfNoneMatch == "\"v1\"" ? Results.StatusCode(304) : Results.Text("body");
        });
        _upstream.MapGet("/redirect", () => Results.Redirect("/echo"));
        _upstream.MapGet("/tenant-a/{**rest}", (HttpContext ctx) => $"{ctx.Request.Path}{ctx.Request.QueryString}");
        _upstream.MapFallback((HttpContext ctx) => $"OUTSIDE {ctx.Request.Path}");
        await _upstream.StartAsync();

        _harness = CreateApp();
        _harness.MapApiTestSpark(o =>
        {
            o.EnableRemoteCallProxy = true;
            o.CorsOrigins = ["http://localhost:5151"];
            o.RemoteApiProfiles.Add(new RemoteApiProfile
            {
                Id = "upstream",
                RemoteBaseUrl = _upstream.Urls.First(),
                RemoteOpenApiBearerToken = ServerToken,
            });
            o.RemoteApiProfiles.Add(new RemoteApiProfile
            {
                Id = "tenant",
                RemoteBaseUrl = _upstream.Urls.First() + "/tenant-a/",
                RemoteOpenApiBearerToken = ServerToken,
            });
        });
        await _harness.StartAsync();

        _client = new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(_harness.Urls.First()),
        };
    }

    [ClassCleanup]
    public static async Task StopAsync()
    {
        _client.Dispose();
        await _harness.DisposeAsync();
        await _upstream.DisposeAsync();
    }

    [TestMethod]
    public async Task RemoteCall_DoesNotReplayUpstreamCookies_ToOtherCallers()
    {
        using var login = await _client.GetAsync(Call("/login"));
        Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

        Assert.AreEqual("[]", await _client.GetStringAsync(Call("/cookie")));
    }

    [TestMethod]
    [DataRow("POST", "cross-site", "https://evil.example")]
    [DataRow("GET", "cross-site", null)] // for example an <img> tag: no Origin header
    [DataRow("POST", "same-site", "http://localhost:3000")] // another port on the same machine
    [DataRow("POST", null, "https://evil.example")] // no fetch metadata: plain-HTTP hosts
    [DataRow("POST", null, "null")] // sandboxed iframe
    public async Task RemoteCall_Returns403_AndDoesNotCallUpstream_ForCrossOriginRequest(
        string method, string? fetchSite, string? origin)
    {
        var before = Volatile.Read(ref _echoCalls);

        using var response = await SendAsync(method, fetchSite, origin);

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.AreEqual(before, Volatile.Read(ref _echoCalls));
    }

    [TestMethod]
    [DataRow("same-origin", "SELF")]
    [DataRow("same-origin", "https://public.example")] // reverse proxy that rewrites Host
    [DataRow("none", null)] // typed into the address bar
    [DataRow(null, "SELF")]
    [DataRow(null, null)] // curl and other non-browser clients
    [DataRow("cross-site", "http://localhost:5151")] // listed in CorsOrigins
    public async Task RemoteCall_IsForwarded_ForTrustedRequest(string? fetchSite, string? origin)
    {
        using var response = await SendAsync(
            "POST", fetchSite, origin == "SELF" ? _harness.Urls.First() : origin);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RemoteCall_ForwardsRequestBody_WithAndWithoutContentLength(bool chunked)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Call("/echo"))
        {
            Content = new StringContent("{\"a\":1}", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.TransferEncodingChunked = chunked;

        using var response = await _client.SendAsync(request);

        Assert.AreEqual(
            "POST|application/json; charset=utf-8|{\"a\":1}",
            await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    [DataRow("GET")]
    [DataRow("DELETE")]
    [DataRow("POST")]
    public async Task RemoteCall_WithoutBody_IsForwarded(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), Call("/echo"));

        using var response = await _client.SendAsync(request);

        Assert.AreEqual($"{method}||", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task RemoteCall_PassesThroughNotModified()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Call("/etag"));
        request.Headers.TryAddWithoutValidation("If-None-Match", "\"v1\"");

        using var response = await _client.SendAsync(request);

        Assert.AreEqual(HttpStatusCode.NotModified, response.StatusCode);
        Assert.AreEqual("\"v1\"", response.Headers.ETag?.Tag);
    }

    [TestMethod]
    public async Task RemoteCall_StillRejectsRedirects()
    {
        using var response = await _client.GetAsync(Call("/redirect"));

        Assert.AreEqual(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [TestMethod]
    [DataRow("remote-call", "&path=/items")]
    [DataRow("remote-spec", "")]
    public async Task OAuthTokenTimeout_ProceedsWithoutToken(string endpoint, string query)
    {
        using var remoteClient = new HttpClient(new SlowTokenHandler()) { Timeout = TimeSpan.FromMilliseconds(200) };
        await using var app = CreateApp();
        app.MapApiTestSpark(o =>
        {
            o.EnableRemoteCallProxy = true;
            o.TestHttpClient = remoteClient;
            o.RemoteApiProfiles.Add(new RemoteApiProfile
            {
                Id = $"slow-token-{endpoint}",
                RemoteBaseUrl = "https://remote.example.test",
                RemoteOpenApiUrl = "https://remote.example.test/openapi.json",
                OAuth = new RemoteApiProfileOAuth
                {
                    TokenEndpointUrl = "https://remote.example.test/token",
                    ClientId = "client",
                    ClientSecret = "secret",
                },
            });
        });
        await app.StartAsync();

        using var response = await _client.GetAsync(
            $"{app.Urls.First()}/api-test-spark/{endpoint}?profileId=slow-token-{endpoint}{query}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("{\"authorized\":false}", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    [DataRow("/pets", "/tenant-a/pets")]
    [DataRow("/pets?name=a%20b", "/tenant-a/pets?name=a%20b")]
    [DataRow("/pets?next=/../admin", "/tenant-a/pets?next=/../admin")] // dots in a query are data
    [DataRow("/pets/../cats", "/tenant-a/cats")] // stays inside the base path
    [DataRow("/", "/tenant-a/")]
    public async Task RemoteCall_AppendsPathToBaseUrlPath(string path, string expected)
    {
        Assert.AreEqual(expected, await _client.GetStringAsync(Call(path, "tenant")));
    }

    [TestMethod]
    [DataRow("/../admin/all")]
    [DataRow("/pets/../../admin/all")]
    [DataRow("/%2e%2e/admin/all")]
    [DataRow("/..%2fadmin/all")]
    [DataRow("/..%5cadmin/all")]
    [DataRow("/..\\admin/all")]
    [DataRow("/../tenant-ab/pets")] // shares a prefix with the base path but is a sibling
    [DataRow("//evil.example/pets")]
    public async Task RemoteCall_Returns400_ForPathOutsideBaseUrlPath(string path)
    {
        using var response = await _client.GetAsync(Call(path, "tenant"));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task RemoteCall_ForwardsMultipartUpload()
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("hello"), "file", "a.txt");
        var expected = $"POST|{form.Headers.ContentType}|{await form.ReadAsStringAsync()}";

        using var response = await _client.PostAsync(Call("/echo"), form);

        Assert.AreEqual(expected, await response.Content.ReadAsStringAsync());
    }

    private static string Call(string path, string profileId = "upstream") =>
        $"/api-test-spark/remote-call?profileId={profileId}&path={Uri.EscapeDataString(path)}";

    private static async Task<HttpResponseMessage> SendAsync(string method, string? fetchSite, string? origin)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), Call("/echo"));
        if (fetchSite is not null)
            request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);
        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);
        return await _client.SendAsync(request);
    }

    private static WebApplication CreateApp()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        return builder.Build();
    }

    private sealed class SlowTokenHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/token")
                await Task.Delay(Timeout.Infinite, cancellationToken);

            var authorized = request.Headers.Contains("Authorization") ? "true" : "false";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"authorized\":{authorized}}}", System.Text.Encoding.UTF8, "application/json"),
            };
        }
    }
}
