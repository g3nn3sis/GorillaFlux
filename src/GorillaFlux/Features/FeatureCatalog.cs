using System.Collections.Generic;
using GorillaFlux.Core;
using GorillaFlux.Features.Cosmetics;
using GorillaFlux.Features.Diagnostics;
using GorillaFlux.Features.GameFixes;
using GorillaFlux.Features.Loading;
using GorillaFlux.Features.Memory;
using GorillaFlux.Features.Networking;
using GorillaFlux.Features.PropHunt;
using GorillaFlux.Features.Rendering;
using GorillaFlux.Features.Startup;
using GorillaFlux.Features.Storage;
using GorillaFlux.Features.Telemetry;

namespace GorillaFlux.Features;

internal static class FeatureCatalog
{
    internal static IReadOnlyList<Feature> Create(FeatureContext context)
    {
        var xr = new XrTelemetryFeature(context);
        var frames = new FrameMonitorFeature(context, xr);
        var startupTrace = new StartupTraceFeature(context, frames.MarkPostAuth);
        return new Feature[]
        {
            startupTrace,
            xr,
            frames,
            new DesktopOnlyFeature(context),
            new IncrementalGcFeature(context),
            new LoadSchedulingFeature(context),
            new RenderingFeature(context, xr),
            new CosmeticLookupFeature(context),
            new BuilderTextureArrayFeature(context),
            new PropHuntPrefetchFeature(context),
            new NetworkJoinTimingFeature(context),
            new StartupTimingFeature(context, startupTrace),
            new CameraCensusFeature(context),
            new ModioFreeSpaceFeature(context),
            new TeleportStationFixFeature(context),
        };
    }
}
