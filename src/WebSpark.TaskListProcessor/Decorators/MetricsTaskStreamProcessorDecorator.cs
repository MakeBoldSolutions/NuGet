using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using WebSpark.TaskListProcessor.Interfaces;
using WebSpark.TaskListProcessor.Models;

namespace WebSpark.TaskListProcessor.Decorators;

/// <summary>
/// Metrics decorator for ITaskStreamProcessor that adds metrics collection around stream task execution.
/// </summary>
[Obsolete("This class only passes calls on. Use WithMetrics() on the builder or set the processor options.")]
public class MetricsTaskStreamProcessorDecorator : ITaskStreamProcessor
{
    private readonly ITaskStreamProcessor _inner;

    public MetricsTaskStreamProcessorDecorator(ITaskStreamProcessor inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public async IAsyncEnumerable<EnhancedTaskResult<object>> ProcessTasksStreamAsync(
        IDictionary<string, Func<CancellationToken, Task<object?>>> taskFactories,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var result in _inner.ProcessTasksStreamAsync(taskFactories, cancellationToken))
        {
            yield return result;
        }
    }

    public async IAsyncEnumerable<EnhancedTaskResult<object>> ProcessTaskDefinitionsStreamAsync(
        IEnumerable<TaskDefinition> taskDefinitions,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var result in _inner.ProcessTaskDefinitionsStreamAsync(taskDefinitions, cancellationToken))
        {
            yield return result;
        }
    }
}
