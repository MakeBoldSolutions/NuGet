
namespace WebSpark.Bootswatch.Model;

/// <summary>
/// Class StyleModel.
/// </summary>
public class StyleModel
{
#pragma warning disable IDE1006 // Naming Styles
    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    /// <value>The name.</value>
    public string? name { get; set; }

    /// <summary>
    /// Gets or sets the description.
    /// </summary>
    /// <value>The description.</value>
    public string? description { get; set; }

    /// <summary>
    /// Gets or sets the thumbnail.
    /// </summary>
    /// <value>The thumbnail.</value>
    public string? thumbnail { get; set; }

    /// <summary>
    /// Gets or sets the preview.
    /// </summary>
    /// <value>The preview.</value>
    public string? preview { get; set; }

    /// <summary>
    /// Gets or sets the CSS.
    /// </summary>
    /// <value>The CSS.</value>
    public string? css { get; set; }

    /// <summary>
    /// Gets or sets the CSS minimum.
    /// </summary>
    /// <value>The CSS minimum.</value>
    public string? cssMin { get; set; }

    /// <summary>
    /// Gets or sets the CSS CDN.
    /// </summary>
    /// <value>The CSS CDN.</value>
    public string? cssCdn { get; set; }

    /// <summary>
    /// Gets or sets the URL of the theme's stylesheet for <c>spk-</c> classes. It is a complete stylesheet, so
    /// use it instead of the Bootstrap one. Only bundled themes have it.
    /// </summary>
    /// <value>The stylesheet URL, or null.</value>
    public string? spkCss { get; set; }

    /// <summary>
    /// Gets or sets the less.
    /// </summary>
    /// <value>The less.</value>
    public string? less { get; set; }

    /// <summary>
    /// Gets or sets the less variables.
    /// </summary>
    /// <value>The less variables.</value>
    public string? lessVariables { get; set; }

#pragma warning disable CRRSP08 // A misspelled word has been found
    /// <summary>
    /// Gets or sets the SCSS.
    /// </summary>
    /// <value>The SCSS.</value>
    public string? scss { get; set; }

    /// <summary>
    /// Gets or sets the SCSS variables.
    /// </summary>
    /// <value>The SCSS variables.</value>
    public string? scssVariables { get; set; }
#pragma warning restore CRRSP08 // A misspelled word has been found
#pragma warning restore IDE1006 // Naming Styles
}
