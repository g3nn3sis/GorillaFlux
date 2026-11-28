using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace GorillaFlux;

[HarmonyPatch]
internal static class AddressableSceneLoadPatch
{
    private static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var method in typeof(Addressables).GetMethods(BindingFlags.Public | BindingFlags.Static))
            if (method.Name == "LoadSceneAsync" && method.GetParameters().Any(parameter => parameter.Name == "priority" && parameter.ParameterType == typeof(int)))
                yield return method;
    }

    private static void Prefix(ref int priority) => PluginRuntime.Current?.Loading.BeforeAddressableSceneLoad(ref priority);
    private static void Postfix(AsyncOperationHandle<SceneInstance> __result) => PluginRuntime.Current?.Loading.AfterAddressableSceneLoad(__result.Task);
}
