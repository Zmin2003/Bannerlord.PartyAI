using System;

namespace Bannerlord.PartyAI.MissionBehaviors;

internal enum PowerBracket { Uninitialized, Disadvantaged, Balanced, Advantaged }

internal static class BattleDecisions
{
    internal static bool ValidRatio(float ratio) => ratio > 0f && !float.IsInfinity(ratio);

    internal static bool TryEstimate(int allies, int enemies, float ratio, out int percent)
    {
        percent = 0;
        if (allies <= 0 || enemies <= 0 || !ValidRatio(ratio) || ratio * 100d > int.MaxValue)
            return false;

        percent = Math.Max(1, (int)Math.Round(ratio * 100d));
        return true;
    }

    // A short fluctuation across the entry threshold should not reset every formation.
    internal static PowerBracket UpdateBracket(PowerBracket previous, float ratio)
    {
        if (!ValidRatio(ratio))
            return previous == PowerBracket.Uninitialized ? PowerBracket.Balanced : previous;
        if (ratio < 0.85f || (previous == PowerBracket.Disadvantaged && ratio < 0.90f))
            return PowerBracket.Disadvantaged;
        if (ratio >= 1.20f || (previous == PowerBracket.Advantaged && ratio >= 1.15f))
            return PowerBracket.Advantaged;
        return PowerBracket.Balanced;
    }

    internal static bool ShouldPress(PowerBracket bracket, int allies, int enemies)
        => allies > 0 && enemies > 0 && (bracket == PowerBracket.Advantaged
            || (bracket == PowerBracket.Balanced && enemies <= allies * 0.45f));
}
