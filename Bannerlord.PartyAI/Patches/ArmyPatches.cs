using HarmonyLib;
using HarmonyLib.PatchBuilder;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.Patches;

internal class ArmyPatches
{
    private static FieldInfo HourlyTickEvent = default!;
    private static MethodInfo AddEventHandlers = default!;

    public static void Apply(Harmony harmony)
    {
        HourlyTickEvent = AccessTools.Field(typeof(Army), "_hourlyTickEvent");
        AddEventHandlers = AccessTools.Method(typeof(Army), "AddEventHandlers");

        // Both are private game internals: a game update can rename or
        // remove them. Never let a missing target crash module load or
        // army dispersion; log and skip this patch instead (same pattern
        // as GarrisonTroopsCampaignBehaviorPatches).
        if (HourlyTickEvent is null || AddEventHandlers is null)
        {
            Debug.Print("[PartyAI] Skipping army hourly-tick patch: Army._hourlyTickEvent or AddEventHandlers not found; the army dispersion crash workaround will not apply.");
            return;
        }

        harmony.Patch<Army>()
            .Method("DisperseInternal")
                .Prefix(DisperseInternalPrefix);
    }

    private static void DisperseInternalPrefix(Army __instance)
    {
        // this patches an issue where Army._hourlyTickEvent will be null for some reason
        // and cause a crash on army dispersion
        if (__instance is null || HourlyTickEvent is null || AddEventHandlers is null)
        {
            return;
        }

        if (HourlyTickEvent.GetValue(__instance) == null)
        {
            AddEventHandlers.Invoke(__instance, new object[] { });
        }
    }
}
