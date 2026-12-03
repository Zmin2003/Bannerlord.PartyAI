namespace Bannerlord.PartyAI.Domain.Models;

public enum PartyAiOrderType
{
    None = 0,
    PatrolAroundPoint = 1,
    BesiegeSettlement = 2,
    DefendSettlement = 3,
    PatrolClanLands = 4,
    EscortParty = 5,
    StayInSettlement = 6,
    // Retired (direct map control removed); keep index pinned for save compatibility.
    AttackParty = 7,
    RecruitFromTemplate = 8,
    VisitSettlement = 9
}
