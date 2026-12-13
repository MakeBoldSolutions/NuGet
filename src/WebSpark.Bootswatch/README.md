# WebSpark.Bootswatch

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.Bootswatch.svg)](https://www.nuget.org/packages/WebSpark.Bootswatch/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Bootswatch/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/bootswatch/) | [API reference](https://nuget.makeboldspark.com/api/bootswatch/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/themes/)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.Bootswatch) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [Make Bold Solutions NuGet suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.1.0**. Install only the packages your application needs.
<!-- package-branding:end -->

Bootswatch themes for ASP.NET Core MVC and Razor Pages, with a theme switcher, light/dark modes, caching and a Yeti fallback.

## Framework support

The library targets **.NET 10** and can also be used by **.NET 11** hosts. Both frameworks are exercised by the suite's packaged consumer. The package shares its release version with WebSpark.HttpClientUtility and the other packages in this repository.

## Install

```bash
dotnet add package WebSpark.Bootswatch --version 5.1.0
dotnet add package WebSpark.HttpClientUtility --version 5.1.0
```

WebSpark.HttpClientUtility is a package dependency; it must also be registered in dependency injection before the Bootswatch services.

## Register services

```csharp
using WebSpark.Bootswatch;
using WebSpark.HttpClientUtility;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClientUtility();
builder.Services.AddBootswatchThemeSwitcher();

var app = builder.Build();
app.UseStaticFiles();
app.MapDefaultControllerRoute();
app.Run();
```

For Razor Pages, register and map Razor Pages in your host instead of the MVC controller route above.

## Use the theme switcher

Add the tag helper in `_ViewImports.cshtml`:

```cshtml
@addTagHelper *, WebSpark.Bootswatch
```

Place the component in your layout:

```cshtml
<bootswatch-theme-switcher />
<script src="/_content/WebSpark.Bootswatch/js/bootswatch-theme-switcher.js"></script>
```

The [sample layout](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Bootswatch/Samples/BootswatchLayout.cshtml) shows the stylesheet link, theme cookies, light/dark mode and component together. Registration validates the required HTTP services at startup.

## Themes and compatibility

Themes are obtained from [Bootswatch](https://bootswatch.com/), with Yeti available as a fallback. Legacy site-specific theme names `mom` and `texecon` resolve to Yeti. Bootstrap and Bootswatch retain their respective authorship and MIT notices in the packaged `NOTICE.txt`.

Public APIs are retained in the coordinated 5.0 suite. Review the [suite migration notes](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/MIGRATION-5.0.md) for HTTP-client behavior changes. The [historical changelog](https://github.com/MakeBoldSolutions/NuGet/blob/main/docs/history/WebSpark.Bootswatch-CHANGELOG.md) records earlier releases.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Bootswatch/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
