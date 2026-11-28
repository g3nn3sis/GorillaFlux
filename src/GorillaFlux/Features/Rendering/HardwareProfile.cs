using System;

namespace GorillaFlux.Features.Rendering;

internal enum HardwareProfile
{
    Automatic,
    Standard,
    Low,
    Minimum
}

internal static class HardwareProfileRules
{
    private static readonly string[] MinimumDevices = { "GT 1030", "GT 730", "GTX 650", "Intel(R) HD Graphics", "Intel(R) UHD Graphics", "Intel HD Graphics", "Intel UHD Graphics" };
    private static readonly string[] LowDevices = { "GTX 1050", "GTX 950", "GTX 960", "GTX 750", "RX 460", "RX 550", "RX 560", "Iris" };
    private const int LowVramMb = 3072;

    internal static HardwareProfile Select(HardwareProfile requested, string device, int graphicsMemoryMb)
    {
        if (requested != HardwareProfile.Automatic)
            return requested;
        foreach (var name in MinimumDevices)
            if (ContainsWholeModelName(device, name))
                return HardwareProfile.Minimum;
        foreach (var name in LowDevices)
            if (ContainsWholeModelName(device, name))
                return HardwareProfile.Low;
        var vramReported = graphicsMemoryMb > 0;
        return vramReported && graphicsMemoryMb <= LowVramMb ? HardwareProfile.Low : HardwareProfile.Standard;
    }

    internal static bool IsReduced(HardwareProfile profile) => profile is HardwareProfile.Low or HardwareProfile.Minimum;

    private static bool ContainsWholeModelName(string device, string model)
    {
        var index = device.IndexOf(model, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return false;
        var end = index + model.Length;
        var modelNumberContinues = end < device.Length && char.IsDigit(device[end]);
        return !modelNumberContinues;
    }
}
