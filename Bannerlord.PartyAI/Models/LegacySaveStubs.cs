namespace Bannerlord.PartyAI.Models;

// Minimal stub types solely to keep TaleWorlds SaveSystem deserializing
// saves created on earlier commits that serialized removed settlement/defense
// behaviors. Their data is never read back and is dropped on next save.
// Never reuse PAISaveableTypeDefiner class IDs 6..9 or enum IDs 1004..1006.

internal sealed class LegacyTownManagementOptionsStub
{
    public LegacyTownManagementOptionsStub() { }
}

internal sealed class LegacyTownManagementSettlementSettingsStub
{
    public LegacyTownManagementSettlementSettingsStub() { }
}

internal sealed class LegacyAutoDefenseAssignmentStub
{
    public LegacyAutoDefenseAssignmentStub() { }
}

internal sealed class LegacyTownGovernorAssignmentStateStub
{
    public LegacyTownGovernorAssignmentStateStub() { }
}

internal enum LegacyTownManagementStrategyStub
{
    Balanced = 0,
    Stability = 1,
    Economy = 2,
    Military = 3
}

internal enum LegacyAutoGovernorModeStub
{
    Off = 0,
    Recommend = 1,
    Assign = 2
}

internal enum LegacyTownDefensePriorityStub
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}
