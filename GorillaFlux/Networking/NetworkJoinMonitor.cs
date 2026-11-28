using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;

namespace GorillaFlux;

internal sealed class NetworkJoinMonitor
{
    private readonly ConcurrentQueue<JoinSample> _samples = new();
    private readonly ManualLogSource _log;
    private readonly bool _enabled;

    internal NetworkJoinMonitor(bool enabled, ManualLogSource log)
    {
        _enabled = enabled;
        _log = log;
    }

    internal void Track(Task? task, long startedAt, string stage)
    {
        if (!_enabled || task == null)
            return;
        task.ContinueWith(completed =>
        {
            var elapsedMs = (Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency;
            _samples.Enqueue(new JoinSample(stage, elapsedMs, completed.Status));
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    internal void Drain()
    {
        for (var i = 0; i < 4 && _samples.TryDequeue(out var sample); i++)
            _log.LogInfo($"Room-join stage {sample.Stage} completed in {sample.ElapsedMs:F0}ms ({sample.Status}).");
    }

    private readonly struct JoinSample
    {
        internal JoinSample(string stage, double elapsedMs, TaskStatus status)
        {
            Stage = stage;
            ElapsedMs = elapsedMs;
            Status = status;
        }

        internal string Stage { get; }
        internal double ElapsedMs { get; }
        internal TaskStatus Status { get; }
    }
}
