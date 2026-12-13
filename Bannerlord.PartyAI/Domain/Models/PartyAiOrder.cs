using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.SaveSystem;

namespace Bannerlord.PartyAI.Domain.Models;

public class PartyAiOrder
{
    [SaveableProperty(1)] public IMapPoint? Target { get; set; }
    [SaveableProperty(2)] public PartyAiOrderType Behavior { get; set; }
    // Retained read-only so OnSessionLaunched can detect and scrub orphaned
    // automated orders loaded from legacy saves.
    [SaveableProperty(3)] public int AutomationToken { get; private set; }

    // A running fallback is disposable. It must never sit in front of a manual order.
    [SaveableProperty(4)] public bool IsFallback { get; private set; }

    public PartyAiOrder(
        PartyAiOrderType behavior,
        IMapPoint? target = null,
        bool isFallback = false)
    {
        IsFallback = isFallback;
        Target = target;
        Behavior = behavior;
    }

    public PartyAiOrder(PartyAiOrder original)
    {
        Target = original.Target;
        Behavior = original.Behavior;
    }
}
