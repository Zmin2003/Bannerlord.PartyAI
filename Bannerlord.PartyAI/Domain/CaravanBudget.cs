using System;

namespace Bannerlord.PartyAI.Domain;

internal static class CaravanBudget
{
    internal const int Reserve = 5000;

    internal static int Spendable(int capital) => capital <= Reserve ? 0 : capital - Reserve;

    internal static bool CanSpend(int capital, int unitCost, int count)
        => unitCost >= 0 && count > 0 && (long)unitCost * count <= Spendable(capital);

    internal static int ConversionCost(int original, int replacement)
        => Math.Max(0, Math.Max(0, replacement) - Math.Max(0, original));

    // The launch reserve belongs to the player. It is independent of trade capital.
    internal static T? SelectTemplate<T>(bool hasPort, int gold, int reserve,
        Func<bool, int> getCost, Func<bool, T?> getTemplate, out int cost) where T : class
    {
        for (int i = hasPort ? 1 : 0; i >= 0; i--)
        {
            bool naval = i == 1;
            int price = getCost(naval);
            if (price < 0 || (long)gold - price < Math.Max(0, reserve))
                continue;

            T? template = getTemplate(naval);
            if (template != null)
            {
                cost = price;
                return template;
            }
        }
        cost = 0;
        return null;
    }
}
