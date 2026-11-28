using System;

namespace GorillaFlux.Core;

internal static class Numbers
{
    internal static float ClampFinite(float value, float minimum, float maximum, float fallback)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
            value = fallback;
        return Math.Max(minimum, Math.Min(maximum, value));
    }

    internal static bool IsPositiveFinite(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
}
