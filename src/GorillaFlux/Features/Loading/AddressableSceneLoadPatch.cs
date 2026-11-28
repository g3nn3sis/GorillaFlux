using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace GorillaFlux.Features.Loading;

[HarmonyPatch]
internal static class AddressableSceneLoadPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var method in typeof(Addressables).GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name != nameof(Addressables.LoadSceneAsync))
                continue;
            foreach (var parameter in method.GetParameters())
            {
                if (parameter.Name != "priority" || parameter.ParameterType != typeof(int))
                    continue;
                yield return method;
                break;
            }
        }
    }

    private static void Prefix(ref int priority) => LoadSchedulingFeature.Active?.BeforeAddressableSceneLoad(ref priority);

    private static void Postfix(AsyncOperationHandle<SceneInstance> __result) => LoadSchedulingFeature.Active?.AfterAddressableSceneLoad(__result.Task);
}
