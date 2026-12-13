using Microsoft.Extensions.Logging;
using System.Net;
using WebSpark.Bootswatch.Model;
using WebSpark.HttpClientUtility.RequestResult;

namespace WebSpark.Bootswatch.Provider;

/// <summary>
/// Bootswatch Style Provider
/// </summary>
public class BootswatchStyleProvider(
    ILogger<BootswatchStyleProvider> logger,
    IHttpRequestResultService resultService) : IStyleProvider
{
    private const string BootswatchApiUrl = "https://bootswatch.com/api/5.json";

    // Always-available theme: served when the Bootswatch API is unavailable, and the target that
    // removed theme names resolve to. Pinned to a specific Bootswatch release.
    private static readonly StyleModel FallbackStyle = new()
    {
        name = ThemeAliases.FallbackThemeName,
        description = "A friendly foundation",
        css = "https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.css",
        cssMin = "https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css",
        cssCdn = "https://cdn.jsdelivr.net/npm/bootswatch@5.3.8/dist/yeti/bootstrap.min.css",
        preview = "https://bootswatch.com/yeti/",
        thumbnail = "https://bootswatch.com/yeti/thumbnail.png",
    };

    /// <summary>
    /// Get all available styles
    /// </summary>
    /// <returns>Collection of Bootswatch themes</returns>
    public async Task<IEnumerable<StyleModel>> GetAsync()
    {
        return await GetSiteStylesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Get a specific style by name
    /// </summary>
    /// <param name="name">The name of the style to retrieve. A removed theme name resolves to its
    /// replacement theme.</param>
    /// <returns>The requested style or an empty style model if not found</returns>
    public async Task<StyleModel> GetAsync(string name)
    {
        if (string.IsNullOrEmpty(name))
            return new StyleModel();

        name = ThemeAliases.Resolve(name);

        var styles = await GetSiteStylesAsync().ConfigureAwait(false);
        
        // Use more efficient lookup
        foreach (var style in styles)
        {
            if (string.Equals(style.name, name, StringComparison.OrdinalIgnoreCase))
            {
                return style;
            }
        }
        
        return new StyleModel();
    }

    /// <summary>
    /// Get all available site styles: the Bootswatch API themes, always including the fallback theme
    /// </summary>
    /// <returns>List of all available styles; only the fallback theme when the API is unavailable</returns>
    public async Task<List<StyleModel>> GetSiteStylesAsync()
    {
        var siteStyle = new List<StyleModel>(32);

        try
        {
            var themeRequestResult = new HttpRequestResult<BootswatchResponse>
            {
                CacheDurationMinutes = 20,
                RequestPath = BootswatchApiUrl
            };

            themeRequestResult = await resultService.HttpSendRequestResultAsync(themeRequestResult).ConfigureAwait(false);

            if (themeRequestResult.StatusCode != HttpStatusCode.OK || themeRequestResult.ResponseResults?.themes == null)
            {
                logger.LogWarning("Bootswatch API call failed with status code: {StatusCode}. Using the fallback theme.", themeRequestResult.StatusCode);
            }
            else
            {
                var themes = themeRequestResult.ResponseResults.themes;
                for (int i = 0; i < themes.Count; i++)
                {
                    siteStyle.Add(Create(themes[i]));
                }

                logger.LogInformation("Successfully loaded {Count} themes from Bootswatch API", themes.Count);
            }
        }
        catch (HttpRequestException httpEx)
        {
            logger.LogWarning(httpEx, "HTTP error occurred while fetching themes from Bootswatch API. Using the fallback theme.");
        }
        catch (TaskCanceledException tcEx) when (tcEx.InnerException is TimeoutException)
        {
            logger.LogWarning(tcEx, "Timeout occurred while fetching themes from Bootswatch API. Using the fallback theme.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error occurred while fetching themes from Bootswatch API. Using the fallback theme.");
        }

        if (!siteStyle.Exists(s => string.Equals(s.name, ThemeAliases.FallbackThemeName, StringComparison.OrdinalIgnoreCase)))
        {
            siteStyle.Add(FallbackStyle);
        }

        return siteStyle;
    }

    /// <summary>
    /// Create a StyleModel from a BootswatchStyle
    /// </summary>
    /// <param name="theme">Bootswatch theme retrieved from API</param>
    /// <returns>StyleModel for the theme</returns>
    private static StyleModel Create(BootswatchStyle theme)
    {
        return new StyleModel()
        {
            scss = theme.scss,
            scssVariables = theme.scssVariables,
            css = theme.css,
            cssCdn = theme.cssCdn,
            cssMin = theme.cssMin,
            description = theme.description,
            less = theme.less,
            lessVariables = theme.lessVariables,
            name = theme.name,
            preview = theme.preview,
            thumbnail = theme.thumbnail
        };
    }
}

