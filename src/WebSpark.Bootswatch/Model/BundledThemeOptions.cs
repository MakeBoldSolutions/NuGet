namespace WebSpark.Bootswatch.Model;

/// <summary>
/// Settings for the themes that ship inside the package. See
/// <see cref="BootswatchExtensions.AddBootswatchBundledThemes"/>.
/// </summary>
public class BundledThemeOptions
{
    private readonly List<StyleModel> _customThemes = [];

    /// <summary>
    /// Gets or sets the URL path the bundled themes are served from. Change it only when the site runs
    /// under a sub-path, for example <c>/my-app/_content/WebSpark.Bootswatch/themes</c>.
    /// </summary>
    public string ThemesPath { get; set; } = "/_content/WebSpark.Bootswatch/themes";

    /// <summary>
    /// Gets the themes added with <see cref="AddTheme"/>, in the order they were added.
    /// </summary>
    public IReadOnlyList<StyleModel> CustomThemes => _customThemes;

    /// <summary>
    /// Adds a theme that the site serves itself. A theme with the same name as a bundled theme replaces it.
    /// </summary>
    /// <param name="name">The name shown in the theme switcher and stored in the theme cookie.</param>
    /// <param name="stylesheetUrl">The URL of a complete Bootstrap stylesheet.</param>
    /// <param name="description">An optional short description.</param>
    /// <returns>The same options, so calls can be chained.</returns>
    /// <exception cref="ArgumentException">The name or URL is blank, or the name was already added.</exception>
    public BundledThemeOptions AddTheme(string name, string stylesheetUrl, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(stylesheetUrl);
        if (_customThemes.Exists(theme => string.Equals(theme.name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"A theme named '{name}' was already added.", nameof(name));
        }

        _customThemes.Add(new StyleModel
        {
            name = name,
            description = description,
            css = stylesheetUrl,
            cssMin = stylesheetUrl,
            cssCdn = stylesheetUrl,
        });
        return this;
    }
}
