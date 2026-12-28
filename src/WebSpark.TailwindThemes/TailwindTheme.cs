namespace WebSpark.TailwindThemes;

/// <summary>A theme in this package.</summary>
/// <param name="Slug">The theme's folder name, such as <c>make-bold-cards</c>. Use it in URLs and cookies.</param>
/// <param name="Name">The name to show to visitors.</param>
/// <param name="Description">A short description to show to visitors.</param>
/// <param name="Url">The stylesheet's URL from the root of the site, with the package version.</param>
public sealed record TailwindTheme(string Slug, string Name, string Description, string Url);
