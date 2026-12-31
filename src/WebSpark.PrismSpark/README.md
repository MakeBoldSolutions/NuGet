# WebSpark.PrismSpark

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Highlight source code as HTML with language grammars, plugins and themes for .NET applications.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.PrismSpark.svg)](https://www.nuget.org/packages/WebSpark.PrismSpark/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.PrismSpark/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/prismspark/) | [API reference](https://nuget.makeboldspark.com/api/prismspark/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/prism/)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.PrismSpark) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.9.0**. Install only the packages your application needs.
<!-- package-branding:end -->

PrismSpark tokenizes source code and renders syntax-highlighted HTML from .NET. Existing namespaces,
language definitions, plugin hooks and theme APIs are retained from the original PrismSpark library.
The coordinated package targets .NET 10 and .NET 11.

## Install

```shell
dotnet add package WebSpark.PrismSpark --version 5.9.0
```

## Highlight code

```csharp
using WebSpark.PrismSpark;
using WebSpark.PrismSpark.Highlighting;

PrismSpark.Initialize();
var html = new HtmlHighlighter().Highlight(
    "public class Hello { }", LanguageGrammars.CSharp, "csharp");
```

The output contains encoded code and token spans. Serve a matching theme stylesheet and place the
result inside a `pre`/`code` element. Only use trusted grammar definitions and HTML renderers.

## Options, themes and plugins

`EnhancedHtmlHighlighter` accepts `HighlightOptions` for line numbers, highlighted lines and class
prefixes. `ThemedHtmlHighlighter` and `ThemeManager` expose built-in themes and generated CSS.
`PrismSpark.Initialize` registers additional grammars and built-in plugins. Initialize once during
startup before concurrent requests; custom registration belongs in that same startup phase.

The [DemoSite gallery](https://demo.makeboldspark.com/prism/) includes the editor, language examples,
theme selection, Markdown and Pug lessons. Source code is highlighted, never executed. The API
reference documents the complete exported surface.

## Compatibility and provenance

Source was consolidated from `markhazleton/WebSpark.PrismSpark` at
`021066d97b5abbd9cdb81e9d6eb6b0c69c0d799f`. Package ID and namespaces are unchanged. The first
coordinated version is 5.2.0; the original source version was 1.1.0. No earlier public flat-container
version was available during this consolidation review.

Original MIT notices are preserved in `LICENSE.txt` and the repository's `LICENSES` directory.
PrismJS's pinned upstream grammar fixtures and notice are retained with the package tests.

Built-in grammar patterns use a five-second match timeout when none is supplied. Explicit caller timeouts are retained. Hosts should also bound input sizes and handle `RegexMatchTimeoutException` for unusually expensive inputs.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.PrismSpark/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
