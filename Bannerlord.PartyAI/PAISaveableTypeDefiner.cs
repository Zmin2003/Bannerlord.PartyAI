using Bannerlord.PartyAI.CampaignBehaviors.AiBehaviors;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.InputSystem;
using TaleWorlds.SaveSystem;

namespace Bannerlord.PartyAI;

internal class PAISaveableTypeDefiner : SaveableTypeDefiner
{
    public PAISaveableTypeDefiner() : base(548730888) { }

    protected override void DefineClassTypes()
    {
        AddClassDefinition(typeof(PartyAiEntitySettings), 1);
        AddClassDefinition(typeof(PAICustomTemplate), 2);
        AddClassDefinition(typeof(PartyComposition), 3);
        AddClassDefinition(typeof(PartyAiOrder), 4);
        AddClassDefinition(typeof(RecruitmentBehavior.PAISettlementVisitLog), 5);
        // Retired IDs 6..9 — keep stub registrations for legacy save compatibility; never reuse.
        AddClassDefinition(typeof(LegacyTownManagementOptionsStub), 6);
        AddClassDefinition(typeof(LegacyTownManagementSettlementSettingsStub), 7);
        AddClassDefinition(typeof(LegacyAutoDefenseAssignmentStub), 8);
        AddClassDefinition(typeof(LegacyTownGovernorAssignmentStateStub), 9);
    }

    protected override void DefineEnumTypes()
    {
        AddEnumDefinition(typeof(PartyAiOrderType), 1001);
        AddEnumDefinition(typeof(InputKey), 1002);
        AddEnumDefinition(typeof(SettlementAutomationLevel), 1003);
        // Retired IDs 1004..1006 — keep stub registrations for legacy save compatibility; never reuse.
        AddEnumDefinition(typeof(LegacyTownManagementStrategyStub), 1004);
        AddEnumDefinition(typeof(LegacyAutoGovernorModeStub), 1005);
        AddEnumDefinition(typeof(LegacyTownDefensePriorityStub), 1006);
    }

    protected override void DefineContainerDefinitions()
    {
        ConstructContainerDefinition(typeof(Dictionary<Hero, PartyAiEntitySettings>));
        ConstructContainerDefinition(typeof(Dictionary<Settlement, PartyAiEntitySettings>));
        ConstructContainerDefinition(typeof(List<PAICustomTemplate>));
        ConstructContainerDefinition(typeof(List<CharacterObject>));
        ConstructContainerDefinition(typeof(List<Hero>));
        ConstructContainerDefinition(typeof(Dictionary<Settlement, CampaignTime>));
        ConstructContainerDefinition(typeof(List<RecruitmentBehavior.PAISettlementVisitLog>));
        ConstructContainerDefinition(typeof(List<PartyAiOrder>));
        // Legacy containers for retired save stubs (dropped on next save).
        ConstructContainerDefinition(typeof(Dictionary<Settlement, LegacyTownManagementSettlementSettingsStub>));
        ConstructContainerDefinition(typeof(Dictionary<Settlement, LegacyTownGovernorAssignmentStateStub>));
        ConstructContainerDefinition(typeof(Dictionary<Hero, LegacyAutoDefenseAssignmentStub>));
        ConstructContainerDefinition(typeof(Dictionary<Hero, CampaignTime>));
    }
}
