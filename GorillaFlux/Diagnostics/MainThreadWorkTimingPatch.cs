using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class MainThreadWorkTimingPatch
{
    private const double SlowCallThresholdMs = 50d;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        var loop = AccessTools.TypeByName("PlayerLoopPruning");
        if (loop != null)
        {
            var phase = AccessTools.DeclaredMethod(loop, "PhaseSyncDestroyer3000End");
            if (phase != null)
                yield return phase;
        }

        var workerInterface = AccessTools.TypeByName("IGorillaSimpleBackgroundWorker");
        if (workerInterface == null)
            yield break;
        foreach (var type in workerInterface.Assembly.GetTypes())
        {
            if (type.IsAbstract || !workerInterface.IsAssignableFrom(type))
                continue;
            var work = AccessTools.DeclaredMethod(type, "SimpleWork");
            if (work != null)
                yield return work;
        }
    }

    private static void Prefix(out long __state)
    {
        __state = Stopwatch.GetTimestamp();
    }

    private static void Postfix(MethodBase __originalMethod, long __state)
    {
        var elapsedMs = (Stopwatch.GetTimestamp() - __state) * 1000d / Stopwatch.Frequency;
        if (elapsedMs >= SlowCallThresholdMs)
            PluginRuntime.Current?.LogSlowStartupCall(__originalMethod.DeclaringType?.FullName + "." + __originalMethod.Name, elapsedMs);
    }
}

