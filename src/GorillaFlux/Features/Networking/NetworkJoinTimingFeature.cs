using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Configuration;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Networking;

internal sealed class NetworkJoinTimingFeature : Feature
{
    private const int MaxLogsPerFrame = 4;
    private static NetworkJoinTimingFeature? _active;
    private readonly ConfigEntry<bool> _enabled;
    private readonly ConfigEntry<bool> _detailed;
    private readonly ConcurrentQueue<JoinSample> _samples = new();

    internal NetworkJoinTimingFeature(FeatureContext context) : base(context)
    {
        _enabled = Config.Bind("Diagnostics", "LogNetworkJoinDurations", true, "Logs elapsed client time for Fusion or Photon room join tasks without changing network behavior.");
        _detailed = Config.Bind("Diagnostics", "DetailedNetworkJoinTiming", false, "Times each room join substage. Adds more Harmony patches during startup and should be used only when investigating join delays.");
    }

    internal override string Name => "Network join timing";
    internal override bool IsEnabled => _enabled.Value;
    internal static NetworkJoinTimingFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        LogTargetResolutionTime();
        Patches.Apply(typeof(NetworkJoinTimingPatch));
        if (_detailed.Value)
            Patches.Apply(typeof(NetworkJoinStageTimingPatch));
    }

    internal override void OnUpdate()
    {
        for (var i = 0; i < MaxLogsPerFrame && _samples.TryDequeue(out var sample); i++)
            Log.LogInfo($"Room-join stage {sample.Stage} completed in {sample.ElapsedMs:F0}ms ({sample.Status}).");
    }

    internal override void OnDisable() => _active = null;

    internal void Track(Task? task, long startedAt, string stage)
    {
        task?.ContinueWith(
            completed => _samples.Enqueue(new JoinSample(stage, Clock.MsSince(startedAt), completed.Status)),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void LogTargetResolutionTime()
    {
        var startedAt = Clock.Now;
        var resolved = 0;
        foreach (var _ in NetworkJoinTargets.Find(NetworkJoinTargets.MainTargetNames))
            resolved++;
        Log.LogInfo($"Resolved {resolved} network join target(s) in {Clock.MsSince(startedAt):F1}ms.");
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
