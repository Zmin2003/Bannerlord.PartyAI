using System;
using System.Linq;

namespace Bannerlord.PartyAI.Domain;

// Both the panel and the editor use largest remainders, so opening a three-way
// split and saving it again cannot turn 100% into 99% or 101%.
internal static class CompositionPercentages
{
    internal static int[] Allocate(float[] weights, bool[] enabled, int total = 100)
    {
        var result = new int[weights.Length];
        var eligible = Enumerable.Range(0, weights.Length).Where(i => enabled[i]).ToArray();
        if (eligible.Length == 0 || total <= 0) return result;

        double Weight(int i) => weights[i] > 0 && !float.IsInfinity(weights[i]) ? weights[i] : 0;
        double sum = eligible.Sum(Weight);
        var fractions = new double[weights.Length];
        foreach (int i in eligible)
        {
            double share = sum > 0 ? total * Weight(i) / sum : (double)total / eligible.Length;
            result[i] = (int)Math.Floor(share);
            fractions[i] = share - result[i];
        }
        foreach (int i in eligible.OrderByDescending(i => fractions[i]).Take(total - result.Sum()))
        {
            result[i]++;
        }
        return result;
    }

    internal static int[] Adjust(int[] previous, bool[] locked, int changed, int requested)
    {
        if (locked[changed]) return previous;
        var adjustable = new bool[previous.Length];
        int available = 100;
        for (int i = 0; i < previous.Length; i++)
        {
            if (locked[i]) available -= previous[i];
            else if (i != changed) adjustable[i] = true;
        }

        int value = adjustable.Any(x => x) ? Math.Max(0, Math.Min(available, requested)) : available;
        var result = Allocate(Array.ConvertAll(previous, x => (float)x), adjustable, available - value);
        result[changed] = value;
        for (int i = 0; i < previous.Length; i++)
        {
            if (locked[i]) result[i] = previous[i];
        }
        return result;
    }
}
