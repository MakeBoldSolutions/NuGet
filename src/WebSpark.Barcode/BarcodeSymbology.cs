namespace WebSpark.Barcode;

/// <summary>The barcode formats supported by <see cref="BarcodeGenerator"/>.</summary>
public enum BarcodeSymbology
{
    /// <summary>Compact, variable-length printable ASCII barcode.</summary>
    Code128,
    /// <summary>Uppercase letters, digits, spaces and -.$/+%.</summary>
    Code39,
    /// <summary>Compact ASCII barcode with two check characters.</summary>
    Code93,
    /// <summary>Retail barcode: 12 data digits plus a check digit.</summary>
    Ean13,
    /// <summary>Small retail barcode: seven data digits plus a check digit.</summary>
    Ean8,
    /// <summary>North American retail barcode: 11 data digits plus a check digit.</summary>
    UpcA,
    /// <summary>Interleaved 2 of 5: an even number of digits; no implicit check digit.</summary>
    Itf,
    /// <summary>Digits and -$:/.+ enclosed by A, B, C or D guards.</summary>
    Codabar,
    /// <summary>UTF-8 QR Code with configurable error correction.</summary>
    QrCode,
    /// <summary>UTF-8 Data Matrix.</summary>
    DataMatrix,
    /// <summary>UTF-8 stacked PDF417.</summary>
    Pdf417,
    /// <summary>UTF-8 Aztec.</summary>
    Aztec
}

/// <summary>QR Code recovery levels. Higher levels generally require more modules.</summary>
public enum QrErrorCorrection
{
    /// <summary>Low, approximately 7 percent recovery.</summary>
    Low,
    /// <summary>Medium, approximately 15 percent recovery.</summary>
    Medium,
    /// <summary>Quartile, approximately 25 percent recovery.</summary>
    Quartile,
    /// <summary>High, approximately 30 percent recovery.</summary>
    High
}
