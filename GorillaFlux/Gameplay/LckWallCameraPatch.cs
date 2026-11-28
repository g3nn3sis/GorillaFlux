using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace GorillaFlux;

[HarmonyPatch(typeof(LckWallCameraSpawner), "CreatePrewarmCamera")]
internal static class LckWallCameraPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var original = AccessTools.PropertySetter(typeof(Camera), nameof(Camera.stereoTargetEye));
        var replacement = AccessTools.Method(typeof(LckWallCameraPatch), nameof(SetStereoTargetEyeIfSupported));
        var index = code.FindIndex(instruction => instruction.opcode == OpCodes.Callvirt && Equals(instruction.operand, original));
        if (index < 0)
            throw new InvalidOperationException("LCK prewarm camera stereo-target call changed; patch was not applied.");
        code[index].opcode = OpCodes.Call;
        code[index].operand = replacement;
        return code;
    }

    private static void SetStereoTargetEyeIfSupported(Camera camera, StereoTargetEyeMask eye)
    {
        if (GraphicsSettings.currentRenderPipeline == null && GraphicsSettings.defaultRenderPipeline == null)
            camera.stereoTargetEye = eye;
    }
}
