using Bannerlord.PartyAI.CampaignBehaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.PartyAI.MissionBehaviors;

internal sealed class SiegeArtilleryAvoidanceBehavior : MissionLogic
{
    private const float ScanInterval = 0.1f;
    private const float Gravity = 9.81f;
    private const float MaximumReactionTime = 2.6f;
    private const float EvasionDuration = 2.2f;
    private const float RaycastStepTime = 0.15f;

    private readonly PartyAIClanPartySettingsManager? _settings;
    private readonly Dictionary<Agent, float> _evadingAgents = new();
    private readonly Dictionary<int, TrackedMissile> _processedMissiles = new();
    private readonly List<Agent> _expiredAgents = new();
    private float _nextScanTime;

    internal SiegeArtilleryAvoidanceBehavior(PartyAIClanPartySettingsManager? settings)
    {
        _settings = settings;
    }

    public override void OnMissionTick(float dt)
    {
        if (Mission is null)
        {
            return;
        }

        if (!AvoidSiegeArtillery
            || !Mission.IsSiegeBattle
            || Mission.Mode != TaleWorlds.Core.MissionMode.Battle
            || !Mission.IsDeploymentFinished)
        {
            if (_evadingAgents.Count != 0 || _processedMissiles.Count != 0)
                ReleaseAllAgents();
            return;
        }

        ReleaseExpiredAgents();
        if (Mission.CurrentTime < _nextScanTime)
        {
            return;
        }

        _nextScanTime = Mission.CurrentTime + ScanInterval;

        Team? playerTeam = Mission.PlayerTeam;
        var missiles = Mission.MissilesList;
        if (playerTeam is null || missiles is null)
        {
            _processedMissiles.Clear();
            return;
        }

        HashSet<int> activeMissileIndices = new();
        foreach (Mission.Missile missile in missiles)
        {
            if (missile is not null)
            {
                activeMissileIndices.Add(missile.Index);
            }
        }

        PruneInactiveMissiles(activeMissileIndices);

        foreach (Mission.Missile missile in missiles)
        {
            if (missile is null)
            {
                continue;
            }

            Vec3 position = missile.GetPosition();
            Vec3 velocity = missile.GetVelocity();
            if (!position.IsValid || !velocity.IsValid)
            {
                continue;
            }

            if (IsAlreadyProcessedMissile(missile.Index, position, velocity))
            {
                continue;
            }

            if (!TryGetDangerRadius(missile, playerTeam, out float dangerRadius)
                || !TryPredictImpact(position, velocity, out Vec3 impact, out float timeToImpact)
                || timeToImpact < 0.12f
                || timeToImpact > MaximumReactionTime)
            {
                continue;
            }

            _processedMissiles[missile.Index] = new TrackedMissile(position, velocity.NormalizedCopy());
            EvadeAgents(playerTeam, velocity, impact, dangerRadius);
        }
    }

    public override void OnRemoveBehavior()
    {
        ReleaseAllAgents();
        base.OnRemoveBehavior();
    }

    protected override void OnEndMission()
    {
        ReleaseAllAgents();
        base.OnEndMission();
    }

    private void EvadeAgents(
        Team playerTeam,
        Vec3 missileVelocity,
        Vec3 impact,
        float dangerRadius)
    {
        if (playerTeam.TeamAgents is null)
        {
            return;
        }

        float dangerRadiusSquared = dangerRadius * dangerRadius;
        float maxElevationDelta = dangerRadius * 0.75f;
        Vec2 impactPosition = impact.AsVec2;
        Vec2 missileDirection = missileVelocity.AsVec2;

        foreach (Agent agent in playerTeam.TeamAgents)
        {
            if (!CanEvade(agent)
                || MathF.Abs(agent.Position.z - impact.z) > maxElevationDelta
                || agent.Position.AsVec2.DistanceSquared(impactPosition) > dangerRadiusSquared)
            {
                continue;
            }

            Vec2 away = agent.Position.AsVec2 - impactPosition;
            if (away.LengthSquared < 0.25f)
            {
                away = new Vec2(-missileDirection.y, missileDirection.x);
            }
            if (away.LengthSquared < 0.25f)
            {
                away = Vec2.Side;
            }

            away.Normalize();
            Vec2 target = impactPosition + away * (dangerRadius + 3f);
            if (!Mission.IsPositionInsideBoundaries(target))
            {
                target = Mission.GetClosestBoundaryPosition(target);
            }

            if (!agent.CanMoveDirectlyToPosition(in target))
            {
                target = agent.FindLongestDirectMoveToPosition(
                    target,
                    checkBoundaries: true,
                    checkFriendlyAgents: false,
                    out _);
            }

            if (target.DistanceSquared(agent.Position.AsVec2) < 2.25f)
            {
                continue;
            }

            WorldPosition safePosition = agent.GetWorldPosition();
            safePosition.SetVec2(target);
            agent.SetScriptedPosition(
                ref safePosition,
                addHumanLikeDelay: false,
                Agent.AIScriptedFrameFlags.GoToPosition
                    | Agent.AIScriptedFrameFlags.NeverSlowDown
                    | Agent.AIScriptedFrameFlags.NoAttack);
            _evadingAgents[agent] = Mission.CurrentTime + EvasionDuration;
        }
    }

    private bool CanEvade(Agent? agent)
    {
        if (agent is null
            || !agent.IsActive()
            || agent == Mission.MainAgent
            || agent.IsPlayerControlled || !agent.IsAIControlled
            || (!_evadingAgents.ContainsKey(agent) && !agent.CanBeAssignedForScriptedMovement())
            || agent.IsMount
            || agent.IsUsingGameObject
            || agent.IsDetachedFromFormation
            || agent.Formation is null
            || !agent.Formation.IsAIControlled)
        {
            return false;
        }

        Agent? enemy = agent.ImmediateEnemy;
        return enemy is null
            || enemy.Position.DistanceSquared(agent.Position) > 36f;
    }

    private static bool TryGetDangerRadius(
        Mission.Missile missile,
        Team playerTeam,
        out float dangerRadius)
    {
        dangerRadius = 0f;
        Agent? shooter = missile.ShooterAgent;
        if (shooter?.Team is not null && !shooter.Team.IsEnemyOf(playerTeam))
        {
            return false;
        }

        RangedSiegeWeapon? siegeWeapon = missile.MissionObjectToIgnore as RangedSiegeWeapon;
        if (siegeWeapon is not null && siegeWeapon.Side == playerTeam.Side)
        {
            return false;
        }

        string itemId = missile.Weapon.Item?.StringId?.ToLowerInvariant() ?? string.Empty;
        bool isHeavyWeapon = siegeWeapon is Mangonel
            || siegeWeapon is Trebuchet
            || siegeWeapon?.GetType().Name.IndexOf("mangonel", StringComparison.OrdinalIgnoreCase) >= 0
            || siegeWeapon?.GetType().Name.IndexOf("trebuchet", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isAreaProjectile = itemId.Contains("pot")
            || itemId.Contains("grapeshot")
            || itemId.Contains("boulder")
            || itemId.Contains("mangonel")
            || itemId.Contains("trebuchet");

        if (!isHeavyWeapon && !isAreaProjectile)
        {
            return false;
        }

        dangerRadius = itemId.Contains("grapeshot") ? 7f : 10f;
        return true;
    }

    private bool TryPredictImpact(
        Vec3 position,
        Vec3 velocity,
        out Vec3 impact,
        out float timeToImpact)
    {
        impact = position;
        timeToImpact = 0f;

        Scene? scene = Mission?.Scene;
        if (scene is null)
        {
            return false;
        }

        // First trace ballistic segments against scene geometry (walls, towers, battlements, terrain).
        Vec3 prevPos = position;
        float maxHorizon = MaximumReactionTime + 0.5f;
        for (float t = RaycastStepTime; t <= maxHorizon; t += RaycastStepTime)
        {
            Vec3 nextPos = new(
                position.x + velocity.x * t,
                position.y + velocity.y * t,
                position.z + velocity.z * t - 0.5f * Gravity * t * t);

            if (scene.RayCastForClosestEntityOrTerrain(
                prevPos,
                nextPos,
                out float collisionDistance,
                out Vec3 closestPoint,
                0.1f,
                BodyFlags.CommonCollisionExcludeFlagsForMissile))
            {
                float segmentLength = prevPos.Distance(nextPos);
                float fraction = segmentLength > 0.001f
                    ? MBMath.ClampFloat(collisionDistance / segmentLength, 0f, 1f)
                    : 0f;
                timeToImpact = (t - RaycastStepTime) + fraction * RaycastStepTime;
                impact = closestPoint;
                return true;
            }

            prevPos = nextPos;
        }

        // Fallback to analytical terrain intersection if raycast did not hit within the horizon.
        float groundHeight = scene.GetGroundHeightAtPosition(position, BodyFlags.None);
        for (int iteration = 0; iteration < 2; iteration++)
        {
            float height = MathF.Max(0f, position.z - groundHeight);
            float discriminant = velocity.z * velocity.z + 2f * Gravity * height;
            if (discriminant < 0f)
            {
                return false;
            }

            timeToImpact = (velocity.z + MathF.Sqrt(discriminant)) / Gravity;
            if (timeToImpact <= 0f || timeToImpact > 6f)
            {
                return false;
            }

            impact = new Vec3(
                position.x + velocity.x * timeToImpact,
                position.y + velocity.y * timeToImpact,
                groundHeight);
            groundHeight = scene.GetGroundHeightAtPosition(impact, BodyFlags.None);
        }

        impact.z = groundHeight;
        return true;
    }

    private bool IsAlreadyProcessedMissile(int index, Vec3 position, Vec3 velocity)
    {
        if (!_processedMissiles.TryGetValue(index, out TrackedMissile tracked))
        {
            return false;
        }

        // Detect recycled missile index within the same scan window via abrupt position or direction jump.
        Vec3 direction = velocity.NormalizedCopy();
        bool sameMissile = position.DistanceSquared(tracked.LastPosition) <= 400f
            && Vec3.DotProduct(direction, tracked.Direction) >= 0.5f;
        if (sameMissile)
        {
            _processedMissiles[index] = new TrackedMissile(position, direction);
            return true;
        }

        _processedMissiles.Remove(index);
        return false;
    }

    private void PruneInactiveMissiles(HashSet<int> activeIndices)
    {
        foreach (int index in _processedMissiles.Keys.Where(id => !activeIndices.Contains(id)).ToList())
        {
            _processedMissiles.Remove(index);
        }
    }

    private void ReleaseExpiredAgents()
    {
        if (_evadingAgents.Count == 0)
            return;

        foreach (var pair in _evadingAgents)
        {
            if (pair.Value <= Mission.CurrentTime || !pair.Key.IsActive()
                || pair.Key.Formation?.IsAIControlled != true || pair.Key.IsPlayerControlled)
                _expiredAgents.Add(pair.Key);
        }

        foreach (Agent agent in _expiredAgents)
        {
            ReleaseAgent(agent);
            _evadingAgents.Remove(agent);
        }
        _expiredAgents.Clear();
    }

    private static void ReleaseAgent(Agent agent)
    {
        if (!agent.IsActive())
            return;
        agent.DisableScriptedMovement();
        if (agent.IsAIControlled)
            agent.ForceAiBehaviorSelection();
    }

    private void ReleaseAllAgents()
    {
        foreach (Agent agent in _evadingAgents.Keys)
            ReleaseAgent(agent);

        _evadingAgents.Clear();
        _processedMissiles.Clear();
    }

    private bool AvoidSiegeArtillery => _settings?.AvoidSiegeArtillery ?? true;

    private readonly record struct TrackedMissile(Vec3 LastPosition, Vec3 Direction);
}
