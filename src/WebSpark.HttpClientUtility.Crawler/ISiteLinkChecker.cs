namespace WebSpark.HttpClientUtility.Crawler;

/// <summary>
/// Finds broken links, missing <c>#name</c> targets and moved addresses on a site.
/// </summary>
public interface ISiteLinkChecker
{
    /// <summary>
    /// Reads the pages of a site and requests every address they link to once.
    /// </summary>
    /// <param name="startUrl">The first page. Pages on the same server are read; other sites are only checked.</param>
    /// <param name="options">Limits and what to check, or null for the defaults.</param>
    /// <param name="ct">Stops the check.</param>
    /// <returns>The problems found, with the pages that contain each link.</returns>
    /// <remarks>
    /// Requests are sent from your server to every address the site links to, redirects included. If visitors can choose
    /// the start address, limit the <see cref="SiteLinkChecker.HttpClientName"/> client to public addresses.
    /// </remarks>
    /// <exception cref="ArgumentException">The start address is not an absolute http or https address.</exception>
    /// <exception cref="OperationCanceledException">The check was stopped.</exception>
    Task<LinkCheckReport> CheckAsync(string startUrl, LinkCheckOptions? options = null, CancellationToken ct = default);
}
