using System.Xml.Linq;
using ZXing.Common;

namespace WebSpark.Barcode;

/// <summary>An immutable encoded symbol. SVG and PNG use identical integer module geometry and quiet zones.</summary>
public sealed class BarcodeResult
{
    private readonly BitMatrix modules;
    private readonly int moduleSize;
    private readonly BarcodeColor foreground;
    private readonly BarcodeColor background;
    private readonly bool matrix;

    internal BarcodeResult(string value, BarcodeSymbology symbology, BitMatrix modules, int moduleSize, int quietZone,
        int width, int height, BarcodeColor foreground, BarcodeColor background, bool matrix)
    {
        Value = value; Symbology = symbology; this.modules = modules; this.moduleSize = moduleSize;
        QuietZone = quietZone; Width = width; Height = height; this.foreground = foreground;
        this.background = background; this.matrix = matrix;
    }

    /// <summary>The actual encoded value, including an automatically calculated retail check digit.</summary>
    public string Value { get; }
    /// <summary>The encoded barcode format.</summary>
    public BarcodeSymbology Symbology { get; }
    /// <summary>Output width in pixels, including quiet zones.</summary>
    public int Width { get; }
    /// <summary>Output height in pixels, including quiet zones.</summary>
    public int Height { get; }
    /// <summary>Quiet zone on every side, in modules.</summary>
    public int QuietZone { get; }
    /// <summary>Width of the encoded grid, excluding quiet zones.</summary>
    public int ModuleColumns => modules.Width;
    /// <summary>Height of the encoded grid. Linear barcodes have one row.</summary>
    public int ModuleRows => modules.Height;

    /// <summary>Renders a self-contained SVG. The optional accessible title is XML-escaped.</summary>
    /// <param name="title">Accessible image title. Defaults to the format name; data is not embedded as text.</param>
    public string ToSvg(string? title = null)
    {
        XNamespace ns = "http://www.w3.org/2000/svg";
        var svg = new XElement(ns + "svg", new XAttribute("width", Width), new XAttribute("height", Height),
            new XAttribute("viewBox", $"0 0 {Width} {Height}"), new XAttribute("role", "img"),
            new XAttribute("aria-labelledby", "barcode-title"), new XAttribute("shape-rendering", "crispEdges"),
            new XElement(ns + "title", new XAttribute("id", "barcode-title"), title ?? Symbology.ToString()),
            new XElement(ns + "rect", new XAttribute("width", Width), new XAttribute("height", Height), new XAttribute("fill", background.Hex)));
        var bars = new XElement(ns + "g", new XAttribute("fill", foreground.Hex));
        var offset = QuietZone * moduleSize;
        for (var y = 0; y < modules.Height; y++)
        {
            for (var x = 0; x < modules.Width; x++)
            {
                if (!modules[x, y]) continue;
                var start = x;
                while (x + 1 < modules.Width && modules[x + 1, y]) x++;
                bars.Add(new XElement(ns + "rect", new XAttribute("x", offset + start * moduleSize),
                    new XAttribute("y", offset + (matrix ? y * moduleSize : 0)),
                    new XAttribute("width", (x - start + 1) * moduleSize),
                    new XAttribute("height", matrix ? moduleSize : Height - 2 * offset)));
            }
        }
        svg.Add(bars);
        return svg.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Renders an RGB PNG using only managed .NET compression; no fonts or native libraries are required.</summary>
    public byte[] ToPng() => PngRenderer.Render(Width, Height, (x, y) =>
    {
        var offset = QuietZone * moduleSize;
        if (x < offset || x >= Width - offset || y < offset || y >= Height - offset) return background;
        return modules[(x - offset) / moduleSize, matrix ? (y - offset) / moduleSize : 0] ? foreground : background;
    });
}
