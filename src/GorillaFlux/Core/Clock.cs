using System.Diagnostics;

namespace GorillaFlux.Core;

internal static class Clock
{
    internal static long Now => Stopwatch.GetTimestamp();
    internal static double MsSince(long start) => MsBetween(start, Stopwatch.GetTimestamp());
    internal static double MsBetween(long start, long end) => (end - start) * 1000d / Stopwatch.Frequency;
}
