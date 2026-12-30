using System.Text.Json.Serialization;

namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>What is wrong with a link. JSON contains the name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LinkIssueKind>))]
public enum LinkIssueKind
{
    /// <summary>The server answered with an error, such as 404.</summary>
    Broken,

    /// <summary>There was no answer: unknown server, refused connection, certificate problem or timeout.</summary>
    Unreachable,

    /// <summary>The link redirects more often than allowed, usually in a circle.</summary>
    TooManyRedirects,

    /// <summary>The page exists, but nothing on it has the name after <c>#</c>.</summary>
    MissingAnchor,

    /// <summary>The address is not valid.</summary>
    Invalid,

    /// <summary>The link works, but the address has moved permanently. Link to <see cref="LinkIssue.FinalUrl"/> instead.</summary>
    MovedPermanently,

    /// <summary>The server refused to tell, for example because a sign-in is needed or it blocks automated requests.</summary>
    Unverified
}

/// <summary>One step of a redirect.</summary>
/// <param name="From">The address that redirected.</param>
/// <param name="To">The address it redirected to.</param>
/// <param name="StatusCode">The redirect status, such as 301 or 302.</param>
public sealed record LinkRedirect(string From, string To, int StatusCode);

/// <summary>A link with a problem, and the pages to correct.</summary>
public sealed record LinkIssue
{
    /// <summary>What is wrong.</summary>
    public required LinkIssueKind Kind { get; init; }

    /// <summary>The address as linked.</summary>
    public required string Url { get; init; }

    /// <summary>The pages that contain the link. The sitemap's address when only the sitemap lists it.</summary>
    public required IReadOnlyList<string> FoundOn { get; init; }

    /// <summary>The last status, or null when there was no answer.</summary>
    public int? StatusCode { get; init; }

    /// <summary>The address after all redirects, or null when the link did not redirect.</summary>
    public string? FinalUrl { get; init; }

    /// <summary>Each redirect, in order.</summary>
    public IReadOnlyList<LinkRedirect> Redirects { get; init; } = [];

    /// <summary>Why there was no answer, when known.</summary>
    public string? Detail { get; init; }

    /// <summary>True when the link does not work. Moved and unverified links are not errors.</summary>
    public bool IsError => Kind is not (LinkIssueKind.MovedPermanently or LinkIssueKind.Unverified);
}

/// <summary>The result of checking the links of a site.</summary>
public sealed record LinkCheckReport
{
    /// <summary>The address the check started from.</summary>
    public required string StartUrl { get; init; }

    /// <summary>When the check started, in UTC.</summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>How long the check took.</summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>Pages whose links were read.</summary>
    public required int PagesRead { get; init; }

    /// <summary>Different addresses requested.</summary>
    public required int LinksChecked { get; init; }

    /// <summary>Links that redirected and then worked, permanent or not.</summary>
    public required int LinksRedirected { get; init; }

    /// <summary><c>#name</c> links compared with the page they point to.</summary>
    public required int AnchorsChecked { get; init; }

    /// <summary>Addresses left out because robots.txt disallows them.</summary>
    public required int SkippedByRobotsTxt { get; init; }

    /// <summary>Pages not read, and addresses not requested, because a limit was reached.</summary>
    public required int SkippedByLimit { get; init; }

    /// <summary>All problems, errors first.</summary>
    public required IReadOnlyList<LinkIssue> Issues { get; init; }

    /// <summary>True when at least one link does not work.</summary>
    public bool HasErrors => Issues.Any(issue => issue.IsError);
}
