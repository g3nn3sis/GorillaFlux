using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Threading;
using HarmonyLib;

namespace GorillaFlux;

[HarmonyPatch]
internal static class ModioFreeSpacePatch
{
    private static int _logged;
    private static MethodBase? TargetMethod()
    {
        var storage = AccessTools.TypeByName("Modio.FileIO.BaseDataStorage");
        return storage == null ? null : AccessTools.DeclaredMethod(storage, "GetAvailableFreeSpace");
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var constructor = AccessTools.Constructor(typeof(DriveInfo), new[] { typeof(string) });
        var getter = AccessTools.PropertyGetter(typeof(DriveInfo), nameof(DriveInfo.AvailableFreeSpace));
        var replacement = AccessTools.Method(typeof(ModioFreeSpacePatch), nameof(GetAvailableFreeSpaceForRoot));
        var index = -1;
        for (var i = 0; i < code.Count - 1; i++)
        {
            if (code[i].opcode != OpCodes.Newobj || !Equals(code[i].operand, constructor))
                continue;
            if (code[i + 1].opcode != OpCodes.Callvirt || !Equals(code[i + 1].operand, getter))
                continue;
            index = i;
            break;
        }
        if (index < 0)
            throw new InvalidOperationException("mod.io free-space call sequence changed; patch was not applied.");
        var call = new CodeInstruction(OpCodes.Call, replacement);
        call.labels.AddRange(code[index].labels);
        call.labels.AddRange(code[index + 1].labels);
        call.blocks.AddRange(code[index].blocks);
        call.blocks.AddRange(code[index + 1].blocks);
        code[index] = call;
        code.RemoveAt(index + 1);
        return code;
    }

    private static long GetAvailableFreeSpaceForRoot(string root)
    {
        if (string.IsNullOrEmpty(root))
            throw new ArgumentException("The mod.io storage root is empty.", nameof(root));
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            return new DriveInfo(root).AvailableFreeSpace;
        var startedAt = Stopwatch.GetTimestamp();
        if (!GetDiskFreeSpaceEx(root, out var available, out _, out _))
            throw new IOException($"Could not query free space for {root}.", new Win32Exception(Marshal.GetLastWin32Error()));
        if (Interlocked.CompareExchange(ref _logged, 1, 0) == 0)
            PluginRuntime.Current?.LogDirectDiskProbe((Stopwatch.GetTimestamp() - startedAt) * 1000d / Stopwatch.Frequency);
        return unchecked((long)available);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string directory, out ulong available, out ulong total, out ulong free);
}



