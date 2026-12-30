namespace WebSpark.Barcode;

/// <summary>Rendering and encoding settings. Dimensions are derived from whole modules, never stretched.</summary>
public sealed record BarcodeOptions
{
    /// <summary>The format to generate. Defaults to Code 128.</summary>
    public BarcodeSymbology Symbology { get; init; } = BarcodeSymbology.Code128;

    /// <summary>Pixels per module, from 1 to 8. Defaults to 3.</summary>
    public int ModuleSize { get; init; } = 3;

    /// <summary>Height of linear barcode bars in pixels, from 24 to 500. Ignored for matrix formats.</summary>
    public int BarHeight { get; init; } = 100;

    /// <summary>Additional quiet-zone modules. Null uses the format's minimum; smaller values are rejected.</summary>
    public int? QuietZone { get; init; }

    /// <summary>Dark modules, as a six-digit #RRGGBB color. Defaults to black.</summary>
    public string Foreground { get; init; } = "#000000";

    /// <summary>Light modules, as a six-digit #RRGGBB color. Defaults to white.</summary>
    public string Background { get; init; } = "#FFFFFF";

    /// <summary>QR Code error correction; defaults to Medium. Ignored by other formats.</summary>
    public QrErrorCorrection ErrorCorrection { get; init; } = QrErrorCorrection.Medium;
}
