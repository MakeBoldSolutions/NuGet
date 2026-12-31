# WebSpark.Barcode

<!-- package-branding:start -->
[![Make Bold Solutions](https://raw.githubusercontent.com/MakeBoldSolutions/NuGet/main/docs/branding/make-bold-solutions.png)](https://makeboldsolutions.com)

Generate barcodes and QR codes as SVG or PNG with input validation, retail check digits and fully managed rendering.

Part of **MakeBoldSpark**. Developed by [Mark Hazleton](https://markhazleton.com) and [Make Bold Solutions](https://makeboldsolutions.com).

[![NuGet](https://img.shields.io/nuget/v/WebSpark.Barcode.svg)](https://www.nuget.org/packages/WebSpark.Barcode/)
[![MIT license](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Barcode/LICENSE.txt)
[![Build](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml/badge.svg)](https://github.com/MakeBoldSolutions/NuGet/actions/workflows/ci.yml)

[Documentation](https://nuget.makeboldspark.com/packages/barcode/) | [API reference](https://nuget.makeboldspark.com/api/barcode/) | [DemoSite by MakeBoldSpark](https://demo.makeboldspark.com/barcode)

[Source](https://github.com/MakeBoldSolutions/NuGet/tree/main/src/WebSpark.Barcode) | [Issues](https://github.com/MakeBoldSolutions/NuGet/issues) | [MakeBoldSpark package suite](https://github.com/MakeBoldSolutions/NuGet)

Release: **5.8.1**. Install only the packages your application needs.
<!-- package-branding:end -->

Generate twelve barcode formats as SVG or PNG on Windows, Linux and macOS. Encoding uses ZXing.Net; rendering uses managed .NET code. No System.Drawing, native graphics library, font installation, web framework or network service is required.

## Install

```sh
dotnet add package WebSpark.Barcode --version 5.8.1
```

## Generate a barcode

```csharp
using WebSpark.Barcode;

var generator = new BarcodeGenerator();
var barcode = generator.Generate("BOLD-2026", new() { Symbology = BarcodeSymbology.Code128 });
File.WriteAllText("barcode.svg", barcode.ToSvg("Inventory label"));
File.WriteAllBytes("barcode.png", barcode.ToPng());

var qr = generator.Generate("https://demo.makeboldspark.com/barcode", new()
{
    Symbology = BarcodeSymbology.QrCode,
    ModuleSize = 5,
    ErrorCorrection = QrErrorCorrection.High
});
```

## Formats, options and limits

Supported formats: Code 128, Code 39, Code 93, EAN-13, EAN-8, UPC-A, ITF (Interleaved 2 of 5), Codabar, QR Code, Data Matrix, PDF417 and Aztec.

EAN-13, EAN-8 and UPC-A accept data digits alone and calculate the final check digit. Supplied check digits are validated rather than replaced. `BarcodeResult.Value` contains the actual encoded value. Data is never silently uppercased, trimmed or truncated.

`BarcodeOptions` sets module size (1–8 pixels), linear bar height (24–500 pixels), quiet zone and foreground/background colors in #RRGGBB form. Outputs use whole modules, protected quiet zones and dark-on-light contrast of at least 4.5:1. Labels belong outside the symbol; `ToSvg(title)` adds an escaped accessible title, not printed text. Never stretch the output or crop its quiet zone. Verify a printed symbol with the target scanner; these defaults do not certify GS1 compliance.

Generation is stateless and thread-safe. Invalid input throws `ArgumentException`. Inputs are bounded to 2,048 UTF-16 characters (80 for linear formats), and output is bounded to four million pixels before raster allocation. Some formats have smaller encoding capacities. QR error correction defaults to Medium. UTF-8 is used for matrix formats.

This is a redesigned API inspired by MakeBoldSolutions/barcodelib, not a binary-compatible replacement for BarcodeLib. Legacy serialization, rotation, native image formats and mutable rendering state are intentionally outside the initial scope. See the [migration guide](https://nuget.makeboldspark.com/packages/barcode/getting-started/) and packaged `NOTICE.txt` for attribution.

## License

Licensed under [MIT](https://github.com/MakeBoldSolutions/NuGet/blob/main/src/WebSpark.Barcode/LICENSE.txt). Original copyright notices are retained in the package's `LICENSE.txt`.
