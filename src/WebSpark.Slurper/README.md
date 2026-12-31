# WebSpark.Slurper

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Extract and transform XML, JSON, CSV and HTML with a consistent .NET API.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.Slurper.svg)](https://www.nuget.org/packages/WebSpark.Slurper/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Slurper/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/slurper/) | [API reference](https://nuget.makeboldspark.com/api/slurper/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/slurper/)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.Slurper) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.8.1**. Install only the packages your application needs.
<!-- package-branding:end -->

Extract XML, JSON, CSV and structured HTML into dynamic objects. Serialize results to JSON or response envelopes, register extractors through dependency injection, or use the existing static APIs.

## Install

```sh
dotnet add package WebSpark.Slurper --version 5.8.1
```

Targets **.NET 10 and .NET 11**. Suite 5.1.0 replaces the standalone 3.5.2 package's .NET 8/.NET 9/.NET 10 targets with .NET 10/.NET 11. Existing package ID, namespaces and public APIs are retained. Applications on .NET 8 or .NET 9 should remain on 3.5.2 until they upgrade.

## Extract JSON

```csharp
using WebSpark.Slurper;

var factory = new SlurperFactory();
dynamic person = factory.CreateJsonExtractor()
    .Extract("{\"name\":\"Ada\",\"age\":37}").First();
Console.WriteLine(person.name); // Ada
```

Property names are sanitized to alphanumeric characters. For example, `product_catalog` becomes `productcatalog`. Arrays are wrapped in an object with a `<name>List` property: `root.productcatalog.products.productsList`.

## Dependency injection

```csharp
using WebSpark.Slurper.Extensions;

services.AddSlurper();
```

Inject `ISlurperFactory`, `IXmlExtractor`, `IJsonExtractor`, `ICsvExtractor` or `IHtmlExtractor`. Extract from a string, a file or asynchronously. Only retrieve remote URLs from trusted sources with application-level destination controls.

## Formats and serialization

Use `CreateXmlExtractor()`, `CreateCsvExtractor()` and `CreateHtmlExtractor()` for the other formats. HTML support expects structured, XML-compatible markup; it is not a browser DOM or a general HTML5 parser.

`WebSpark.Slurper.Serializers.SerializerFactory` creates JSON serializers with indentation, null handling, camel case and metadata envelopes. Legacy `XmlSlurper.ParseText` and `JsonSlurper.ParseText` remain available.

See the [getting started guide](https://nuget.makeboldspark.com/packages/slurper/getting-started/), [API reference](https://nuget.makeboldspark.com/api/slurper/) and [working demos](https://demo.makeboldspark.com/slurper/).

## Attribution

Based on Slurper by Jim (Dimitrios) Andrakakis, maintained by Mark Hazleton. The original MIT license is included unchanged in this package.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Slurper/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
