using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.PartyAI.CampaignBehaviors
{
    internal sealed class PartyAIClanPartySettingsManager
    {
        public bool AutoDelegateBattleCommand { get; init; } = true;
        public bool EnhancedBattleAi { get; init; } = true;
        public InputKey BattleCommanderModifierKey => InputKey.LeftControl;
        public InputKey BattleCommanderKey => InputKey.M;
    }
}

namespace TaleWorlds.InputSystem
{
    public enum InputKey { Invalid, LeftControl, M }
    public static class Input
    {
        public static bool Toggle { get; set; }
        public static bool IsKeyPressed(InputKey key) => Toggle && key == InputKey.M;
        public static bool IsKeyDown(InputKey key) => key == InputKey.LeftControl;
    }
}

namespace TaleWorlds.Library
{
    public enum Color { Gray, Yellow, Green }
    public static class Colors
    {
        public const Color Gray = Color.Gray, Yellow = Color.Yellow, Green = Color.Green;
    }
    public record InformationMessage(string Text, Color Color);
    public static class InformationManager
    {
        public static List<string> Log { get; } = [];
        public static void DisplayMessage(InformationMessage message) => Log.Add(message.Text);
    }
}

namespace TaleWorlds.Core
{
    public static class MBCommon { public static bool IsPaused { get; set; } }
    public enum MissionMode { Deployment, Battle }
}

namespace Bannerlord.PartyAI.MissionBehaviors
{
    public record SmartPlayerTactic(Team Team);
}

namespace TaleWorlds.MountAndBlade
{
    public class MissionLogic
    {
        public Mission Mission { get; init; } = new();
        public virtual void OnMissionTick(float dt) { }
        public virtual void OnRemoveBehavior() { }
        protected virtual void OnEndMission() { }
    }
    public class Mission
    {
        public enum MissionTeamAITypeEnum { NoTeamAI, Field }
        public MissionTeamAITypeEnum MissionTeamAIType { get; set; } = MissionTeamAITypeEnum.Field;
        public MissionMode Mode { get; set; } = MissionMode.Battle;
        public bool IsDeploymentFinished { get; set; } = true;
        public bool IsFieldBattle { get; set; } = true;
        public bool IsNavalBattle { get; set; }
        public bool IsNavalRaidBattle { get; set; }
        public float CurrentTime { get; set; }
        public Team? PlayerTeam { get; set; }
        public Agent? MainAgent { get; set; }
    }
    public class Team
    {
        public Agent? Player { get; set; }
        public bool HasTeamAi { get; set; } = true;
        public bool IsPlayerGeneral { get; set; } = true;
        public Team TeamAI => this;
        public Team PlayerOrderController => this;
        public List<Formation> FormationsIncludingEmpty { get; } = [];
        public bool IsFormationSelectable(Formation f) => f.PlayerOwner == Player;
        public object? Tactic { get; set; }
        public void AddTacticOption(object tactic) => Tactic = tactic;
        public void RemoveTacticOption(Type type) => Tactic = null;
        public void ResetTactic(bool keepCurrentTactic) { }
        public bool IsCurrentTactic(object tactic) => Tactic == tactic;
        public Team QuerySystem => this;
        public int AllyUnitCount { get; set; } = 10;
        public int EnemyUnitCount { get; set; } = 10;
        public float TotalPowerRatio { get; set; } = 1;
    }
    public class Agent(Team team)
    {
        public Team Team => team;
        public bool Active { get; set; } = true;
        public bool IsActive() => Active;
    }
    public enum FiringOrder { FiringOrderFireAtWill, FiringOrderHoldYourFire }
    public class Formation(Team team)
    {
        public Team Team => team;
        public Agent? PlayerOwner { get; set; } = team.Player;
        public bool IsAIControlled { get; set; }
        public int CountOfUnits { get; set; } = 10;
        public FiringOrder FiringOrder { get; set; }
        public void SetControlledByAI(bool value) => IsAIControlled = value;
        public void SetFiringOrder(FiringOrder order) => FiringOrder = order;
        public Formation QuerySystem => this;
        public bool IsRangedFormation => true;
        public bool IsRangedCavalryFormation => false;
        public float MissileRangeAdjusted => 100;
        public object? CachedClosestEnemyFormation { get; set; } = new();
        public float CachedClosestEnemyFormationDistanceSquared => 20000;
    }
}
