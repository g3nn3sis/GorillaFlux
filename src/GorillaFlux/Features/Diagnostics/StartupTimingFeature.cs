using System.Reflection;
using System.Threading.Tasks;
using BepInEx.Configuration;
using GorillaFlux.Core;

namespace GorillaFlux.Features.Diagnostics;

internal sealed class StartupTimingFeature : Feature
{
    private static StartupTimingFeature? _active;
    private readonly ConfigEntry<bool> _enabled;
    private readonly StartupTraceFeature _trace;

    internal StartupTimingFeature(FeatureContext context, StartupTraceFeature trace) : base(context)
    {
        _trace = trace;
        _enabled = Config.Bind("Diagnostics", "DetailedStartupTiming", false, "Times additional K-ID, mod.io, and frame-work methods during startup diagnostics.");
    }

    internal override string Name => "Detailed startup timing";
    internal override bool IsEnabled => _enabled.Value;
    internal static StartupTimingFeature? Active => _active;

    internal override void OnEnable()
    {
        _active = this;
        Patches.Apply(typeof(KidPlayerDataTaskTimingPatch));
        Patches.Apply(typeof(KidPlayerDataConstructorTimingPatch));
        Patches.Apply(typeof(KidSessionTimingPatch));
        Patches.Apply(typeof(MainThreadWorkTimingPatch));
        Patches.Apply(typeof(ModioStartupTimingPatch));
        Patches.Apply(typeof(StartupStageTimingPatch));
    }

    internal override void OnDisable() => _active = null;

    internal void ObserveCall(string operation, long startedAt) => _trace.ObserveCall(operation, startedAt);
    internal void ObserveTask(Task? task, string operation, long startedAt) => _trace.ObserveTask(task, operation, startedAt);

    internal void ReportIfSlow(MethodBase method, long startedAt, double thresholdMs)
    {
        var elapsedMs = Clock.MsSince(startedAt);
        if (elapsedMs >= thresholdMs)
            Log.LogWarning($"Startup method {method.DeclaringType?.FullName}.{method.Name} took {elapsedMs:F0}ms.");
    }

    internal void ReportKidIfSlow(MethodBase method, long startedAt, double thresholdMs)
    {
        var elapsedMs = Clock.MsSince(startedAt);
        if (elapsedMs >= thresholdMs)
            Log.LogWarning($"K-ID method {method.Name} took {elapsedMs:F0}ms.");
    }
}
