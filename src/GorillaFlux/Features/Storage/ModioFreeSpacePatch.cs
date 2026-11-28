using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Threading;
using GorillaFlux.Core;
using HarmonyLib;

namespace GorillaFlux.Features.Storage;

[HarmonyPatch]
internal static class ModioFreeSpacePatch
{
    private const string StorageTypeName = "Modio.FileIO.BaseDataStorage, Modio";
    private static int _logged;

    private static MethodBase? TargetMethod()
    {
        var storage = Type.GetType(StorageTypeName, throwOnError: false);
        return storage == null ? null : AccessTools.DeclaredMethod(storage, "GetAvailableFreeSpace");
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var constructor = AccessTools.Constructor(typeof(DriveInfo), new[] { typeof(string) });
        var getter = AccessTools.PropertyGetter(typeof(DriveInfo), nameof(DriveInfo.AvailableFreeSpace));
        var replacement = AccessTools.Method(typeof(ModioFreeSpacePatch), nameof(GetAvailableFreeSpace));
        for (var i = 0; i < code.Count - 1; i++)
        {
            if (code[i].opcode != OpCodes.Newobj || !Equals(code[i].operand, constructor))
                continue;
            if (code[i + 1].opcode != OpCodes.Callvirt || !Equals(code[i + 1].operand, getter))
                continue;
            var call = new CodeInstruction(OpCodes.Call, replacement);
            call.labels.AddRange(code[i].labels);
            call.labels.AddRange(code[i + 1].labels);
            call.blocks.AddRange(code[i].blocks);
            call.blocks.AddRange(code[i + 1].blocks);
            code[i] = call;
            code.RemoveAt(i + 1);
            return code;
        }
        throw new InvalidOperationException("mod.io free-space call sequence changed; patch was not applied.");
    }

    private static long GetAvailableFreeSpace(string root)
    {
        if (string.IsNullOrEmpty(root))
            throw new ArgumentException("The mod.io storage root is empty.", nameof(root));
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            return new DriveInfo(root).AvailableFreeSpace;
        var startedAt = Clock.Now;
        if (!GetDiskFreeSpaceEx(root, out var available, out _, out _))
            throw new IOException($"Could not query free space for {root}.", new Win32Exception(Marshal.GetLastWin32Error()));
        if (Interlocked.CompareExchange(ref _logged, 1, 0) == 0)
            ModioFreeSpaceFeature.Active?.LogProbe(Clock.MsSince(startedAt));
        return unchecked((long)available);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string directory, out ulong available, out ulong total, out ulong free);
}
