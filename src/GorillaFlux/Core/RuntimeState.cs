using System;

namespace GorillaFlux.Core;

internal sealed class RuntimeState
{
    internal bool Paused { get; set; }

    internal bool Loading { get; set; }

    internal float FrameIntervalMs { get; set; }

    internal bool LowHardwareActive { get; set; }

    internal Func<string> DescribeRendering { get; set; } = () => "inactive";
}
