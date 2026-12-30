using System.Text.Json.Serialization;

namespace WebSpark.DataSpark;

/// <summary>The type of data in a column. A type applies only when every value that is not blank fits it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataKind>))]
public enum DataKind
{
    /// <summary>Every value is blank.</summary>
    Empty,
    /// <summary>Text, or a mix of types.</summary>
    Text,
    /// <summary>Numbers.</summary>
    Number,
    /// <summary>Dates, with or without a time.</summary>
    Date
}
