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
    public static void Apply(Harmony harmony)
    {
        harmony.Patch<InventoryLogic>()
            .Method(x => x.CanGainXpFromDiscarding)
                .Postfix(CanGainXpFromDiscardingPostfix);
    }

    // PreventDonationExploit
    private static void CanGainXpFromDiscardingPostfix(InventoryLogic __instance, ref bool __result)
    {
        if (__instance?.LeftMemberRoster == null)
        {
            return;
        }

        // TODO cache this
        PropertyInfo? ownerPartyProperty = AccessTools.Property(typeof(TroopRoster), "OwnerParty");
        if (ownerPartyProperty is null)
        {
            return;
        }

        PartyBase? owner = ownerPartyProperty.GetValue(__instance.LeftMemberRoster) as PartyBase;

        if (owner?.MobileParty?.ActualClan == Clan.PlayerClan)
        {
            __result = false;
        }
    }
}
