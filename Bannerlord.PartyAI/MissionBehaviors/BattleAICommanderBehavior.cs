using Bannerlord.PartyAI.CampaignBehaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.PartyAI.MissionBehaviors;

internal sealed class BattleAICommanderBehavior : MissionLogic
{
    private const float EnhancedTickInterval = 0.5f;

    private readonly PartyAIClanPartySettingsManager? _settings;
    private readonly Dictionary<Formation, (bool WasAI, FiringOrder Order)> _formations = new();
    private readonly Dictionary<Formation, FiringOrder> _temporaryOrders = new();
    private Team? _delegatedTeam;
    private Agent? _commander;
    private int _attemptsRemaining = 20;
    private float _nextAttempt;
    private bool _battleAssessmentShown;
    private float _nextEnhancedTickTime;
    private SmartPlayerTactic? _smartTactic;

    internal BattleAICommanderBehavior(PartyAIClanPartySettingsManager? settings)
    {
        _settings = settings;
    }

    public override void OnMissionTick(float dt)
    {
        if (Mission is null || MBCommon.IsPaused)
            return;

        if (_delegatedTeam != null
            && (_delegatedTeam != Mission.PlayerTeam || _commander != Mission.MainAgent))
        {
            StopDelegation(restoreControl: false);
        }

        if (IsTogglePressed())
        {
            // A manual decision always wins, including on the first frame after deployment.
            _attemptsRemaining = 0;
            if (_delegatedTeam == null)
            {
                if (!EnableAiCommand())
                    DisplayMessage(new TextObject("{=PAI_BATTLE_COMMANDER_UNAVAILABLE}AI command requires completed deployment and a formation under your command."), Colors.Yellow);
            }
            else if (_commander?.IsActive() != true)
            {
                DisplayMessage(new TextObject("{=PAI_BATTLE_COMMANDER_CANNOT_RESUME}You cannot resume formation command while your character is incapacitated."), Colors.Yellow);
            }
            else
            {
                StopDelegation(restoreControl: true);
                DisplayMessage(new TextObject("{=PAI_BATTLE_COMMANDER_DISABLED}You have resumed command of your formations."), Colors.Green);
            }
            return;
        }

        if (_delegatedTeam == null)
        {
            // Team, player agent and order controller can arrive on different ticks.
            if (_attemptsRemaining > 0 && AutoDelegateBattleCommand && Mission.Mode == MissionMode.Battle
                && Mission.IsDeploymentFinished && Mission.CurrentTime >= _nextAttempt)
            {
                _attemptsRemaining--;
                _nextAttempt = Mission.CurrentTime + EnhancedTickInterval;
                if (EnableAiCommand())
                    _attemptsRemaining = 0;
            }
            return;
        }

        if (Mission.Mode != MissionMode.Battle || Mission.CurrentTime < _nextEnhancedTickTime)
            return;

        _nextEnhancedTickTime = Mission.CurrentTime + EnhancedTickInterval;
        if (_commander?.IsActive() == true)
            DelegateNewFormations(_delegatedTeam, _commander);
        ShowBattleAssessment(_delegatedTeam);
        TickEnhancedAi(_delegatedTeam);
    }

    public override void OnRemoveBehavior()
    {
        StopDelegation(restoreControl: Mission?.Mode == MissionMode.Battle && _commander?.IsActive() == true);
        base.OnRemoveBehavior();
    }

    protected override void OnEndMission()
    {
        // Native mission objects are being torn down. No further command writes.
        ClearState();
        base.OnEndMission();
    }

    private void ClearState()
    {
        _formations.Clear();
        _temporaryOrders.Clear();
        _smartTactic = null;
        _delegatedTeam = null;
        _commander = null;
    }

    private bool EnableAiCommand()
    {
        Team? team = Mission?.PlayerTeam;
        Agent? player = Mission?.MainAgent;
        if (Mission == null || team?.PlayerOrderController == null || player == null
            || player.Team != team || !player.IsActive() || !team.HasTeamAi
            || team.FormationsIncludingEmpty == null
            || Mission.MissionTeamAIType == Mission.MissionTeamAITypeEnum.NoTeamAI
            || Mission.IsNavalBattle || Mission.IsNavalRaidBattle)
            return false;

        DelegateNewFormations(team, player);
        if (_formations.Count == 0)
            return false;

        _delegatedTeam = team;
        _commander = player;
        if (team.IsPlayerGeneral)
            EnableSmartCommander(team);
        ShowBattleAssessment(team);

        TextObject message = new(
            "{=PAI_BATTLE_COMMANDER_ENABLED}The battle AI now commands your formations. You still control your character. Press {KEYBIND} to resume command.");
        message.SetTextVariable("KEYBIND", GetKeybindText());
        DisplayMessage(message, Colors.Green);
        return true;
    }

    private void DelegateNewFormations(Team team, Agent player)
    {
        if (team.PlayerOrderController is null || team.FormationsIncludingEmpty is null)
            return;

        // A new wave may populate an empty formation. Never re-delegate one taken back manually.
        foreach (Formation formation in team.FormationsIncludingEmpty)
        {
            if (formation == null || formation.Team != team || formation.CountOfUnits <= 0
                || _formations.ContainsKey(formation)
                || (formation.PlayerOwner != null && formation.PlayerOwner != player)
                || !team.PlayerOrderController.IsFormationSelectable(formation))
                continue;

            _formations[formation] = (formation.IsAIControlled, formation.FiringOrder);
            if (!formation.IsAIControlled)
                formation.SetControlledByAI(true);
        }
    }

    private void StopDelegation(bool restoreControl)
    {
        if (_delegatedTeam == null)
            return;

        DisableSmartCommander(_delegatedTeam);
        foreach (var entry in _formations)
        {
            Formation formation = entry.Key;
            if (formation.Team != _delegatedTeam
                || (formation.PlayerOwner != null && formation.PlayerOwner != _commander))
                continue;

            bool restoreOrder = HasTemporaryOrder(formation);
            if (restoreControl && !entry.Value.WasAI && formation.IsAIControlled)
                formation.SetControlledByAI(false);
            if (restoreOrder)
                formation.SetFiringOrder(entry.Value.Order);
        }
        ClearState();
    }

    private void EnableSmartCommander(Team? team)
    {
        if (team is null
            || team.TeamAI is null
            || !EnhancedBattleAi
            || Mission is null
            || !Mission.IsFieldBattle
            || Mission.IsNavalBattle
            || Mission.IsNavalRaidBattle
            || HasExternalBattleAi())
        {
            return;
        }

        team.RemoveTacticOption(typeof(SmartPlayerTactic));
        _smartTactic = new SmartPlayerTactic(team);
        team.AddTacticOption(_smartTactic);
        team.TeamAI.ResetTactic(keepCurrentTactic: false);
        _nextEnhancedTickTime = Mission.CurrentTime;
    }

    private void DisableSmartCommander(Team? team)
    {
        if (_smartTactic == null || team?.TeamAI == null)
        {
            _smartTactic = null;
            return;
        }

        team.RemoveTacticOption(typeof(SmartPlayerTactic));
        team.TeamAI.ResetTactic(keepCurrentTactic: false);
        _smartTactic = null;
    }

    private void TickEnhancedAi(Team team)
    {
        if (_smartTactic == null)
            return;

        bool active = _commander?.IsActive() == true && team.TeamAI?.IsCurrentTactic(_smartTactic) == true;
        foreach (var entry in _formations)
        {
            Formation formation = entry.Key;
            if (formation.Team != team || (formation.PlayerOwner != null && formation.PlayerOwner != _commander))
            {
                _temporaryOrders.Remove(formation);
                continue;
            }

            if (!active || !formation.IsAIControlled || formation.CountOfUnits == 0
                || formation.CachedClosestEnemyFormation == null || formation.QuerySystem == null
                || (!formation.QuerySystem.IsRangedFormation && !formation.QuerySystem.IsRangedCavalryFormation))
            {
                if (HasTemporaryOrder(formation))
                    formation.SetFiringOrder(entry.Value.Order);
                _temporaryOrders.Remove(formation);
                continue;
            }
            ApplyFireDiscipline(formation);
        }
    }

    private bool HasTemporaryOrder(Formation formation)
        => _temporaryOrders.TryGetValue(formation, out FiringOrder order) && formation.FiringOrder == order;

    private void ApplyFireDiscipline(Formation formation)
    {
        float effectiveRange = formation.QuerySystem.MissileRangeAdjusted;
        float distanceSquared = formation.CachedClosestEnemyFormationDistanceSquared;
        if (!BattleDecisions.ValidRatio(effectiveRange) || effectiveRange <= 1f
            || float.IsNaN(distanceSquared)
            || float.IsInfinity(distanceSquared)
            || distanceSquared < 0f)
        {
            return;
        }

        float distance = MathF.Sqrt(distanceSquared);
        float openFireDistance = effectiveRange * 0.82f;
        float holdFireDistance = effectiveRange * 0.98f;

        if (distance <= openFireDistance
            && formation.FiringOrder != FiringOrder.FiringOrderFireAtWill)
        {
            _temporaryOrders[formation] = FiringOrder.FiringOrderFireAtWill;
            formation.SetFiringOrder(FiringOrder.FiringOrderFireAtWill);
        }
        else if (distance >= holdFireDistance
            && formation.FiringOrder != FiringOrder.FiringOrderHoldYourFire)
        {
            _temporaryOrders[formation] = FiringOrder.FiringOrderHoldYourFire;
            formation.SetFiringOrder(FiringOrder.FiringOrderHoldYourFire);
        }
    }

    private void ShowBattleAssessment(Team? team)
    {
        if (_battleAssessmentShown
            || Mission is null
            || !Mission.IsFieldBattle
            || team?.QuerySystem is null)
        {
            return;
        }

        int allies = team.QuerySystem.AllyUnitCount;
        int enemies = team.QuerySystem.EnemyUnitCount;
        if (!BattleDecisions.TryEstimate(allies, enemies, team.QuerySystem.TotalPowerRatio, out int powerPercent))
            return;

        _battleAssessmentShown = true;

        TextObject assessment = new(
            "{=PAI_BATTLE_ASSESSMENT}Battle estimate: {ALLY} vs {ENEMY} troops; allied combat power is about {POWER}% of the enemy.");
        assessment.SetTextVariable("ALLY", allies);
        assessment.SetTextVariable("ENEMY", enemies);
        assessment.SetTextVariable("POWER", powerPercent);
        DisplayMessage(
            assessment,
            powerPercent < 90 ? Colors.Yellow : Colors.Gray);

        float headcountRatio = (allies + 1f) / (enemies + 1f);
        if (headcountRatio >= 0.85f
            && headcountRatio <= 1.15f
            && powerPercent < 90)
        {
            DisplayMessage(
                new TextObject("{=PAI_EQUAL_NUMBERS_WARNING}Headcounts are close, but troop tiers, equipment and unit matchups put your side at a real disadvantage."),
                Colors.Yellow);
        }
    }

    private bool IsTogglePressed()
    {
        if (MBCommon.IsPaused
            || Mission is null
            || Mission.Mode != MissionMode.Battle
            || !Mission.IsDeploymentFinished)
        {
            return false;
        }

        InputKey key = BattleCommanderKey;
        return key != InputKey.Invalid
            && Input.IsKeyPressed(key)
            && (BattleCommanderModifierKey == InputKey.Invalid
                || Input.IsKeyDown(BattleCommanderModifierKey));
    }

    private string GetKeybindText()
    {
        return BattleCommanderModifierKey switch
        {
            InputKey.Invalid => BattleCommanderKey.ToString(),
            InputKey.LeftControl => $"Ctrl+{BattleCommanderKey}",
            _ => $"{BattleCommanderModifierKey}+{BattleCommanderKey}"
        };
    }

    private bool AutoDelegateBattleCommand => _settings?.AutoDelegateBattleCommand ?? true;

    private bool EnhancedBattleAi => _settings?.EnhancedBattleAi ?? true;

    private InputKey BattleCommanderModifierKey => _settings?.BattleCommanderModifierKey ?? InputKey.LeftControl;

    private InputKey BattleCommanderKey => _settings?.BattleCommanderKey ?? InputKey.M;

    private static bool HasExternalBattleAi()
    {
        return AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
        {
            string? name = assembly.GetName().Name;
            return name != null
                && (name.Equals("RBMAI", StringComparison.OrdinalIgnoreCase)
                    || name.IndexOf("RealisticBattleAi", StringComparison.OrdinalIgnoreCase) >= 0);
        });
    }

    private static void DisplayMessage(TextObject text, Color color)
    {
        TaleWorlds.Library.InformationManager.DisplayMessage(new InformationMessage(text.ToString(), color));
    }
}
