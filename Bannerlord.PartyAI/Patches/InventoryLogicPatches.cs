using HarmonyLib;
using HarmonyLib.PatchBuilder;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;

namespace Bannerlord.PartyAI.Patches;

internal class InventoryLogicPatches
{
    private static readonly PropertyInfo? OwnerPartyProperty = AccessTools.Property(
        typeof(TroopRoster),
        "OwnerParty");

    public static void Apply(Harmony harmony)
    {
        if (OwnerPartyProperty is null)
        {
            TaleWorlds.Library.Debug.Print("[PartyAI] Skipping InventoryLogic patch: TroopRoster.OwnerParty property not found.");
            return;
        }

        harmony.Patch<InventoryLogic>()
            .Method(x => x.CanGainXpFromDiscarding)
                .Postfix(CanGainXpFromDiscardingPostfix);
    }

    // PreventDonationExploit
    private static void CanGainXpFromDiscardingPostfix(InventoryLogic __instance, ref bool __result)
    {
        if (__instance?.LeftMemberRoster == null
            || OwnerPartyProperty is null
            || Clan.PlayerClan is null)
        {
            return;
        }

        PartyBase? owner = OwnerPartyProperty.GetValue(__instance.LeftMemberRoster) as PartyBase;

        if (owner?.MobileParty?.ActualClan == Clan.PlayerClan)
        {
            __result = false;
        }
    }
}
