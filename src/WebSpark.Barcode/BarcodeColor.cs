using System.Globalization;

namespace WebSpark.Barcode;

internal sealed record BarcodeColor(byte R, byte G, byte B)
{
    internal string Hex => $"#{R:X2}{G:X2}{B:X2}";
    internal double Luminance => .2126 * Linear(R) + .7152 * Linear(G) + .0722 * Linear(B);
    private static double Linear(byte value)
    {
        var channel = value / 255.0;
        return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
    }

    internal static BarcodeColor Parse(string value)
    {
        if (value is null || value.Length != 7 || value[0] != '#' || !uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            throw new ArgumentException("Colors must use six-digit #RRGGBB notation.", nameof(value));
        return new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }
}
