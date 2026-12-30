using System.Buffers.Binary;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WebSpark.Barcode;
using ZXing;
using ZXing.Common;

namespace WebSpark.Barcode.Tests;

[TestClass]
public sealed class BarcodeTests
{
    private readonly BarcodeGenerator generator = new();

    [TestMethod]
    [DataRow(BarcodeSymbology.Code128, "BOLD-2026")]
    [DataRow(BarcodeSymbology.Code39, "BOLD-2026")]
    [DataRow(BarcodeSymbology.Code93, "Bold-2026")]
    [DataRow(BarcodeSymbology.Ean13, "5901234123457")]
    [DataRow(BarcodeSymbology.Ean8, "96385074")]
    [DataRow(BarcodeSymbology.UpcA, "036000291452")]
    [DataRow(BarcodeSymbology.Itf, "1234567890")]
    [DataRow(BarcodeSymbology.Codabar, "A123456B")]
    [DataRow(BarcodeSymbology.QrCode, "Hello, 世界 🌎")]
    [DataRow(BarcodeSymbology.DataMatrix, "BOLD-2026")]
    [DataRow(BarcodeSymbology.DataMatrix, "Hello, 世界 🌎")]
    [DataRow(BarcodeSymbology.Pdf417, "BOLD-2026")]
    [DataRow(BarcodeSymbology.Pdf417, "Hello, 世界 🌎")]
    [DataRow(BarcodeSymbology.Aztec, "BOLD-2026")]
    [DataRow(BarcodeSymbology.Aztec, "Hello, 世界 🌎")]
    public void Png_DecodesToTheOriginalValue(BarcodeSymbology symbology, string value)
    {
        var result = generator.Generate(value, new() { Symbology = symbology });
        var rgb = ReadPng(result.ToPng(), out var width, out var height);
        Assert.AreEqual(result.Width, width); Assert.AreEqual(result.Height, height);
        var source = new RGBLuminanceSource(rgb, width, height, RGBLuminanceSource.BitmapFormat.RGB24);
        var reader = new BarcodeReaderGeneric { Options = new DecodingOptions { TryHarder = true } };
        var decoded = reader.Decode(source);
        Assert.IsNotNull(decoded, $"{symbology} did not scan");
        // Codabar readers omit guard characters; UPC-A can be read as EAN-13 with a leading zero.
        var expected = symbology == BarcodeSymbology.Codabar ? value[1..^1] : value;
        if (symbology == BarcodeSymbology.UpcA && decoded.Text.Length == 13) expected = "0" + expected;
        Assert.AreEqual(expected, decoded.Text);
        // Every output side retains an entirely white border.
        for (var x = 0; x < width; x++) Assert.AreEqual((byte)255, rgb[x * 3]);
        for (var y = 0; y < height; y++) Assert.AreEqual((byte)255, rgb[y * width * 3]);
    }

    [TestMethod]
    [DataRow(BarcodeSymbology.Ean13, "590123412345", "5901234123457")]
    [DataRow(BarcodeSymbology.Ean8, "9638507", "96385074")]
    [DataRow(BarcodeSymbology.UpcA, "03600029145", "036000291452")]
    public void Retail_CalculatesCheckDigitsAndPreservesLeadingZeros(BarcodeSymbology format, string data, string expected)
        => Assert.AreEqual(expected, generator.Generate(data, new() { Symbology = format }).Value);

    [TestMethod]
    [DataRow(BarcodeSymbology.Ean13, "5901234123450")]
    [DataRow(BarcodeSymbology.Ean8, "96385070")]
    [DataRow(BarcodeSymbology.UpcA, "036000291450")]
    [DataRow(BarcodeSymbology.Ean8, "٩٦٣٨٥٠٧٤")]
    [DataRow(BarcodeSymbology.Itf, "123")]
    [DataRow(BarcodeSymbology.Itf, "12ab")]
    [DataRow(BarcodeSymbology.Code39, "lowercase")]
    [DataRow(BarcodeSymbology.Code39, "B*OLD")]
    [DataRow(BarcodeSymbology.Code128, "世界")]
    [DataRow(BarcodeSymbology.Codabar, "A12eB")]
    public void InvalidValues_AreRejected(BarcodeSymbology format, string value)
        => Assert.ThrowsExactly<ArgumentException>(() => generator.Generate(value, new() { Symbology = format }));

    [TestMethod]
    public void InvalidOptionsAndOversizedInputs_AreRejected()
    {
        BarcodeOptions[] invalid = [new() { ModuleSize = 0 }, new() { ModuleSize = 9 }, new() { BarHeight = 501 },
            new() { QuietZone = 0 }, new() { QuietZone = 65 }, new() { Foreground = "red" },
            new() { Foreground = "#AAAAAA" }, new() { Background = "#000000" }, new() { Symbology = (BarcodeSymbology)999 },
            new() { ErrorCorrection = (QrErrorCorrection)999 }];
        foreach (var options in invalid) Assert.ThrowsExactly<ArgumentException>(() => generator.Generate("test", options));
        Assert.ThrowsExactly<ArgumentException>(() => generator.Generate(new('a', 81)));
        Assert.ThrowsExactly<ArgumentException>(() => generator.Generate(new('a', 2049), new() { Symbology = BarcodeSymbology.QrCode }));
        Assert.ThrowsExactly<ArgumentException>(() => generator.Generate("broken\uD800", new() { Symbology = BarcodeSymbology.QrCode }));
        Assert.ThrowsExactly<ArgumentException>(() => generator.Generate(new('a', 80), new() { ModuleSize = 8, BarHeight = 500, QuietZone = 64 }));
    }

    [TestMethod]
    public void Svg_EscapesTitleAndMatchesPngGeometry()
    {
        var result = generator.Generate("https://example.test/?x=<script>", new() { Symbology = BarcodeSymbology.QrCode, ModuleSize = 4 });
        var svg = XDocument.Parse(result.ToSvg("</title><script>alert(1)</script>"));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.AreEqual("</title><script>alert(1)</script>", svg.Root!.Element(ns + "title")!.Value);
        Assert.AreEqual(0, svg.Descendants(ns + "script").Count());
        var rgb = ReadPng(result.ToPng(), out var width, out _);
        foreach (var rect in svg.Root.Element(ns + "g")!.Elements(ns + "rect"))
        {
            int x = (int)rect.Attribute("x")!, y = (int)rect.Attribute("y")!;
            Assert.AreEqual(0, x % 4); Assert.AreEqual(0, y % 4);
            Assert.AreEqual((byte)0, rgb[(y * width + x) * 3]);
            Assert.AreEqual((byte)0, rgb[((y + (int)rect.Attribute("height")! - 1) * width + x + (int)rect.Attribute("width")! - 1) * 3]);
        }
    }

    [TestMethod]
    public void Generator_CanBeSharedWithoutLeakingState()
    {
        var svg = generator.Generate("BOLD-2026").ToSvg();
        Parallel.For(0, 20, _ => Assert.AreEqual(svg, generator.Generate("BOLD-2026").ToSvg()));
    }

    // Read the documented RGB PNG format independently of the renderer, including every chunk CRC.
    private static byte[] ReadPng(byte[] png, out int width, out int height)
    {
        CollectionAssert.AreEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
        height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4));
        using var compressed = new MemoryStream();
        for (var pos = 8; pos < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(pos, 4));
            var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var crc = uint.MaxValue;
            foreach (var value in png.AsSpan(pos + 4, length + 4))
            {
                crc ^= value;
                for (var b = 0; b < 8; b++) crc = (crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ 0xEDB88320;
            }
            Assert.AreEqual(~crc, BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos + 8 + length, 4)), type);
            if (type == "IDAT") compressed.Write(png, pos + 8, length);
            pos += length + 12;
        }
        compressed.Position = 0;
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        using var raw = new MemoryStream(); zlib.CopyTo(raw);
        var data = raw.ToArray();
        Assert.AreEqual((width * 3 + 1) * height, data.Length);
        var pixels = new byte[width * height * 3];
        for (var row = 0; row < height; row++)
        {
            Assert.AreEqual((byte)0, data[row * (width * 3 + 1)]);
            Array.Copy(data, row * (width * 3 + 1) + 1, pixels, row * width * 3, width * 3);
        }
        return pixels;
    }
}
