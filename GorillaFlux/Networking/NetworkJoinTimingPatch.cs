using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class NetworkJoinTimingPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var typeName in new[] { "NetworkSystemFusion", "NetworkSystemPUN" })
        {
            var type = AccessTools.TypeByName(typeName);
            if (type == null)
                continue;
            foreach (var method in AccessTools.GetDeclaredMethods(type))
                if (method.Name == "ConnectToRoom" && typeof(Task).IsAssignableFrom(method.ReturnType))
                    yield return method;
        }
    }

    private static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();
    private static void Postfix(MethodBase __originalMethod, Task __result, long __state) => PluginRuntime.Current?.Network.Track(__result, __state, $"{__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}");
}
