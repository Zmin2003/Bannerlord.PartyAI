using Bannerlord.PartyAI.Models;
using HarmonyLib;
using HarmonyLib.PatchBuilder;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace Bannerlord.PartyAI.Patches;

internal class AiMilitaryBehaviorPatches
{
    public static void Apply(Harmony harmony)
    {
        harmony.Patch<AiMilitaryBehavior>()
            .Method("AiHourlyTick")
                .Postfix(AiHourlyTickPostfix);
    }

    private static void AiHourlyTickPostfix(MobileParty mobileParty, PartyThinkParams p)
    {
        PreventSoloSieging(mobileParty, p);
    }

    private static void PreventSoloSieging(MobileParty mobileParty, PartyThinkParams partyThinkParams)
    {
        if (mobileParty is null
            || partyThinkParams?.AIBehaviorScores is null
            || SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(mobileParty.LeaderHero))
        {
            return;
        }

        PartyAiEntitySettings heroSettings = SubModule.PartySettingsManager.Settings(mobileParty.LeaderHero);

        if (heroSettings.AllowSieging)
        {
            return;
        }

        List<AIBehaviorData> overrides = new();

        for (int i = 0; i < partyThinkParams.AIBehaviorScores.Count; i++)
        {
            (AIBehaviorData, float) score = partyThinkParams.AIBehaviorScores[i];

            if (score.Item1.AiBehavior == AiBehavior.BesiegeSettlement)
            {
                overrides.Add(score.Item1);
            }
        }

        foreach (AIBehaviorData o in overrides)
        {
            partyThinkParams.SetBehaviorScore(o, 0f);
        }
    }
}
