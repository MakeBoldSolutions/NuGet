using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebSpark.Bootswatch.Model;

namespace WebSpark.Bootswatch.Provider;

/// <summary>
/// Provides the themes that ship inside the package, plus any the site adds. It makes no network requests.
/// </summary>
public class BundledStyleProvider : IStyleProvider
{
    private static readonly Lazy<CatalogEntry[]> Catalog = new(ReadCatalog);

    // Added to each URL so that browsers fetch the new files after a package upgrade.
    private static readonly string Version = typeof(BundledStyleProvider).Assembly.GetName().Version!.ToString(3);

    private readonly List<StyleModel> _styles;

    /// <summary>
    /// Initializes a new instance of the <see cref="BundledStyleProvider"/> class.
    /// </summary>
    /// <param name="options">The bundled theme settings.</param>
    public BundledStyleProvider(IOptions<BundledThemeOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var path = options.Value.ThemesPath.TrimEnd('/');
        var custom = options.Value.CustomThemes;
        _styles = Catalog.Value
            .Where(theme => !custom.Any(added => NamesMatch(added.name, theme.Name)))
            .Select(theme => Create(theme, path))
            .Concat(custom)
            .OrderBy(theme => theme.name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Gets every bundled and added theme, sorted by name.
    /// </summary>
    /// <returns>The available themes.</returns>
    public Task<IEnumerable<StyleModel>> GetAsync() => Task.FromResult<IEnumerable<StyleModel>>(_styles);

    /// <summary>
    /// Gets a theme by name, ignoring case. The removed names <c>mom</c> and <c>texecon</c> return Yeti,
    /// unless the site added a theme with that name.
    /// </summary>
    /// <param name="name">The theme name.</param>
    /// <returns>The theme, or an empty model when no theme has that name.</returns>
    public Task<StyleModel> GetAsync(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return Task.FromResult(new StyleModel());
        }

        var style = _styles.Find(theme => NamesMatch(theme.name, name))
            ?? _styles.Find(theme => NamesMatch(theme.name, ThemeAliases.Resolve(name)));
        return Task.FromResult(style ?? new StyleModel());
    }

    private static bool NamesMatch(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static StyleModel Create(CatalogEntry theme, string path)
    {
        var folder = $"{path}/{theme.Slug}";
        var url = $"{folder}/bootstrap.min.css?v={Version}";
        return new StyleModel
        {
            name = theme.Name,
            description = theme.Description,
            preview = theme.Preview,
            css = url,
            cssMin = url,
            cssCdn = url,
            spkCss = $"{folder}/spk.min.css?v={Version}",
        };
    }

    private static CatalogEntry[] ReadCatalog()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WebSpark.Bootswatch.Themes.catalog.json")
            ?? throw new InvalidOperationException("The bundled theme catalog is missing from the assembly.");
        return JsonSerializer.Deserialize<CatalogEntry[]>(stream, JsonSerializerOptions.Web)!;
    }

    private sealed record CatalogEntry(string Slug, string Name, string Description, string Source, string? Preview);
}
