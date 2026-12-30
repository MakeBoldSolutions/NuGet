namespace WebSpark.DataSpark;

/// <summary>Data arranged for any chart library. It converts to JSON as it is.</summary>
/// <param name="Title">A title for the chart.</param>
/// <param name="ValueLabel">What the values are, such as "Average of Fare".</param>
/// <param name="Labels">The label of each point.</param>
/// <param name="Series">The series. Each has one value for every label.</param>
public sealed record ChartData(string Title, string ValueLabel, IReadOnlyList<string> Labels, IReadOnlyList<ChartSeries> Series);

/// <summary>One series of a chart.</summary>
/// <param name="Name">The series name.</param>
/// <param name="Values">One value for each label. Null means there is no data, which is different from zero.</param>
public sealed record ChartSeries(string Name, IReadOnlyList<double?> Values);
