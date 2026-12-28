using System.Text.Json;

namespace WebSpark.TailwindThemes;

/// <summary>
/// The Tailwind CSS themes in this package. Each is one complete stylesheet for the <c>spk-</c> class names
/// listed in <see cref="ContractUrl"/>. Nothing needs to be registered.
/// </summary>
public static class TailwindThemeCatalog
{
    /// <summary>The folder that serves the themes, from the root of the site.</summary>
    public const string ThemesPath = "/_content/WebSpark.TailwindThemes/themes";

    /// <summary>The list of <c>spk-</c> classes and variables that every theme supports, as JSON.</summary>
    public const string ContractUrl = ThemesPath + "/spk-contract.json";

    /// <summary>Every theme, sorted by slug.</summary>
    public static IReadOnlyList<TailwindTheme> All { get; } = ReadCatalog();

    /// <summary>Finds a theme by slug or name, ignoring case. It is safe to pass text from a request.</summary>
    /// <param name="slugOrName">The slug or the name.</param>
    /// <returns>The theme, or null when there is none.</returns>
    public static TailwindTheme? Find(string? slugOrName) => All.FirstOrDefault(theme =>
        string.Equals(theme.Slug, slugOrName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(theme.Name, slugOrName, StringComparison.OrdinalIgnoreCase));

    private static TailwindTheme[] ReadCatalog()
    {
        var assembly = typeof(TailwindThemeCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream("WebSpark.TailwindThemes.Themes.catalog.json")
            ?? throw new InvalidOperationException("The theme catalog is missing from the assembly.");

        // The version makes browsers fetch the new files after a package upgrade.
        var version = assembly.GetName().Version!.ToString(3);
        return [.. JsonSerializer.Deserialize<Entry[]>(stream, JsonSerializerOptions.Web)!
            .Select(theme => new TailwindTheme(theme.Slug, theme.Name, theme.Description, $"{ThemesPath}/{theme.Slug}/spk.min.css?v={version}"))];
    }

    private sealed record Entry(string Slug, string Name, string Description);
}
