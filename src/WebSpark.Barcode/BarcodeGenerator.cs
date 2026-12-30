using System.Text;
using ZXing;
using ZXing.Common;
using ZXing.QrCode.Internal;

namespace WebSpark.Barcode;

/// <summary>Stateless, thread-safe barcode generation without files, network access or native graphics libraries.</summary>
public sealed class BarcodeGenerator
{
    /// <summary>Maximum accepted UTF-16 input length. Linear formats have smaller limits.</summary>
    public const int MaxInputLength = 2048;

    /// <summary>Maximum output area in pixels, checked before a raster buffer is allocated.</summary>
    public const int MaxPixelCount = 4_000_000;

    /// <summary>Validates and encodes a value. The result owns its encoded modules and can render either output format.</summary>
    /// <param name="value">Data to encode; whitespace is preserved.</param>
    /// <param name="options">Optional format and rendering choices.</param>
    /// <returns>An immutable barcode result, including its normalized value.</returns>
    /// <exception cref="ArgumentException">Invalid data, unsupported choices, colors or output dimensions.</exception>
    public BarcodeResult Generate(string value, BarcodeOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        options ??= new();
        if (!Enum.IsDefined(options.Symbology)) throw new ArgumentException("Choose a supported barcode format.", nameof(options));
        if (!Enum.IsDefined(options.ErrorCorrection)) throw new ArgumentException("Choose a valid QR error correction level.", nameof(options));
        if (value.Length > MaxInputLength) throw new ArgumentException($"Use at most {MaxInputLength} characters.", nameof(value));
        try { _ = new UTF8Encoding(false, true).GetByteCount(value); }
        catch (EncoderFallbackException exception) { throw new ArgumentException("The input contains an incomplete Unicode character.", nameof(value), exception); }
        if (options.ModuleSize is < 1 or > 8) throw new ArgumentException("Module size must be between 1 and 8 pixels.", nameof(options));
        if (options.BarHeight is < 24 or > 500) throw new ArgumentException("Bar height must be between 24 and 500 pixels.", nameof(options));
        var foreground = BarcodeColor.Parse(options.Foreground);
        var background = BarcodeColor.Parse(options.Background);
        if (foreground.Luminance >= background.Luminance || (background.Luminance + .05) / (foreground.Luminance + .05) < 4.5)
            throw new ArgumentException("Use dark bars on a light background with a contrast ratio of at least 4.5:1.", nameof(options));

        var matrixFormat = IsMatrix(options.Symbology);
        var minimumQuietZone = options.Symbology switch
        {
            BarcodeSymbology.QrCode => 4,
            BarcodeSymbology.DataMatrix => 1,
            BarcodeSymbology.Pdf417 or BarcodeSymbology.Aztec => 2,
            BarcodeSymbology.Ean13 or BarcodeSymbology.UpcA => 11,
            _ => 10
        };
        var quietZone = options.QuietZone ?? minimumQuietZone;
        if (quietZone < minimumQuietZone || quietZone > 64)
            throw new ArgumentException($"Quiet zone must be between {minimumQuietZone} and 64 modules for {options.Symbology}.", nameof(options));
        value = ValidateValue(value, options.Symbology, matrixFormat);
        var hints = new Dictionary<EncodeHintType, object>
        {
            [EncodeHintType.MARGIN] = 0,
            [EncodeHintType.CHARACTER_SET] = "UTF-8"
        };
        if (options.Symbology == BarcodeSymbology.QrCode)
            hints[EncodeHintType.ERROR_CORRECTION] = options.ErrorCorrection switch
            {
                QrErrorCorrection.Low => ErrorCorrectionLevel.L,
                QrErrorCorrection.Quartile => ErrorCorrectionLevel.Q,
                QrErrorCorrection.High => ErrorCorrectionLevel.H,
                _ => ErrorCorrectionLevel.M
            };
        // PDF417's automatic text/binary switching examines individual UTF-16 chars and rejects
        // surrogate pairs. Byte compaction preserves the entire UTF-8 sequence, including emoji.
        if (options.Symbology == BarcodeSymbology.Pdf417 && value.Any(char.IsSurrogate))
            hints[EncodeHintType.PDF417_COMPACTION] = ZXing.PDF417.Internal.Compaction.BYTE;
        BitMatrix modules;
        try { modules = new MultiFormatWriter().encode(value, Format(options.Symbology), 0, 0, hints); }
        catch (Exception exception) when (exception is ArgumentException or WriterException)
        {
            throw new ArgumentException($"The value cannot be encoded as {options.Symbology}. Try a shorter value or another format.", nameof(value), exception);
        }
        var width = checked((modules.Width + 2 * quietZone) * options.ModuleSize);
        var height = matrixFormat ? checked((modules.Height + 2 * quietZone) * options.ModuleSize)
            : options.BarHeight + 2 * quietZone * options.ModuleSize;
        if ((long)width * height > MaxPixelCount || width > 16_384 || height > 16_384)
            throw new ArgumentException("The barcode is too large. Reduce the input, module size or quiet zone.", nameof(options));
        return new(value, options.Symbology, modules, options.ModuleSize, quietZone, width, height, foreground, background, matrixFormat);
    }

    /// <summary>Whether a format uses a two-dimensional grid (including stacked PDF417).</summary>
    public static bool IsMatrix(BarcodeSymbology symbology) => symbology is BarcodeSymbology.QrCode
        or BarcodeSymbology.DataMatrix or BarcodeSymbology.Pdf417 or BarcodeSymbology.Aztec;

    private static string ValidateValue(string value, BarcodeSymbology format, bool matrix)
    {
        if (matrix) return value;
        if (value.Length > 80) throw new ArgumentException("Linear barcodes accept at most 80 characters.", nameof(value));
        switch (format)
        {
            case BarcodeSymbology.Ean13: return Retail(value, 12);
            case BarcodeSymbology.Ean8: return Retail(value, 7);
            case BarcodeSymbology.UpcA: return Retail(value, 11);
            case BarcodeSymbology.Itf:
                if (value.Length % 2 != 0 || !Digits(value)) throw new ArgumentException("ITF requires an even number of ASCII digits.", nameof(value));
                break;
            case BarcodeSymbology.Code39:
                if (value.Any(c => !"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ -. $/+%".Contains(c)))
                    throw new ArgumentException("Code 39 accepts uppercase A-Z, digits, spaces and -.$/+%. Do not add * guards.", nameof(value));
                break;
            case BarcodeSymbology.Codabar:
                if (value.Length < 3 || !"ABCD".Contains(value[0]) || !"ABCD".Contains(value[^1]) || value[1..^1].Any(c => !"0123456789-$:/.+".Contains(c)))
                    throw new ArgumentException("Codabar requires A-D guards around digits and -$:/.+, for example A12345B.", nameof(value));
                break;
            default:
                if (value.Any(c => c is < ' ' or > '~')) throw new ArgumentException("This linear format accepts printable ASCII characters only. Use QR Code for Unicode.", nameof(value));
                break;
        }
        return value;
    }

    private static bool Digits(string value) => value.All(c => c is >= '0' and <= '9');

    private static string Retail(string value, int dataLength)
    {
        if ((value.Length != dataLength && value.Length != dataLength + 1) || !Digits(value))
            throw new ArgumentException($"Use {dataLength} ASCII data digits, or {dataLength + 1} digits including a valid check digit.", nameof(value));
        var sum = 0;
        for (var i = dataLength - 1; i >= 0; i--) sum += (value[i] - '0') * ((dataLength - i) % 2 == 1 ? 3 : 1);
        var check = (char)('0' + (10 - sum % 10) % 10);
        if (value.Length == dataLength) return value + check;
        if (value[^1] != check) throw new ArgumentException($"Invalid retail check digit; expected {check}.", nameof(value));
        return value;
    }

    private static BarcodeFormat Format(BarcodeSymbology symbology) => symbology switch
    {
        BarcodeSymbology.Code128 => BarcodeFormat.CODE_128,
        BarcodeSymbology.Code39 => BarcodeFormat.CODE_39,
        BarcodeSymbology.Code93 => BarcodeFormat.CODE_93,
        BarcodeSymbology.Ean13 => BarcodeFormat.EAN_13,
        BarcodeSymbology.Ean8 => BarcodeFormat.EAN_8,
        BarcodeSymbology.UpcA => BarcodeFormat.UPC_A,
        BarcodeSymbology.Itf => BarcodeFormat.ITF,
        BarcodeSymbology.Codabar => BarcodeFormat.CODABAR,
        BarcodeSymbology.QrCode => BarcodeFormat.QR_CODE,
        BarcodeSymbology.DataMatrix => BarcodeFormat.DATA_MATRIX,
        BarcodeSymbology.Pdf417 => BarcodeFormat.PDF_417,
        BarcodeSymbology.Aztec => BarcodeFormat.AZTEC,
        _ => throw new ArgumentOutOfRangeException(nameof(symbology))
    };
}
