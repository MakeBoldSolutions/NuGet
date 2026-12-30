namespace WebSpark.DataSpark;

/// <summary>The CSV data could not be read without losing or guessing values.</summary>
public sealed class CsvFormatException : FormatException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What is wrong with the data.</param>
    /// <param name="lineNumber">The line where the problem was found, counted from 1, when known.</param>
    /// <param name="innerException">The underlying error, if any.</param>
    public CsvFormatException(string message, int? lineNumber = null, Exception? innerException = null)
        : base(message, innerException) => LineNumber = lineNumber;

    /// <summary>The line where the problem was found, counted from 1, or null when it is not known.</summary>
    public int? LineNumber { get; }
}
