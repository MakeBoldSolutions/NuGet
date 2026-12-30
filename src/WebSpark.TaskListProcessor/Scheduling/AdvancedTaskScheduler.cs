using System.Collections.Concurrent;
using WebSpark.TaskListProcessor.Models;
using WebSpark.TaskListProcessor.Telemetry;

namespace WebSpark.TaskListProcessor.Scheduling
{

    /// <summary>
    /// Advanced task scheduler with priority and load balancing support.
    /// </summary>
    public class AdvancedTaskScheduler : IDisposable
    {
        private readonly TaskSchedulingStrategy _strategy;
        private readonly int _maxConcurrency;
        private readonly object _lock = new();
        private readonly ConcurrentQueue<ScheduledTask> _taskQueue = new();
        private readonly List<ScheduledTask> _waiting = [];
        private int _runningCount;
        private readonly Timer _schedulerTimer;
        private volatile bool _isRunning;

        /// <summary>
        /// Initializes a new instance of the AdvancedTaskScheduler class.
        /// </summary>
        /// <param name="strategy">Task scheduling strategy.</param>
        /// <param name="maxConcurrency">Maximum concurrent tasks.</param>
        public AdvancedTaskScheduler(TaskSchedulingStrategy strategy, int maxConcurrency)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
            _strategy = strategy;
            _maxConcurrency = maxConcurrency;
            _schedulerTimer = new Timer(ProcessScheduledTasks, null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
        }

        /// <summary>
        /// Schedules a task for execution.
        /// </summary>
        /// <param name="taskDefinition">Task to schedule.</param>
        /// <param name="priority">Optional priority override.</param>
        /// <returns>Scheduled task wrapper.</returns>
        public ScheduledTask ScheduleTask(TaskDefinition taskDefinition, int? priority = null)
        {
            var scheduledTask = new ScheduledTask
            {
                Definition = taskDefinition,
                Priority = priority ?? taskDefinition.Priority,
                ScheduledAt = DateTimeOffset.UtcNow,
                EstimatedDuration = taskDefinition.EstimatedExecutionTime ?? TimeSpan.FromSeconds(1)
            };

            _taskQueue.Enqueue(scheduledTask);
            return scheduledTask;
        }

        /// <summary>
        /// Starts the scheduler.
        /// </summary>
        public void Start()
        {
            _isRunning = true;
        }

        /// <summary>
        /// Stops the scheduler.
        /// </summary>
        public void Stop()
        {
            _isRunning = false;
        }

        /// <summary>
        /// Gets current scheduler statistics.
        /// </summary>
        /// <returns>Scheduler statistics.</returns>
        public SchedulerStats GetStats()
        {
            lock (_lock)
            {
                return new SchedulerStats
                {
                    QueuedTasks = _taskQueue.Count + _waiting.Count,
                    RunningTasks = _runningCount,
                    AvailableSlots = _maxConcurrency - _runningCount,
                    Strategy = _strategy
                };
            }
        }

        /// <summary>Stops starting tasks. Tasks that are already running continue.</summary>
        public void Dispose()
        {
            Stop();
            _schedulerTimer.Dispose();
            GC.SuppressFinalize(this);
        }

        private void ProcessScheduledTasks(object? state)
        {
            if (!_isRunning) return;

            // The strategy orders everything that waits. Tasks without a free slot stay for the next round.
            List<ScheduledTask> starting;
            lock (_lock)
            {
                while (_taskQueue.TryDequeue(out var task)) _waiting.Add(task);
                starting = ApplySchedulingStrategy(_waiting).Take(_maxConcurrency - _runningCount).ToList();
                foreach (var task in starting) _waiting.Remove(task);
                _runningCount += starting.Count;
            }

            foreach (var task in starting) _ = Task.Run(() => ExecuteTaskAsync(task));
        }

        private List<ScheduledTask> ApplySchedulingStrategy(List<ScheduledTask> tasks)
        {
            return _strategy switch
            {
                TaskSchedulingStrategy.Priority => tasks.OrderByDescending(t => t.Priority).ToList(),
                TaskSchedulingStrategy.ShortestJobFirst => tasks.OrderBy(t => t.EstimatedDuration).ToList(),
                TaskSchedulingStrategy.LastInFirstOut => tasks.AsEnumerable().Reverse().ToList(),
                TaskSchedulingStrategy.Random => tasks.OrderBy(_ => Random.Shared.Next()).ToList(),
                _ => tasks // FirstInFirstOut
            };
        }

        private async Task ExecuteTaskAsync(ScheduledTask scheduledTask)
        {
            try
            {
                scheduledTask.StartTime = DateTimeOffset.UtcNow;
                scheduledTask.Status = TaskStatus.Running;

                using var timeout = new CancellationTokenSource();
                if (scheduledTask.Definition.Timeout is { } limit) timeout.CancelAfter(limit);
                var result = await scheduledTask.Definition.Factory(timeout.Token);

                scheduledTask.Result = result;
                scheduledTask.CompletionTime = DateTimeOffset.UtcNow;
                scheduledTask.Status = TaskStatus.RanToCompletion;
            }
            catch (Exception ex)
            {
                scheduledTask.Exception = ex;
                scheduledTask.CompletionTime = DateTimeOffset.UtcNow;
                scheduledTask.Status = TaskStatus.Faulted;
            }
            finally
            {
                lock (_lock) _runningCount--;
            }
        }
    }
}
