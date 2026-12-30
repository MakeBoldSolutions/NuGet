using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using WebSpark.HttpClientUtility.Utilities.Logging;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// Default <see cref="ISiteLinkChecker"/>. It follows redirects itself, so it knows each step and where a page really is.
/// </summary>
public sealed class SiteLinkChecker : ISiteLinkChecker
{
    /// <summary>Name of the <see cref="HttpClient"/> it uses. The client must not follow redirects.</summary>
    public const string HttpClientName = "SiteLinkChecker";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SiteLinkChecker> _logger;

    /// <summary>Creates a link checker.</summary>
    /// <param name="httpClientFactory">Creates the client named <see cref="HttpClientName"/>.</param>
    /// <param name="logger">Receives progress and unreadable sitemaps.</param>
    public SiteLinkChecker(IHttpClientFactory httpClientFactory, ILogger<SiteLinkChecker> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<LinkCheckReport> CheckAsync(string startUrl, LinkCheckOptions? options = null, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(startUrl, UriKind.Absolute, out var start) ||
            (start.Scheme != Uri.UriSchemeHttp && start.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("The start address must be an absolute http or https address.", nameof(startUrl));
        }

        options ??= new LinkCheckOptions();
        using var client = _httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = Timeout.InfiniteTimeSpan; // Each request has its own limit
        var robots = new RobotsTxtParser(_httpClientFactory, options.UserAgent, _logger);
        return await new Run(client, robots, options, _logger).ExecuteAsync(start, ct).ConfigureAwait(false);
    }

    /// <summary>An address, and every place that links to it.</summary>
    private sealed class Target(Uri url)
    {
        public Uri Url { get; } = url;
        public HashSet<(string Page, string Fragment)> References { get; } = [];
        public Answer? Answer { get; set; }
    }

    private sealed record Answer(Uri FinalUrl, IReadOnlyList<LinkRedirect> Redirects)
    {
        public HttpStatusCode? Status { get; init; }
        public string? Failure { get; init; }
        public bool TooManyRedirects { get; init; }
        public string? Body { get; init; }
    }

    /// <summary>One check. Only requests run at the same time; everything else runs on one logical thread.</summary>
    private sealed class Run(HttpClient client, RobotsTxtParser robots, LinkCheckOptions options, ILogger logger)
    {
        private const int MaxBodyBytes = 10 * 1024 * 1024;
        private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(60);

        private readonly Dictionary<string, Target> _targets = new(StringComparer.Ordinal);
        private readonly Queue<Target> _queue = new();
        private readonly Dictionary<string, HashSet<string>> _anchors = new(StringComparer.Ordinal);
        private readonly HashSet<string> _pagesNotRead = new(StringComparer.Ordinal);
        private readonly HashSet<string> _overLimit = new(StringComparer.Ordinal);
        private readonly HashSet<string> _disallowed = new(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _invalid = new(StringComparer.Ordinal);
        private readonly HashSet<string> _siteHosts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTimeOffset> _nextRequest = new(StringComparer.OrdinalIgnoreCase);
        private readonly Regex[] _exclude = [.. options.ExcludePatterns.Select(pattern =>
            new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))];
        private int _pagesRead;

        public async Task<LinkCheckReport> ExecuteAsync(Uri start, CancellationToken ct)
        {
            var startedAt = DateTimeOffset.UtcNow;
            var clock = Stopwatch.StartNew();
            _siteHosts.Add(start.Authority);

            // The start page comes first, because a redirect can show that the site has another name.
            var first = new Target(start);
            _targets.Add(Key(start), first);
            first.Answer = await RequestAsync(start, ct).ConfigureAwait(false);
            _siteHosts.Add(first.Answer.FinalUrl.Authority);
            if (first.Answer.Body is null && first.Answer.Redirects.Count > 0 && first.Answer.Status is HttpStatusCode.OK)
            {
                // Read before the new name was known
                first.Answer = await RequestAsync(start, ct).ConfigureAwait(false);
            }

            if (options.RespectRobotsTxt)
            {
                await robots.ProcessRobotsTxtAsync(first.Answer.FinalUrl.AbsoluteUri, ct).ConfigureAwait(false);
            }

            ReadPage(first.Answer);
            if (options.ReadSitemap)
            {
                await ReadSitemapAsync(new Uri(first.Answer.FinalUrl, "/sitemap.xml"), ct).ConfigureAwait(false);
            }

            await RequestAllAsync(ct).ConfigureAwait(false);
            var issues = FindIssues(out var redirected, out var anchorsChecked);
            return new LinkCheckReport
            {
                StartUrl = start.AbsoluteUri,
                StartedAt = startedAt,
                Duration = clock.Elapsed,
                PagesRead = _pagesRead,
                LinksChecked = _targets.Count,
                LinksRedirected = redirected,
                AnchorsChecked = anchorsChecked,
                SkippedByRobotsTxt = _disallowed.Count,
                SkippedByLimit = _pagesNotRead.Count + _overLimit.Count,
                Issues = issues
            };
        }

        private async Task RequestAllAsync(CancellationToken ct)
        {
            var running = new Dictionary<Task<Answer>, Target>();
            while (_queue.Count > 0 || running.Count > 0)
            {
                while (_queue.Count > 0 && running.Count < Math.Max(1, options.MaxConcurrentRequests))
                {
                    var target = _queue.Dequeue();
                    running.Add(RequestAsync(target.Url, ct), target);
                }

                var done = await Task.WhenAny(running.Keys).ConfigureAwait(false);
                running.Remove(done, out var finished);
                var answer = await done.ConfigureAwait(false);
                ReadPage(answer);
                finished!.Answer = answer with { Body = null }; // Not needed any more
            }
        }

        /// <summary>Notes the page's anchors and links. A page that several addresses lead to is read once.</summary>
        private void ReadPage(Answer answer)
        {
            var key = Key(answer.FinalUrl);
            if (answer.Body is null || _anchors.ContainsKey(key))
            {
                return;
            }

            var document = new HtmlDocument();
            document.LoadHtml(answer.Body);
            _anchors.Add(key, HtmlLinkReader.ReadAnchors(document));
            if (_pagesRead >= options.MaxPages)
            {
                _pagesNotRead.Add(key);
                return;
            }

            _pagesRead++;
            foreach (var link in HtmlLinkReader.ReadLinks(document, answer.FinalUrl).Where(link => link.IsPage || options.CheckFiles))
            {
                if (link.Target is not null)
                {
                    AddLink(link.Target, key);
                }
                else
                {
                    if (!_invalid.TryGetValue(link.Text, out var pages))
                    {
                        _invalid.Add(link.Text, pages = new HashSet<string>(StringComparer.Ordinal));
                    }

                    pages.Add(key);
                }
            }
        }

        private void AddLink(Uri url, string page)
        {
            var key = Key(url);
            if (!_targets.TryGetValue(key, out var target))
            {
                var isSite = IsSite(url);
                // Cloudflare adds /cdn-cgi/ addresses to pages. They are not the site's own links.
                if ((!isSite && !options.CheckExternalLinks) ||
                    url.AbsolutePath.StartsWith("/cdn-cgi/", StringComparison.OrdinalIgnoreCase) ||
                    _exclude.Any(pattern => pattern.IsMatch(url.AbsoluteUri)))
                {
                    return;
                }

                if (isSite && options.RespectRobotsTxt && !robots.IsAllowed(key))
                {
                    _disallowed.Add(key);
                    return;
                }

                if (_targets.Count >= options.MaxLinks)
                {
                    _overLimit.Add(key);
                    return;
                }

                target = new Target(new Uri(key)); // Links to other parts of the page share it
                _targets.Add(key, target);
                _queue.Enqueue(target);
            }

            target.References.Add((page, url.Fragment.TrimStart('#')));
        }

        private async Task ReadSitemapAsync(Uri sitemap, CancellationToken ct)
        {
            var waiting = new Queue<Uri>([sitemap]);
            for (var count = 0; waiting.Count > 0 && count < 20; count++)
            {
                var url = waiting.Dequeue();
                try
                {
                    await WaitForTurnAsync(url, ct).ConfigureAwait(false);
                    using var response = await SendAsync(url, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        continue; // A site does not need a sitemap
                    }

                    var root = XDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Root;
                    foreach (var location in root?.Elements().SelectMany(entry => entry.Elements()).Where(element => element.Name.LocalName == "loc") ?? [])
                    {
                        if (!Uri.TryCreate(url, location.Value.Trim(), out var entry))
                        {
                            continue;
                        }

                        if (root!.Name.LocalName == "sitemapindex")
                        {
                            waiting.Enqueue(entry);
                        }
                        else
                        {
                            AddLink(entry, url.AbsoluteUri);
                        }
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or XmlException || IsTimeout(ex, ct))
                {
                    logger.LogWarning(ex, "The sitemap {Url} could not be read", LoggingUtility.SanitizeUrl(url.AbsoluteUri));
                }
            }
        }

        private async Task<Answer> RequestAsync(Uri url, CancellationToken ct)
        {
            var redirects = new List<LinkRedirect>();
            var tries = 0;
            while (true)
            {
                await WaitForTurnAsync(url, ct).ConfigureAwait(false);
                try
                {
                    // Not HEAD: many servers answer it differently
                    using var response = await SendAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    url = response.RequestMessage?.RequestUri ?? url;
                    var status = response.StatusCode;
                    if (status is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable && tries++ < 2)
                    {
                        Pause(url, response.Headers.RetryAfter);
                        continue;
                    }

                    if ((int)status is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } location)
                    {
                        var next = new Uri(url, location);
                        redirects.Add(new LinkRedirect(Key(url), next.AbsoluteUri, (int)status));
                        if (redirects.Count > options.MaxRedirects)
                        {
                            return new Answer(next, redirects) { Status = status, TooManyRedirects = true };
                        }

                        if (next.Scheme != Uri.UriSchemeHttp && next.Scheme != Uri.UriSchemeHttps)
                        {
                            return new Answer(next, redirects) { Failure = $"Redirects to an address that starts with {next.Scheme}:" };
                        }

                        url = next;
                        continue;
                    }

                    var isPage = response.IsSuccessStatusCode && IsSite(url) &&
                        response.Content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml";
                    return new Answer(url, redirects)
                    {
                        Status = status,
                        Body = isPage ? await ReadBodyAsync(response.Content, ct).ConfigureAwait(false) : null
                    };
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or UriFormatException || IsTimeout(ex, ct))
                {
                    if (ex is not UriFormatException && tries++ < 1)
                    {
                        continue;
                    }

                    var reason = ex switch
                    {
                        HttpRequestException { HttpRequestError: not HttpRequestError.Unknown } http => http.HttpRequestError.ToString(),
                        OperationCanceledException => $"No complete answer in {options.TimeoutSeconds} seconds",
                        _ => ex.Message
                    };
                    return new Answer(url, redirects) { Failure = reason };
                }
            }
        }

        private async Task<HttpResponseMessage> SendAsync(Uri url, HttpCompletionOption completion, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,*/*;q=0.8");
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.5");
            logger.LogDebug("Checking {Url}", LoggingUtility.SanitizeUrl(url.AbsoluteUri));
            return await client.SendAsync(request, completion, limit.Token).ConfigureAwait(false);
        }

        private async Task<string> ReadBodyAsync(HttpContent content, CancellationToken ct)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            using var body = new MemoryStream();
            var stream = await content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                var buffer = new byte[81920];
                int read;
                while (body.Length < MaxBodyBytes && (read = await stream.ReadAsync(buffer, limit.Token).ConfigureAwait(false)) > 0)
                {
                    body.Write(buffer, 0, read);
                }
            }

            var encoding = Encoding.UTF8;
            try
            {
                if (content.Headers.ContentType?.CharSet is { Length: > 0 } name)
                {
                    encoding = Encoding.GetEncoding(name.Trim('"'));
                }
            }
            catch (ArgumentException)
            {
                // An unknown name: UTF-8 is the best guess
            }

            return encoding.GetString(body.GetBuffer(), 0, (int)body.Length);
        }

        private async Task WaitForTurnAsync(Uri url, CancellationToken ct)
        {
            while (true)
            {
                TimeSpan wait;
                lock (_nextRequest)
                {
                    var now = DateTimeOffset.UtcNow;
                    wait = _nextRequest.TryGetValue(url.Authority, out var next) ? next - now : TimeSpan.Zero;
                    if (wait <= TimeSpan.Zero)
                    {
                        _nextRequest[url.Authority] = now.AddMilliseconds(Math.Max(0, options.RequestDelayMs));
                        return;
                    }
                }

                await Task.Delay(wait, ct).ConfigureAwait(false);
            }
        }

        /// <summary>Leaves a busy server alone for as long as it asks, up to a minute.</summary>
        private void Pause(Uri url, System.Net.Http.Headers.RetryConditionHeaderValue? retryAfter)
        {
            var pause = retryAfter?.Delta ?? (retryAfter?.Date - DateTimeOffset.UtcNow) ?? TimeSpan.FromSeconds(5);
            var until = DateTimeOffset.UtcNow + (pause > LongestPause ? LongestPause : pause);
            lock (_nextRequest)
            {
                if (!_nextRequest.TryGetValue(url.Authority, out var next) || next < until)
                {
                    _nextRequest[url.Authority] = until;
                }
            }
        }

        private List<LinkIssue> FindIssues(out int redirected, out int anchorsChecked)
        {
            redirected = 0;
            anchorsChecked = 0;
            var issues = _invalid.Select(entry => new LinkIssue
            {
                Kind = LinkIssueKind.Invalid,
                Url = entry.Key,
                FoundOn = [.. entry.Value.Order(StringComparer.Ordinal)]
            }).ToList();

            foreach (var (key, target) in _targets)
            {
                var answer = target.Answer!;
                var issue = new LinkIssue
                {
                    Kind = LinkIssueKind.Broken,
                    Url = key,
                    FoundOn = [.. target.References.Select(reference => reference.Page).Distinct().Order(StringComparer.Ordinal)],
                    StatusCode = (int?)answer.Status,
                    FinalUrl = answer.Redirects.Count > 0 ? answer.FinalUrl.AbsoluteUri : null,
                    Redirects = answer.Redirects,
                    Detail = answer.Failure
                };

                if (Classify(answer) is { } kind)
                {
                    issues.Add(issue with { Kind = kind });
                    continue;
                }

                if (answer.Redirects.Count > 0)
                {
                    redirected++;
                    if (answer.Redirects.All(step => step.StatusCode is 301 or 308))
                    {
                        issues.Add(issue with { Kind = LinkIssueKind.MovedPermanently });
                    }
                }

                if (!options.CheckAnchors || !_anchors.TryGetValue(Key(answer.FinalUrl), out var anchors))
                {
                    continue;
                }

                foreach (var group in target.References.GroupBy(reference => reference.Fragment))
                {
                    // A redirect can name a part of the page. Otherwise browsers keep the name in the link.
                    var moved = answer.Redirects.Count > 0 ? answer.FinalUrl.Fragment.TrimStart('#') : string.Empty;
                    var fragment = moved.Length > 0 ? moved : group.Key;
                    if (!NamesAnAnchor(fragment))
                    {
                        continue;
                    }

                    anchorsChecked++;
                    if (!anchors.Contains(fragment) && !anchors.Contains(Uri.UnescapeDataString(fragment)))
                    {
                        issues.Add(issue with
                        {
                            Kind = LinkIssueKind.MissingAnchor,
                            Url = group.Key.Length > 0 ? $"{key}#{group.Key}" : key,
                            FoundOn = [.. group.Select(reference => reference.Page).Order(StringComparer.Ordinal)]
                        });
                    }
                }
            }

            // A start address that moved is no link, unless it is broken
            return [.. issues.Where(issue => issue.IsError || issue.FoundOn.Count > 0).OrderBy(issue => issue.Kind).ThenBy(issue => issue.Url, StringComparer.Ordinal)];
        }

        private LinkIssueKind? Classify(Answer answer)
        {
            if (answer.TooManyRedirects)
            {
                return LinkIssueKind.TooManyRedirects;
            }

            // 999 is LinkedIn's answer to anything automated. Other sites also use 503 for that.
            return (int?)answer.Status switch
            {
                null => LinkIssueKind.Unreachable,
                401 or 403 or 407 or 429 or 999 => LinkIssueKind.Unverified,
                503 when !IsSite(answer.FinalUrl) => LinkIssueKind.Unverified,
                >= 400 => LinkIssueKind.Broken,
                _ => null
            };
        }

        // "#" and "#top" always work. "#/..." and "#!..." are routes of a script, and "#:~:" marks text.
        private static bool NamesAnAnchor(string fragment) =>
            fragment.Length > 0 && fragment[0] is not ('/' or '!') &&
            !fragment.Equals("top", StringComparison.OrdinalIgnoreCase) &&
            !fragment.Contains(":~:", StringComparison.Ordinal);

        private bool IsSite(Uri url) => _siteHosts.Contains(url.Authority);

        private static string Key(Uri url) => SiteCrawlerHelpers.WithoutFragment(url);

        private static bool IsTimeout(Exception exception, CancellationToken ct) =>
            exception is OperationCanceledException && !ct.IsCancellationRequested;
    }
}
