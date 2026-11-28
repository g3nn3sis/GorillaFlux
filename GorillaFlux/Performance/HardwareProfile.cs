using System;

namespace GorillaFlux;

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

    internal static HardwareProfile Select(HardwareProfile requested, string device, int graphicsMemoryMb)
    {
        if (requested != HardwareProfile.Automatic)
            return requested;
        foreach (var name in MinimumDevices)
            if (ContainsModel(device, name))
                return HardwareProfile.Minimum;
        foreach (var name in LowDevices)
            if (ContainsModel(device, name))
                return HardwareProfile.Low;
        return graphicsMemoryMb > 0 && graphicsMemoryMb <= 3072 ? HardwareProfile.Low : HardwareProfile.Standard;
    }

    internal static float ClampFinite(float value, float minimum, float maximum, float fallback)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
            value = fallback;
        return Math.Max(minimum, Math.Min(maximum, value));
    }

    private static bool ContainsModel(string device, string model)
    {
        var index = device.IndexOf(model, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return false;
        var end = index + model.Length;
        return end == device.Length || !char.IsDigit(device[end]);
    }
}
