using GorillaFlux.Core;

namespace GorillaFlux.Features.Rendering;

internal sealed class ProfileStepDown
{
    private const double EvaluationSeconds = 10d;
    private const double CooldownSeconds = 20d;
    private const double SlowFractionToStepDown = 0.5d;
    private const float SlowFrameBudgetRatio = 1.1f;
    private const float MaxSampleMs = 100f;
    private const float MaxSampleSeconds = 0.1f;
    private const int MostReducedRank = 2;

    private double _clock;
    private double _nextStepAllowedAt;
    private double _windowSeconds;
    private int _windowCount;
    private int _slowCount;

    internal HardwareProfile Floor { get; private set; } = HardwareProfile.Standard;

    internal static HardwareProfile MoreReduced(HardwareProfile first, HardwareProfile second) =>
        ReductionRank(first) >= ReductionRank(second) ? first : second;

    internal bool Observe(HardwareProfile current, float frameMs, float budgetMs, float elapsedSeconds, bool resolutionExhausted)
    {
        if (!IsSteadyStateSample(frameMs, budgetMs, elapsedSeconds) || !resolutionExhausted || ReductionRank(current) >= MostReducedRank)
        {
            ResetWindow();
            return false;
        }
        _clock += elapsedSeconds;
        _windowSeconds += elapsedSeconds;
        _windowCount++;
        if (frameMs > budgetMs * SlowFrameBudgetRatio)
            _slowCount++;
        if (_windowSeconds < EvaluationSeconds)
            return false;
        var slowFraction = _slowCount / (double)_windowCount;
        ResetWindow();
        if (_clock < _nextStepAllowedAt || slowFraction < SlowFractionToStepDown)
            return false;
        var next = MoreReduced(Floor, ReductionRank(current) == 0 ? HardwareProfile.Low : HardwareProfile.Minimum);
        if (next == Floor)
            return false;
        Floor = next;
        _nextStepAllowedAt = _clock + CooldownSeconds;
        return true;
    }

    private static int ReductionRank(HardwareProfile profile) => profile switch
    {
        HardwareProfile.Minimum => MostReducedRank,
        HardwareProfile.Low => 1,
        _ => 0
    };

    private static bool IsSteadyStateSample(float frameMs, float budgetMs, float elapsedSeconds) =>
        Numbers.IsPositiveFinite(frameMs) && frameMs <= MaxSampleMs &&
        Numbers.IsPositiveFinite(budgetMs) &&
        Numbers.IsPositiveFinite(elapsedSeconds) && elapsedSeconds <= MaxSampleSeconds;

    private void ResetWindow()
    {
        _windowSeconds = 0d;
        _windowCount = 0;
        _slowCount = 0;
    }
}
