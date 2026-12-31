# WebSpark.TailwindThemes

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Apply ready-made Tailwind CSS themes to ASP.NET Core applications using shared class names.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.TailwindThemes.svg)](https://www.nuget.org/packages/WebSpark.TailwindThemes/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.TailwindThemes/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/tailwind-themes/) | [API reference](https://nuget.makeboldspark.com/api/tailwind-themes/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/Home/Packages)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.TailwindThemes) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.9.0**. Install only the packages your application needs.
<!-- package-branding:end -->

Tailwind CSS themes for ASP.NET Core, ready to link. You write HTML with a small set of `spk-` class names, and each theme styles it in its own way. Your project needs no Node.js, no Tailwind build and no CDN.

## Install

```bash
dotnet add package WebSpark.TailwindThemes --version 5.9.0
```

## Link a theme

```html
<link rel="stylesheet" href="/_content/WebSpark.TailwindThemes/themes/blueprint/spk.min.css" />
<button type="button" class="spk-btn spk-btn--primary">Save</button>
```

Your app must serve static files with `app.MapStaticAssets()` or `app.UseStaticFiles()`. Nothing needs to be registered.

| Theme | Folder | Look |
| --- | --- | --- |
| Blueprint | `blueprint` | A dense drafting sheet. On wide screens the header becomes a sidebar. |
| Gazette | `gazette` | A printed newspaper. Table rows become entries in two columns. |
| Make Bold Cards | `make-bold-cards` | Rust and cream. Table rows become cards. |

## Let visitors choose

`TailwindThemeCatalog` lists the themes, so you can build a picker and check a visitor's choice:

```csharp
using WebSpark.TailwindThemes;

foreach (var theme in TailwindThemeCatalog.All)
    Console.WriteLine($"{theme.Name}: {theme.Url}");

var chosen = TailwindThemeCatalog.Find(Request.Cookies["theme"]) ?? TailwindThemeCatalog.All[0];
```

`Url` starts at the root of the site. If your site runs under a sub-path, use `Url.Content("~" + theme.Url)`.

## Write the HTML

- The full list of classes and `--spk-` variables is in `/_content/WebSpark.TailwindThemes/themes/spk-contract.json`.
- State comes from HTML attributes: `aria-current`, `aria-invalid`, `disabled` and `open`.
- Themes may lay out a table as cards or columns, so give tables explicit roles (`table`, `row`, `cell`) and give each cell a `data-label`, such as `data-label="Location"`. The themes look for the labels `Employee`, `Department`, `Location`, `Age` and `Actions`, which come from the sample app.
- Light and dark use `data-bs-theme="light"` or `"dark"` on `<html>`. Without it, pages follow the visitor's system setting, even when JavaScript is off.

[UISampleSpark](https://github.com/MakeBoldSolutions/UISampleSpark) is a complete sample app that uses these class names.

## Use with Bootstrap themes

[WebSpark.Bootswatch](https://www.nuget.org/packages/WebSpark.Bootswatch/) has Bootstrap themes for the same class names, so visitors can switch between the two frameworks without any change to your HTML. The packages do not depend on each other. Both are built from one list of classes.

## Good to know

- Each stylesheet is complete. Link one theme at a time, and do not add Tailwind or Bootstrap for the `spk-` classes.
- Tailwind's utility classes, such as `flex` or `p-4`, are not included.
- All three themes passed automated WCAG 2.2 AA checks on a sample app, in light and dark.
- Blueprint and Gazette use fonts that visitors already have, so they look slightly different on each system. Make Bold Cards includes its fonts, for Latin and extended Latin characters.

## License

MIT. The stylesheets include Tailwind CSS (MIT), and Make Bold Cards includes fonts under the SIL Open Font License. See `NOTICE.txt`.
