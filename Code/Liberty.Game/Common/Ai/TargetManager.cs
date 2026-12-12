using System.Collections.Generic;

namespace Liberty.Game.Common.Ai;

public class TargetManager : ReadOnlySpaceObject.SubtargetEnumerator
{
    public PilotState? Pilot;
    public int Mode;
    public float Threat;
    public int ForcedTargetCount;
    public uint[] ForcedTargets = new uint[8];
    public Vector CombatPosition;
    public bool Drifting;
    public float DriftTime;
    public AttackWeapons Weapons;

    public class ZoneDensity
    {
        public ZoneDensity()
        {
            Clear();
        }

        public void Clear()
        {
            for (int kind = 0; kind < 3; kind++)
            {
                Levels[kind] = 0;
            }
        }

        public int GetLevel()
        {
            for (int level = 0; level < 3; level++)
            {
                bool fits = true;
                for (int kind = 0; kind < 3; kind++)
                {
                    if (Levels[kind] > s_densityLevels[level][kind])
                    {
                        fits = false;
                    }
                }
                if (fits)
                {
                    return level;
                }
            }
            return 3;
        }

        public int[] Levels = new int[3];

        internal static readonly int[][] s_densityLevels =
        {
            new int[] { 0, 0, 0 },
            new int[] { 1, 0, 0 },
            new int[] { 2, 1, 1 }
        };
    }

    public TargetManager()
    {
    }

    public SpaceObject? GetTarget()
    {
        SpaceObject? target = null;
        Pilot.Ship.Get().GetTarget(ref target);
        return target;
    }

    public void Initialize(PilotState? state)
    {
        if (state == null || state.Ship.Get() == null)
        {
            return;
        }
        Pilot = state;
        Mode = 2;
        ForcedTargetCount = 0;
        Threat = 0.5f;
        CombatPosition = default;
        DriftTime = 0.0f;
        Drifting = false;
    }

    public bool GetZoneDensity(SpaceObject? gameObject, TargetManager.ZoneDensity density)
    {
        Universe.StarSystem? system = Pilot.Database.GetSystem();
        ZoneProperties properties = system.GetZoneProperties(new Geometry.Sphere(gameObject.GetPosition(), 20.0f));
        if ((properties & ZoneProperties.Damage) != 0)
        {
            return false;
        }

        density.Clear();
        if ((properties & ZoneProperties.ObjectDensityLow) != 0)
        {
            density.Levels[0] = 1;
        }
        if ((properties & ZoneProperties.ObjectDensityMedium) != 0)
        {
            density.Levels[0] = 2;
        }
        if ((properties & ZoneProperties.ObjectDensityHigh) != 0)
        {
            density.Levels[0] = 3;
        }
        if ((properties & ZoneProperties.DangerDensityLow) != 0)
        {
            density.Levels[1] = 1;
        }
        if ((properties & ZoneProperties.DangerDensityMedium) != 0)
        {
            density.Levels[1] = 2;
        }
        if ((properties & ZoneProperties.DangerDensityHigh) != 0)
        {
            density.Levels[1] = 3;
        }
        if ((properties & ZoneProperties.Nebula) != 0)
        {
            density.Levels[2] = 1;
        }
        return true;
    }

    public bool InFieldRange(SpaceObject? gameObject, int fieldTargeting)
    {
        TargetManager.ZoneDensity density = new TargetManager.ZoneDensity();
        if (!GetZoneDensity(gameObject, density))
        {
            return false;
        }
        return density.GetLevel() <= fieldTargeting;
    }

    public void Update(float deltaTime)
    {
        if (Drifting)
        {
            DriftTime += deltaTime;
            if (DriftTime > CombatDriftTime)
            {
                DriftTime = 0.0f;
                CombatPosition = default;
                Drifting = false;
            }
        }
    }

    public void ChooseTarget()
    {
        PathfindManager? pathfinder = Pilot.Manager.PathfindManager;

        SpaceObject? leader = Pilot.Formation.GetFormationLeader();
        SpaceObject? leaderTarget = null;
        bool follower = false;
        if (leader != null && leader != Pilot.Ship.Get())
        {
            if (Pilot.Formation.LeaderHoldsFire)
            {
                SetTarget(null, SubObjectIds.None);
                return;
            }
            follower = true;
            leader.GetTarget(ref leaderTarget);
            if (Pilot.Personality.Job.WaitForLeaderTarget && leaderTarget == null)
            {
                return;
            }
        }
        else
        {
            DirectiveInfo? directive = Pilot.Manager.GetCurrentDirective();
            bool holdsFire = directive.Kind == 1 && directive.FireWeapons == 0;
            int behavior = directive.Behavior;
            if (behavior != BehaviorTypes.Delay && behavior != BehaviorTypes.Idle && holdsFire)
            {
                return;
            }
        }

        if (Drifting)
        {
            return;
        }

        Vector position = Pilot.Ship.Get().GetPosition();
        if (Mode == 0 && FastMath.Length(CombatPosition - position) >= Pilot.Personality.Job.CombatDriftDistance)
        {
            ShipAi.IContentCallback? callback = Pilot.Manager.ContentCallback;
            if (callback != null)
            {
                callback.CombatDriftEvent();
            }
            Drifting = true;
            SetMode(2);
            SetTarget(null, SubObjectIds.None);
            return;
        }

        bool fieldCheck = InFieldRange(Pilot.OwnShip.Ship, Pilot.Personality.Job.FieldTargeting);

        float attitudeLimit = Reputation.HostileReputation;
        List<ShipInfo> ships = Pilot.Surroundings.GetShips();
        foreach (ShipInfo ship in ships)
        {
            float myAttitude = 0.0f, theirAttitude = 0.0f;
            ship.GetAttitude(ref myAttitude, ref theirAttitude);
            if (myAttitude <= Reputation.HostileReputation)
            {
                if (myAttitude <= Reputation.MinReputation)
                {
                    if (FastMath.Length(ship.GetTransform().Translation - position) < Pilot.Personality.GetRangeThresholdValue())
                    {
                        attitudeLimit = Reputation.MinReputation;
                    }
                }
            }
        }

        float ratio = Pilot.Personality.GetToughnessRatio(Pilot.Personality.Job.SceneToughnessThreshold);
        Threat = GetThreat();
        if (Threat != 0.0f && Threat > ratio)
        {
            SetMode(1);
            return;
        }

        Vector zoneDirection = default;
        bool anywhere = pathfinder.GetUserZoneDirection(ref zoneDirection) == 0;

        int count = 0;
        ShipInfo?[] candidates = new ShipInfo?[16];
        foreach (ShipInfo ship in ships)
        {
            for (int forcedIndex = 0; forcedIndex < ForcedTargetCount; forcedIndex++)
            {
                if (ship.Ship.GetId() == ForcedTargets[forcedIndex] && count < 16)
                {
                    candidates[count++] = ship;
                }
            }

            if ((ship.GetObjectType() & ObjectType.Solars) != 0)
            {
                float hitPoints = 1.0f;
                ship.Ship.GetStatus(ref hitPoints);
                if (hitPoints == 0.0f)
                {
                    continue;
                }
            }

            if (!Pilot.Personality.Job.AllowPlayerTargeting && ship.IsPlayer())
            {
                continue;
            }
            if (!(ship.GetMyAttitude() <= attitudeLimit))
            {
                continue;
            }
            if (!(FastMath.Length(ship.Ship.GetTransform().Translation - position) < Pilot.Personality.GetRangeThresholdValue()))
            {
                continue;
            }
            if (leader != null && leader != Pilot.Ship.Get())
            {
                Vector fromLeader = ship.Ship.GetTransform().Translation - leader.GetPosition();
                if (FastMath.Length(fromLeader) > Pilot.Personality.Job.MaximumLeaderTargetDistance)
                {
                    continue;
                }
            }
            if (fieldCheck && !InFieldRange(ship.Ship, Pilot.Personality.Job.FieldTargeting))
            {
                continue;
            }
            if (anywhere || pathfinder.InUserZone(ship.GetCenter()))
            {
                if (count < 16)
                {
                    candidates[count++] = ship;
                }
            }
        }

        AttackWeapons attackWeapons = AttackWeapons.All;
        if (count > 0)
        {
            ShipInfo? chosen = PickTarget(candidates, count, GetTarget(), ref attackWeapons);
            if (chosen != null)
            {
                Weapons = attackWeapons;
                SetTarget(chosen.Ship, SubObjectIds.None);
                SetMode(0);

                if (Pilot.Personality.Job.ForceAttackFormation)
                {
                    if (follower)
                    {
                        if (leaderTarget != GetTarget())
                        {
                            SetTarget(leaderTarget, SubObjectIds.None);
                        }
                    }
                    else
                    {
                        SpaceObject?[] followers = new SpaceObject?[32];
                        Ship? self = Ship.Cast(Pilot.Ship.Get().GetCommonObject());
                        uint followerCount = (uint)self.GetFormationFollowers(followers, 32);
                        for (uint followerIndex = 0; followerIndex < followerCount; followerIndex++)
                        {
                            if (followers[followerIndex] != null && !followers[followerIndex].IsPlayer())
                            {
                                followers[followerIndex].SetTarget(chosen.Ship, SubObjectIds.None, -1);
                            }
                        }
                    }
                }
                return;
            }
        }

        SetTarget(null, SubObjectIds.None);
        SetMode(2);
    }

    public void SetMode(int newMode)
    {
        if (Mode == newMode)
        {
            return;
        }

        Mode = newMode;
        ShipAi.IContentCallback? callback = Pilot.Manager.ContentCallback;
        switch (newMode)
        {
            case 0:
                if (callback != null)
                {
                    uint targetId = 0;
                    SpaceObject? target = GetTarget();
                    if (target != null)
                    {
                        targetId = target.GetId();
                    }
                    callback.CombatStateNotification((ShipAi.IContentCallback.CombatState)0, Pilot.Ship.Get().GetId(),
                        targetId);
                }
                CombatPosition = Pilot.OwnShip.GetTransform().Translation;
                break;

            case 1:
                if (callback != null)
                {
                    callback.CombatStateNotification((ShipAi.IContentCallback.CombatState)2, Pilot.Ship.Get().GetId(), 0);
                }
                break;

            case 2:
                if (callback != null)
                {
                    callback.CombatStateNotification((ShipAi.IContentCallback.CombatState)4, Pilot.Ship.Get().GetId(), 0);
                }
                break;
        }
    }

    public float GetThreat()
    {
        float hostile = 0.0f;
        float friendly = (float)Pilot.Ship.Get().GetToughness();

        foreach (ShipInfo ship in Pilot.Surroundings.GetShips())
        {
            if ((ship.GetObjectType() & (ObjectType.Ships | ObjectType.Satellite | ObjectType.Station | ObjectType.MissionSatellite)) != 0)
            {
                if (ship.GetTheirAttitude() <= Reputation.HostileReputation ||
                    ship.GetMyAttitude() <= Reputation.HostileReputation)
                {
                    hostile += (float)ship.Ship.GetToughness();
                }
                else if (ship.GetTheirAttitude() >= Reputation.FriendlyReputation)
                {
                    friendly += (float)ship.Ship.GetToughness();
                }
            }
        }

        float total = friendly + hostile;
        if (total > 0.01f)
        {
            return hostile / total;
        }
        return 0.0f;
    }

    public bool InAttackOrder(ShipInfo? ship)
    {
        int orders = CountAttackOrders(Pilot.Personality);
        for (int orderIndex = 0; orderIndex < orders; orderIndex++)
        {
            if ((ship.GetObjectType() & s_attackTypeMasks[Pilot.Personality.Job.AttackOrders[orderIndex].Type]) != 0)
            {
                return true;
            }
        }
        return false;
    }

    public void SetPlayerEnemyClamp(int minimum, int maximum)
    {
        s_playerEnemyClampMinimum = minimum;
        s_playerEnemyClampMaximum = maximum;
    }

    public ShipInfo? PickTarget(global::System.Span<ShipInfo?> candidates, int count, SpaceObject? current, ref AttackWeapons targetWeapons)
    {
        int matchCount = 0;
        targetWeapons = AttackWeapons.All;

        int orders = CountAttackOrders(Pilot.Personality);
        ShipInfo?[] matches = new ShipInfo?[16];
        for (int orderIndex = 0; orderIndex < orders && matchCount == 0; orderIndex++)
        {
            ref readonly ShipAi.Personality.JobSettings.AttackOrder order = ref Pilot.Personality.Job.AttackOrders[orderIndex];
            ObjectType types = s_attackTypeMasks[order.Type];
            for (int candidateIndex = 0; candidateIndex < count; candidateIndex++)
            {
                ShipInfo? candidate = candidates[candidateIndex];
                bool match = (candidate.GetObjectType() & types) != 0;
                if (candidate.Ship.IsPlayer())
                {
                    match = (types & (ObjectType.Fighter | ObjectType.Freighter)) != 0;
                }
                if (match && FastMath.Length(candidate.GetCenter() - Pilot.Ship.Get().GetPosition()) <= order.Distance)
                {
                    matches[matchCount++] = candidate;
                    targetWeapons = order.Weapons;
                }
            }
        }

        int pick = -1;
        for (int matchIndex = 0; matchIndex < matchCount; matchIndex++)
        {
            if (!matches[matchIndex].IsPlayer())
            {
                continue;
            }
            Ship? ship = Ship.Cast(matches[matchIndex].Ship.GetCommonObject());
            if (ship == null)
            {
                continue;
            }
            int attackers = ship.GetTargetedEnemyCount();
            if (attackers > s_playerEnemyClampMaximum)
            {
                if (matchCount > 1)
                {
                    global::System.Array.Copy(matches, matchIndex + 1, matches, matchIndex, matchCount - (matchIndex + 1));
                    matchCount--;
                    matchIndex--;
                    continue;
                }
            }
            if (attackers < s_playerEnemyClampMinimum)
            {
                pick = matchIndex;
                break;
            }
        }

        if (matchCount > 0)
        {
            int chosenIndex = GameRandom.Next(matchCount);
            if (pick != -1)
            {
                chosenIndex = pick;
            }
            else if (current != null)
            {
                for (int matchIndex = 0; matchIndex < matchCount; matchIndex++)
                {
                    if (matches[matchIndex].Ship == current)
                    {
                        chosenIndex = matchIndex;
                        break;
                    }
                }
            }
            return matches[chosenIndex];
        }
        return null;
    }

    public void SetTarget(SpaceObject? target, ushort subtargetId)
    {
        SpaceObject? current = GetTarget();
        if (current != target)
        {
            if (current == null || target == null || current.GetId() != target.GetId())
            {
                Pilot.Ship.Get().SetTarget(target, subtargetId, -1);
            }
            return;
        }
    }

    public ShipAi.ScanResponse GetScanResponse()
    {
        Pilot.Surroundings.Invalidate();
        if (GetThreat() >= Pilot.Personality.GetToughnessRatio(Pilot.Personality.Job.LootFleeThreshold))
        {
            return (ShipAi.ScanResponse)0;
        }
        return (ShipAi.ScanResponse)1;
    }

    public bool SubmitForcedTarget(uint target)
    {
        if (ForcedTargetCount >= 8)
        {
            return false;
        }
        for (int forcedIndex = 0; forcedIndex < ForcedTargetCount; forcedIndex++)
        {
            if (ForcedTargets[forcedIndex] == target)
            {
                return false;
            }
        }
        ForcedTargets[ForcedTargetCount++] = target;
        return true;
    }

    internal const float CombatDriftTime = 10.0f;

    internal static readonly ObjectType[] s_attackTypeMasks =
    {
        ObjectType.Fighter, ObjectType.Freighter, ObjectType.Transport, ObjectType.Gunboat, ObjectType.Cruiser, ObjectType.Capital, ObjectType.TradelaneRing, ObjectType.JumpGate, ObjectType.WeaponsPlatform, ObjectType.DestroyableDepot,
        (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun | ObjectType.BlackHole | ObjectType.Satellite | ObjectType.DockingRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.NonTargetable | ObjectType.MissionSatellite), ObjectType.All, ObjectType.None
    };

    internal const int AttackOrderEnd = 12;

    internal static int s_playerEnemyClampMinimum = 2;

    internal static int s_playerEnemyClampMaximum = 2;

    internal static int CountAttackOrders(ShipAi.Personality personality)
    {
        int orders = 0;
        while (personality.Job.AttackOrders[orders].Type != TargetManager.AttackOrderEnd)
        {
            orders++;
        }
        return orders;
    }
}
