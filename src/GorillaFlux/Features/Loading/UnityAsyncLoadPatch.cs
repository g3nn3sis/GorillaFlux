using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GorillaFlux.Features.Loading;

[HarmonyPatch]
internal static class UnityAsyncLoadPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(AssetBundle)))
        {
            if (method.Name != nameof(AssetBundle.LoadFromFileAsync) || method.ReturnType != typeof(AssetBundleCreateRequest))
                continue;
            var parameters = method.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string))
                yield return method;
        }
        foreach (var method in AccessTools.GetDeclaredMethods(typeof(SceneManager)))
            if (method.Name == nameof(SceneManager.LoadSceneAsync) && typeof(AsyncOperation).IsAssignableFrom(method.ReturnType))
                yield return method;
    }

    private static void Prefix(MethodBase __originalMethod) =>
        LoadSchedulingFeature.Active?.BeforeLoad(__originalMethod.DeclaringType == typeof(SceneManager));

    private static void Postfix(MethodBase __originalMethod, AsyncOperation __result) =>
        LoadSchedulingFeature.Active?.AfterUnityLoad(__result, __originalMethod.DeclaringType == typeof(SceneManager));
}
