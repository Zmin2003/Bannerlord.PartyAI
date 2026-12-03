using System.Diagnostics.CodeAnalysis;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.PartyAI.MissionBehaviors;

internal sealed class SmartPlayerTactic : TacticComponent
{
    private enum BattlePhase
    {
        Uninitialized,
        Hold,
        Approach,
        Engage,
        Press
    }

    private enum PowerBracket
    {
        Uninitialized,
        Disadvantaged,
        Balanced,
        Advantaged
    }

    private BattlePhase _phase = BattlePhase.Uninitialized;
    private PowerBracket _powerBracket = PowerBracket.Uninitialized;

    internal SmartPlayerTactic(Team team)
        : base(team)
    {
    }

    protected override void ManageFormationCounts()
    {
        AssignTacticFormations1121();
    }

    protected override bool CheckAndSetAvailableFormationsChanged()
    {
        if (Team is null)
        {
            return false;
        }

        int controlledCount = Team.GetAIControlledFormationCount();
        bool changed = controlledCount != _AIControlledFormationCount;
        _AIControlledFormationCount = controlledCount;

        changed |= !IsValid(_mainInfantry, static formation => formation.QuerySystem?.IsInfantryFormation == true);
        changed |= !IsValid(_archers, static formation => formation.QuerySystem?.IsRangedFormation == true);
        changed |= !IsValid(_leftCavalry, static formation => formation.QuerySystem?.IsCavalryFormation == true);
        changed |= !IsValid(_rightCavalry, static formation => formation.QuerySystem?.IsCavalryFormation == true);
        changed |= !IsValid(_rangedCavalry, static formation => formation.QuerySystem?.IsRangedCavalryFormation == true);

        if (changed)
        {
            IsTacticReapplyNeeded = true;
        }

        return changed;
    }

    public override void TickOccasionally()
    {
        if (!AreFormationsCreated || Team?.QuerySystem is null)
        {
            base.TickOccasionally();
            return;
        }

        bool formationsChanged = CheckAndSetAvailableFormationsChanged();
        if (formationsChanged)
        {
            ManageFormationCounts();
        }

        BattlePhase nextPhase = DeterminePhase();
        PowerBracket nextBracket = DeterminePowerBracket();
        if (formationsChanged
            || nextPhase != _phase
            || nextBracket != _powerBracket
            || IsTacticReapplyNeeded)
        {
            _phase = nextPhase;
            _powerBracket = nextBracket;
            ApplyPhase();
            IsTacticReapplyNeeded = false;
        }

        base.TickOccasionally();
    }

    protected override float GetTacticWeight()
    {
        if (Team?.QuerySystem is null)
        {
            return 0f;
        }

        float powerRatio = MBMath.ClampFloat(Team.QuerySystem.RemainingPowerRatio, 0.5f, 2f);
        int activeClasses = 0;
        activeClasses += Team.QuerySystem.InfantryRatio > 0.08f ? 1 : 0;
        activeClasses += Team.QuerySystem.RangedRatio > 0.08f ? 1 : 0;
        activeClasses += Team.QuerySystem.CavalryRatio > 0.08f ? 1 : 0;
        activeClasses += Team.QuerySystem.RangedCavalryRatio > 0.08f ? 1 : 0;

        float combinedArmsFactor = 0.82f + activeClasses * 0.07f;
        float defensivePenalty = powerRatio < 0.85f ? 0.72f : 1f;
        return combinedArmsFactor * defensivePenalty * MathF.Sqrt(powerRatio);
    }

    private PowerBracket DeterminePowerBracket()
    {
        float powerRatio = Team?.QuerySystem?.RemainingPowerRatio ?? 1f;
        if (powerRatio < 0.85f)
        {
            return PowerBracket.Disadvantaged;
        }

        if (powerRatio >= 1.20f)
        {
            return PowerBracket.Advantaged;
        }

        return PowerBracket.Balanced;
    }

    private BattlePhase DeterminePhase()
    {
        bool isDefenseApplicable = Team?.TeamAI?.IsDefenseApplicable == true;
        if (Team?.QuerySystem is null)
        {
            return isDefenseApplicable ? BattlePhase.Hold : BattlePhase.Approach;
        }

        Formation? reference = _mainInfantry ?? _archers ?? _leftCavalry ?? _rightCavalry ?? _rangedCavalry;
        if (reference is null || !TryGetNearestThreatContactTime(reference, out float timeToContact))
        {
            return isDefenseApplicable ? BattlePhase.Hold : BattlePhase.Approach;
        }

        float joinThreshold = _phase >= BattlePhase.Engage ? 12f : 8f;

        float powerRatio = Team.QuerySystem.RemainingPowerRatio;
        bool shouldDefend = isDefenseApplicable
            || powerRatio < 0.92f
            || (Team.QuerySystem.AllyRangedRatio
                > Team.QuerySystem.EnemyRangedRatio + 0.15f);

        if (timeToContact > joinThreshold)
        {
            return shouldDefend
                ? BattlePhase.Hold
                : BattlePhase.Approach;
        }

        bool hasDecisiveAdvantage = powerRatio >= 1.20f;
        bool enemyIsCollapsing = Team.QuerySystem.EnemyUnitCount <= MathF.Max(10f, Team.QuerySystem.AllyUnitCount * 0.45f);
        return hasDecisiveAdvantage || enemyIsCollapsing
            ? BattlePhase.Press
            : BattlePhase.Engage;
    }

    private bool TryGetNearestThreatContactTime(Formation reference, out float timeToContact)
    {
        timeToContact = float.PositiveInfinity;
        if (reference is null || Team?.QuerySystem is null)
        {
            return false;
        }

        float minSignificantUnits = MathF.Max(5f, Team.QuerySystem.EnemyUnitCount * 0.15f);
        Vec2 referencePos = reference.CurrentPosition;
        bool foundSignificant = false;

        if (Team.Mission?.Teams is not null)
        {
            foreach (Team team in Team.Mission.Teams)
            {
                if (team is null || !team.IsEnemyOf(Team) || team.FormationsIncludingEmpty is null)
                {
                    continue;
                }

                foreach (Formation enemyFormation in team.FormationsIncludingEmpty)
                {
                    if (enemyFormation is null
                        || enemyFormation.CountOfUnits < minSignificantUnits
                        || enemyFormation.QuerySystem is null)
                    {
                        continue;
                    }

                    float distSq = referencePos.DistanceSquared(enemyFormation.CurrentPosition);
                    if (float.IsNaN(distSq) || float.IsInfinity(distSq) || distSq < 0f)
                    {
                        continue;
                    }

                    float distance = MathF.Sqrt(distSq);
                    float enemySpeed = MathF.Max(enemyFormation.QuerySystem.MovementSpeedMaximum, 1f);
                    float contact = distance / enemySpeed;
                    if (contact < timeToContact)
                    {
                        timeToContact = contact;
                        foundSignificant = true;
                    }
                }
            }
        }

        if (foundSignificant && !float.IsNaN(timeToContact) && !float.IsInfinity(timeToContact))
        {
            return true;
        }

        FormationQuerySystem? fallbackEnemy = reference.CachedClosestEnemyFormation;
        float fallbackDistSq = reference.CachedClosestEnemyFormationDistanceSquared;
        if (fallbackEnemy is null
            || float.IsNaN(fallbackDistSq)
            || float.IsInfinity(fallbackDistSq)
            || fallbackDistSq < 0f)
        {
            return false;
        }

        float fallbackDistance = MathF.Sqrt(fallbackDistSq);
        float fallbackSpeed = MathF.Max(fallbackEnemy.MovementSpeedMaximum, 1f);
        timeToContact = fallbackDistance / fallbackSpeed;
        return !float.IsNaN(timeToContact) && !float.IsInfinity(timeToContact);
    }

    private void ApplyPhase()
    {
        if (Team?.QuerySystem is null)
        {
            return;
        }

        ApplyInfantryPhase();
        ApplyRangedPhase();
        ApplyCavalryPhase(_leftCavalry, FormationAI.BehaviorSide.Left);
        ApplyCavalryPhase(_rightCavalry, FormationAI.BehaviorSide.Right);
        ApplyHorseArcherPhase();
    }

    private void ApplyInfantryPhase()
    {
        if (!Prepare(_mainInfantry) || Team?.QuerySystem is null)
        {
            return;
        }

        switch (_phase)
        {
            case BattlePhase.Hold:
                SetInfantryArrangement(defensive: true);
                if (_mainInfantry.AI.SetBehaviorWeight<BehaviorHoldHighGround>(1.8f) is { } holdHighGround)
                {
                    holdHighGround.RangedAllyFormation = _archers;
                }
                _mainInfantry.AI.SetBehaviorWeight<BehaviorTacticalCharge>(0.15f);
                break;
            case BattlePhase.Approach:
                SetInfantryArrangement(defensive: Team.QuerySystem.EnemyRangedRatio > 0.20f);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorCautiousAdvance>(1.8f);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorAdvance>(0.7f);
                break;
            case BattlePhase.Engage:
                SetInfantryArrangement(defensive: false);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorCautiousAdvance>(0.8f);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorTacticalCharge>(
                    Team.QuerySystem.RemainingPowerRatio < 0.85f ? 1.1f : 1.8f);
                break;
            case BattlePhase.Press:
                SetInfantryArrangement(defensive: false);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorTacticalCharge>(2.2f);
                _mainInfantry.AI.SetBehaviorWeight<BehaviorCharge>(1.2f);
                break;
        }
    }

    private void ApplyRangedPhase()
    {
        if (!Prepare(_archers))
        {
            return;
        }

        switch (_phase)
        {
            case BattlePhase.Hold:
            case BattlePhase.Approach:
                _archers.SetArrangementOrder(new ArrangementOrder(
                    ArrangementOrder.ArrangementOrderEnum.Loose));
                _archers.AI.SetBehaviorWeight<BehaviorScreenedSkirmish>(1.8f);
                _archers.AI.SetBehaviorWeight<BehaviorSkirmishLine>(1.5f);
                _archers.AI.SetBehaviorWeight<BehaviorSkirmish>(0.6f);
                break;
            case BattlePhase.Engage:
                _archers.SetArrangementOrder(new ArrangementOrder(
                    ArrangementOrder.ArrangementOrderEnum.Loose));
                _archers.AI.SetBehaviorWeight<BehaviorScreenedSkirmish>(1.5f);
                _archers.AI.SetBehaviorWeight<BehaviorSkirmish>(1.8f);
                _archers.AI.SetBehaviorWeight<BehaviorSkirmishLine>(1.2f);
                break;
            case BattlePhase.Press:
                _archers.SetArrangementOrder(new ArrangementOrder(
                    ArrangementOrder.ArrangementOrderEnum.Line));
                _archers.AI.SetBehaviorWeight<BehaviorSkirmishLine>(1.4f);
                _archers.AI.SetBehaviorWeight<BehaviorAdvance>(1.1f);
                _archers.AI.SetBehaviorWeight<BehaviorSkirmish>(0.8f);
                break;
        }
    }

    private void ApplyCavalryPhase(Formation? cavalry, FormationAI.BehaviorSide side)
    {
        if (!Prepare(cavalry) || Team?.QuerySystem is null)
        {
            return;
        }

        cavalry.SetArrangementOrder(new ArrangementOrder(
            ArrangementOrder.ArrangementOrderEnum.Skein));

        if (_phase is BattlePhase.Hold or BattlePhase.Approach
            || Team.QuerySystem.RemainingPowerRatio < 0.85f)
        {
            if (cavalry.AI.SetBehaviorWeight<BehaviorProtectFlank>(1.8f) is { } protectFlank)
            {
                protectFlank.FlankSide = side;
            }
            cavalry.AI.SetBehaviorWeight<BehaviorCavalryScreen>(1.4f);
            cavalry.AI.SetBehaviorWeight<BehaviorFlank>(0.6f);
            return;
        }

        cavalry.AI.SetBehaviorWeight<BehaviorFlank>(_phase == BattlePhase.Press ? 1.4f : 1.8f);
        cavalry.AI.SetBehaviorWeight<BehaviorTacticalCharge>(_phase == BattlePhase.Press ? 2.2f : 1.6f);
        if (cavalry.AI.SetBehaviorWeight<BehaviorProtectFlank>(0.4f) is { } lightFlank)
        {
            lightFlank.FlankSide = side;
        }
    }

    private void ApplyHorseArcherPhase()
    {
        if (!Prepare(_rangedCavalry) || Team?.QuerySystem is null)
        {
            return;
        }

        _rangedCavalry.AI.SetBehaviorWeight<BehaviorMountedSkirmish>(1.8f);
        _rangedCavalry.AI.SetBehaviorWeight<BehaviorHorseArcherSkirmish>(2f);
        if (_phase == BattlePhase.Press
            && Team.QuerySystem.RemainingPowerRatio >= 1f)
        {
            _rangedCavalry.AI.SetBehaviorWeight<BehaviorTacticalCharge>(0.8f);
        }
    }

    private void SetInfantryArrangement(bool defensive)
    {
        if (_mainInfantry?.QuerySystem is null)
        {
            return;
        }

        bool useShieldWall = defensive
            && _mainInfantry.QuerySystem.HasShieldUnitRatio >= 0.30f;
        _mainInfantry.SetArrangementOrder(new ArrangementOrder(
            useShieldWall
                ? ArrangementOrder.ArrangementOrderEnum.ShieldWall
                : ArrangementOrder.ArrangementOrderEnum.Line));
    }

    private static bool Prepare([NotNullWhen(true)] Formation? formation)
    {
        if (formation == null
            || formation.AI is null
            || formation.CountOfUnits == 0
            || !formation.IsAIControlled)
        {
            return false;
        }

        formation.AI.ResetBehaviorWeights();
        SetDefaultBehaviorWeights(formation);
        return true;
    }

    private static bool IsValid(Formation? formation, System.Func<Formation, bool> predicate)
    {
        return formation == null
            || (formation.CountOfUnits > 0 && formation.QuerySystem is not null && predicate(formation));
    }
}
