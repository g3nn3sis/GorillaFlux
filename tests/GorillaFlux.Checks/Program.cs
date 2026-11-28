using System;
using System.Collections.Generic;
using GorillaFlux.Core;
using GorillaFlux.Features.Rendering;

internal static class Program
{
    private static int _checks;

    private static void Main()
    {
        HardwareSelection();
        GpuPressureAndRecovery();
        FrameTimeTrials();
        SuspendedAndInvalidSamples();
        ProfileStepDownRules();
        SettingOwnership();
        Console.WriteLine($"Passed {_checks} policy/controller/ownership checks. These checks do not measure live Unity or GPU performance.");
    }

    private static void HardwareSelection()
    {
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "NVIDIA GeForce GTX 1050", 2048) == HardwareProfile.Low, "1050 automatic selection");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "NVIDIA GeForce GTX 1050 Ti", 4096) == HardwareProfile.Low, "1050 Ti automatic selection");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "NVIDIA GeForce GT 1030", 2048) == HardwareProfile.Minimum, "1030 automatic selection");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "Intel(R) UHD Graphics 630", 4096) == HardwareProfile.Minimum, "integrated graphics selection");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "NVIDIA GeForce RTX 3060", 12288) == HardwareProfile.Standard, "modern GPU selection");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "AMD Radeon RX 5500 XT", 8192) == HardwareProfile.Standard, "RX 5500 is not RX 550");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "AMD Radeon RX 5600 XT", 6144) == HardwareProfile.Standard, "RX 5600 is not RX 560");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "Unknown", 0) == HardwareProfile.Standard, "missing VRAM is not weak hardware evidence");
        Check(HardwareProfileRules.Select(HardwareProfile.Automatic, "Unknown", 2048) == HardwareProfile.Low, "limited reported VRAM");
        Check(HardwareProfileRules.Select(HardwareProfile.Standard, "GTX 1050", 2048) == HardwareProfile.Standard, "explicit standard override");
        Check(HardwareProfileRules.Select(HardwareProfile.Minimum, "RTX 4090", 24576) == HardwareProfile.Minimum, "explicit minimum override");
        Check(HardwareProfileRules.IsReduced(HardwareProfile.Low) && HardwareProfileRules.IsReduced(HardwareProfile.Minimum), "Low and Minimum are reduced profiles");
        Check(!HardwareProfileRules.IsReduced(HardwareProfile.Standard) && !HardwareProfileRules.IsReduced(HardwareProfile.Automatic), "Standard and Automatic are not reduced");
        Check(Numbers.ClampFinite(float.NaN, 0.5f, 1f, 0.7f) == 0.7f, "NaN setting fallback");
        Check(Numbers.ClampFinite(float.PositiveInfinity, 0.5f, 1f, 0.7f) == 0.7f, "infinite setting fallback");
        Check(Numbers.ClampFinite(-1f, 0.5f, 1f, 0.7f) == 0.5f, "lower bound");
        Check(Numbers.ClampFinite(3f, 0.5f, 1f, 0.7f) == 1f, "upper bound");
    }

    private static void GpuPressureAndRecovery()
    {
        var control = new AdaptiveResolutionController(0.5f, 0.7f);
        var decisions = Feed(control, 25f, 11.1f, 40, 12f, true);
        Check(control.Scale < 0.7f, "GPU pressure reduces resolution");
        Check(decisions[ResolutionDecision.GpuPressure] <= 3, "GPU changes respect five-second cooldown");
        Feed(control, 25f, 11.1f, 40, 120f, true);
        Check(Near(control.Scale, 0.5f), "GPU pressure stops at minimum");
        Feed(control, 4f, 11.1f, 90, 150f, true);
        Check(Near(control.Scale, 0.7f), "sustained GPU headroom restores maximum");
        Check(control.Scale <= 0.7f, "recovery does not exceed maximum");
        var stable = new AdaptiveResolutionController(0.5f, 0.7f);
        for (var i = 0; i < 1800; i++)
            stable.Observe(i % 10 == 0 ? 30f : 5f, 11.1f, 1f / 90f, true);
        Check(Near(stable.Scale, 0.7f), "isolated GPU spikes do not reduce resolution");
    }

    private static void FrameTimeTrials()
    {
        var cpuBound = new AdaptiveResolutionController(0.5f, 0.7f);
        var rejected = Feed(cpuBound, 25f, 11.1f, 40, 18f, false);
        Check(rejected.ContainsKey(ResolutionDecision.FrameTimeProbe), "missing GPU timing permits a bounded trial");
        Check(rejected.ContainsKey(ResolutionDecision.ProbeRejected), "unchanged frame times reject the trial");
        Check(Near(cpuBound.Scale, 0.7f), "ineffective trial restores prior quality");
        Check(cpuBound.FrameTimeUnresponsive, "ineffective fallback is marked unresponsive");
        var stopped = Feed(cpuBound, 25f, 11.1f, 40, 120f, false);
        Check(!stopped.ContainsKey(ResolutionDecision.FrameTimeProbe), "CPU-bound fallback does not repeatedly lower quality");
        var responsive = new AdaptiveResolutionController(0.5f, 0.7f);
        Feed(responsive, 25f, 11.1f, 40, 1.5f, false);
        var reduced = responsive.Scale;
        Check(reduced < 0.7f, "trial reduced scale");
        var accepted = Feed(responsive, 10f, 11.1f, 90, 7f, false);
        Check(accepted.ContainsKey(ResolutionDecision.ProbeAccepted), "measurable improvement accepts trial");
        Check(Near(responsive.Scale, reduced), "accepted quality reduction remains applied");
        Check(!responsive.FrameTimeUnresponsive, "responsive trial remains eligible");
        var plateau = new AdaptiveResolutionController(0.5f, 0.7f);
        var plateauProbe = Feed(plateau, 25f, 12.5f, 40, 7f, false);
        Check(plateauProbe[ResolutionDecision.FrameTimeProbe] == 2, "fallback allows two bounded steps through a compositor plateau");
        var plateauAccepted = Feed(plateau, 12.5f, 12.5f, 80, 7f, false);
        Check(plateauAccepted.ContainsKey(ResolutionDecision.ProbeAccepted), "escaping a compositor plateau accepts the second step");
    }

    private static void SuspendedAndInvalidSamples()
    {
        var control = new AdaptiveResolutionController(0.5f, 0.7f);
        for (var i = 0; i < 100; i++)
        {
            control.Observe(500f, 11.1f, 0.5f, false);
            control.Observe(float.NaN, 11.1f, 0.02f, true);
            control.Observe(25f, 0f, 0.02f, true);
        }
        Check(Near(control.Scale, 0.7f), "hitches and invalid metrics are excluded");
        Feed(control, 25f, 11.1f, 40, 1.5f, false);
        Check(control.Suspend(), "suspending rolls back an unfinished fallback trial");
        Check(Near(control.Scale, 0.7f), "suspension restores previous scale");
        control.Resume();
        Feed(control, 25f, 11.1f, 40, 2f, false);
        Check(Near(control.Scale, 0.7f), "resume has a settling period");
        var sources = new AdaptiveResolutionController(0.5f, 0.7f);
        Feed(sources, 25f, 11.1f, 40, 0.8f, true);
        Feed(sources, 25f, 11.1f, 40, 0.4f, false);
        Check(Near(sources.Scale, 0.7f), "GPU and wall samples are not mixed");
    }

    private static void SettingOwnership()
    {
        var value = 1f;
        var writes = 0;
        var setting = new OwnedSetting<float>(() => value, next => { value = next; writes++; });
        setting.Set(0.7f);
        setting.Set(0.7f);
        Check(writes == 1, "unchanged settings avoid redundant writes");
        Check(Near(setting.Baseline, 1f), "repeated writes do not replace original baseline");
        setting.Restore();
        Check(Near(value, 1f), "owned value restores baseline");
        setting.Set(0.7f);
        value = 0.6f;
        setting.Restore();
        Check(Near(value, 0.6f), "restoration preserves changes from another owner");
        setting.Set(0.5f);
        value = 0.8f;
        Check(Near(setting.Baseline, 0.8f), "new external value becomes baseline");
        setting.Set(0.7f);
        setting.Restore();
        Check(Near(value, 0.8f), "latest external baseline restores correctly");
        var clamped = 1f;
        var clamping = new OwnedSetting<float>(() => clamped, next => clamped = Math.Max(0.5f, next));
        clamping.Set(0.3f);
        Check(Near(clamping.Baseline, 1f), "setter clamps do not look like external changes");
        clamping.Restore();
        Check(Near(clamped, 1f), "clamped setting still restores baseline");
    }

    private static Dictionary<ResolutionDecision, int> Feed(AdaptiveResolutionController control, float ms, float budget, int fps, float seconds, bool gpu)
    {
        var decisions = new Dictionary<ResolutionDecision, int>();
        for (var i = 0; i < (int)(fps * seconds); i++)
        {
            control.Observe(ms, budget, 1f / fps, gpu);
            if (control.Decision == ResolutionDecision.None)
                continue;
            decisions.TryGetValue(control.Decision, out var count);
            decisions[control.Decision] = count + 1;
        }
        return decisions;
    }

    private static void ProfileStepDownRules()
    {
        const float budgetMs = 13.89f;
        const float frameSeconds = 1f / 72f;
        var steps = FeedStepDown(new ProfileStepDown(), HardwareProfile.Standard, 20f, budgetMs, 900, frameSeconds, true);
        Check(steps == 1, "sustained misses at exhausted resolution step down once per window");
        var stepper = new ProfileStepDown();
        FeedStepDown(stepper, HardwareProfile.Standard, 20f, budgetMs, 900, frameSeconds, true);
        Check(stepper.Floor == HardwareProfile.Low, "Standard steps down to Low");
        Check(FeedStepDown(stepper, HardwareProfile.Low, 20f, budgetMs, 900, frameSeconds, true) == 0, "second step waits for the cooldown");
        Check(FeedStepDown(stepper, HardwareProfile.Low, 20f, budgetMs, 1800, frameSeconds, true) == 1 && stepper.Floor == HardwareProfile.Minimum, "Low steps down to Minimum after the cooldown");
        Check(FeedStepDown(stepper, HardwareProfile.Minimum, 40f, budgetMs, 3600, frameSeconds, true) == 0, "Minimum never steps further");
        Check(FeedStepDown(new ProfileStepDown(), HardwareProfile.Standard, 20f, budgetMs, 3600, frameSeconds, false) == 0, "resolution headroom prevents a profile step");
        Check(FeedStepDown(new ProfileStepDown(), HardwareProfile.Standard, 12f, budgetMs, 3600, frameSeconds, true) == 0, "frames inside the budget keep the profile");
        Check(FeedStepDown(new ProfileStepDown(), HardwareProfile.Standard, 150f, budgetMs, 3600, frameSeconds, true) == 0, "hitches are not evidence for a step");
        var known = new ProfileStepDown();
        FeedStepDown(known, HardwareProfile.Low, 20f, budgetMs, 900, frameSeconds, true);
        Check(known.Floor == HardwareProfile.Minimum, "a name-selected Low profile steps to Minimum");
        Check(ProfileStepDown.MoreReduced(HardwareProfile.Standard, HardwareProfile.Low) == HardwareProfile.Low, "floor reduces a Standard selection");
        Check(ProfileStepDown.MoreReduced(HardwareProfile.Minimum, HardwareProfile.Low) == HardwareProfile.Minimum, "floor never raises a selection");
    }

    private static int FeedStepDown(ProfileStepDown stepDown, HardwareProfile current, float frameMs, float budgetMs, int frames, float frameSeconds, bool resolutionExhausted)
    {
        var steps = 0;
        for (var i = 0; i < frames; i++)
            if (stepDown.Observe(current, frameMs, budgetMs, frameSeconds, resolutionExhausted))
                steps++;
        return steps;
    }

    private static bool Near(float actual, float expected) => Math.Abs(actual - expected) < 0.001f;
    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException(description);
        _checks++;
    }
}
