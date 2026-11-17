#if !LOWER_THAN_1_5
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.Patches;

public class GarrisonTroopsCampaignBehaviorPatches
{
    private static FieldInfo _partyGarrisonTransferDataArgsMobilePartyField = null!;

    public static void Apply(Harmony harmony)
    {
        var partyGarrisonTransferDataArgsType = typeof(GarrisonTroopsCampaignBehavior)
            .GetNestedType("PartyGarrisonTransferDataArgs", BindingFlags.NonPublic);
        var armyGarrisonTransferDataArgsType = typeof(GarrisonTroopsCampaignBehavior)
            .GetNestedType("ArmyGarrisonTransferDataArgs", BindingFlags.NonPublic);

        // Both nested types are private game internals: they can be renamed or
        // removed by a game update. Never let a missing type crash module load;
        // log and skip the garrison patches instead (same pattern as
        // PartyAiSaveCompatibilityPatches).
        if (partyGarrisonTransferDataArgsType == null || armyGarrisonTransferDataArgsType == null)
        {
            Debug.Print("[PartyAI] Skipping garrison troop patches: GarrisonTroopsCampaignBehavior nested transfer-data types not found; troop donation/take limits will not apply.");
            return;
        }

        _partyGarrisonTransferDataArgsMobilePartyField = partyGarrisonTransferDataArgsType.Field("MobileParty");
        if (_partyGarrisonTransferDataArgsMobilePartyField == null)
        {
            Debug.Print("[PartyAI] Skipping garrison troop patches: MobileParty field not found on PartyGarrisonTransferDataArgs.");
            return;
        }

        PatchMethod(harmony, partyGarrisonTransferDataArgsType, "GetNumberOfTroopsToLeaveForParty", nameof(GetNumberOfTroopsToLeaveForPartyPostfix));
        PatchMethod(harmony, partyGarrisonTransferDataArgsType, "GetNumberOfTroopsToTakeForParty", nameof(GetNumberOfTroopsToTakeForPartyPostfix));
        PatchMethod(harmony, armyGarrisonTransferDataArgsType, "GetTroopsToLeaveDataForArmy", nameof(GetTroopsToLeaveDataForArmyPostfix));
        PatchMethod(harmony, armyGarrisonTransferDataArgsType, "GetTroopsToTakeDataForArmy", nameof(GetTroopsToTakeDataForArmyPostfix));
    }

    // Patches each target method independently: one renamed/removed game
    // method only disables its own patch, never the other three.
    private static void PatchMethod(Harmony harmony, Type targetType, string methodName, string postfixName)
    {
        var targetMethod = AccessTools.Method(targetType, methodName);
        if (targetMethod == null)
        {
            Debug.Print($"[PartyAI] Skipping garrison troop patch: {targetType.Name}.{methodName} not found.");
            return;
        }

        var postfix = AccessTools.Method(typeof(GarrisonTroopsCampaignBehaviorPatches), postfixName);
        if (postfix == null)
        {
            Debug.Print($"[PartyAI] Skipping garrison troop patch: postfix {postfixName} not found.");
            return;
        }

        harmony.Patch(targetMethod, postfix: postfix);
    }

    private static void GetNumberOfTroopsToLeaveForPartyPostfix(ref object __instance, ref int __result)
    {
        var mobileParty = (MobileParty)_partyGarrisonTransferDataArgsMobilePartyField
            .GetValue(__instance);

        if (mobileParty == null)
        {
            return;
        }

        if (!CanDonateTroops(mobileParty))
        {
            __result = 0;
        }
    }

    private static void GetNumberOfTroopsToTakeForPartyPostfix(ref object __instance, ref int __result)
    {
        var mobileParty = (MobileParty)_partyGarrisonTransferDataArgsMobilePartyField
            .GetValue(__instance);

        if (mobileParty == null)
        {
            return;
        }

        if (!CanTakeTroops(mobileParty))
        {
            __result = 0;
        }
    }

    private static void GetTroopsToLeaveDataForArmyPostfix(ref List<(MobileParty Party, int)> __result)
    {
        if (__result == null)
        {
            return;
        }

        __result = [.. __result.Where(tuple => CanDonateTroops(tuple.Party))];
    }

    private static void GetTroopsToTakeDataForArmyPostfix(ref List<(MobileParty Party, int)> __result)
    {
        if (__result == null)
        {
            return;
        }

        __result = [.. __result.Where(tuple => CanTakeTroops(tuple.Party))];
    }

    private static bool CanDonateTroops(MobileParty party)
    {
        if (party == null || !SubModule.PartySettingsManager.IsHeroManageable(party.LeaderHero))
        {
            return true;
        }

        var heroSettings = SubModule.PartySettingsManager.Settings(party.LeaderHero);
        return heroSettings.AllowDonateTroops;
    }

    private static bool CanTakeTroops(MobileParty party)
    {
        if (party == null || !SubModule.PartySettingsManager.IsHeroManageable(party.LeaderHero))
        {
            return true;
        }

        var heroSettings = SubModule.PartySettingsManager.Settings(party.LeaderHero);
        return heroSettings.AllowTakeTroopsFromSettlement
            && heroSettings.AllowRecruitment;
    }
}
#endif
