namespace NuGetSuite.TestSupport;

/// <summary>
/// Records progress before Report returns, without racing queued SynchronizationContext callbacks.
/// Serializes callbacks because task processing can report from multiple worker threads.
/// </summary>
internal sealed class ImmediateProgress<T>(Action<T> callback) : IProgress<T>
{
    private readonly object _gate = new();

    public void Report(T value)
    {
        lock (_gate)
        {
            callback(value);
        }
    }
}
