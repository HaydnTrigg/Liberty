using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public class Formation
{
    public const int MaxFollowers = 32;

    public const int ListedFollowers = 16;

    public void Reset()
    {
        InLane = false;
        LeaderGone = false;
        LeaderDocking = false;
        Exiting = false;
        LeaderHoldsFire = false;
        LaneInstant = false;
        ForceAttack = false;
        BreakingApart = false;
        LeaderDying = false;
    }

    public float ForceAttackCycleTime;
    public float ExitTime;
    public readonly PilotState Pilot;
    public Watcher<SpaceObject> Leader = new();
    public Watcher<SpaceObject> FollowLeader = new();
    public SpaceObject?[] Followers = new SpaceObject?[MaxFollowers];
    public float FreeTurnAngle;
    public float SlowTurnAngle;
    public ObjectId LaneRing;
    public ObjectId LaneNextRing;
    public bool InLane;
    public bool LeaderGone;
    public bool LeaderDocking;
    public bool Exiting;
    public bool LeaderHoldsFire;
    public bool LaneInstant;
    public bool ForceAttack;
    public bool BreakingApart;
    public bool LeaderDying;
    public bool LeftFormation;

    protected virtual void Destruct()
    {
        FollowLeader.Delete();
        Leader.Delete();
    }

    public void Delete() => Destruct();

    public Formation(PilotState pilot)
    {
        Pilot = pilot;
        FreeTurnAngle = 0.1f;
        SlowTurnAngle = 0.2f;
        Exiting = false;
        ExitTime = 0.0f;
        ForceAttackCycleTime = 0.0f;
        InLane = false;
        LeaderGone = false;
        LaneInstant = false;
        Leader.Set(null);
        FollowLeader.Set(null);
        LeaderDocking = false;
        LaneRing = ObjectId.None;
        LaneNextRing = ObjectId.None;
        LeaderHoldsFire = false;
        ForceAttack = false;
        LeaderDying = false;
        BreakingApart = false;
        LeftFormation = false;
    }

    public void UpdatePersonality()
    {
        ForceAttack = Pilot.Personality.Job.ForceAttackFormation;
    }

    public void ObjectDestroyed(ObjectId id)
    {
        if (Leader.Get() is SpaceObject leader && leader.GetId() == id)
        {
            Leader.Set(null);
        }
        if (FollowLeader.Get() is SpaceObject followLeader && followLeader.GetId() == id)
        {
            FollowLeader.Set(null);
        }
    }

    public void Update(float deltaTime)
    {
        if (InLane && !LeaderDying)
        {
            if ((FollowLeader.Get() != null ? FollowLeader.Get() : Leader.Get()) is SpaceObject leader)
            {
                bool lane = false;
                leader.IsUsingTradelane(ref lane);
                if (!lane)
                {
                    InLane = false;
                }
            }
        }

        ShipAi.Personality personality = Pilot.Personality;
        if (ForceAttack)
        {
            ForceAttackCycleTime += deltaTime;
            if (ForceAttackCycleTime > personality.Formation.ForceAttackFormationUnactiveTime + personality.Formation.ForceAttackFormationActiveTime)
            {
                ForceAttackCycleTime = 0.0f;
            }
        }
        if (ForceAttack && GetLeader() != null)
        {
            Exiting = false;
        }

        Surroundings surroundings = Pilot.Surroundings;
        if (surroundings.BreakFormation.Active && ForceAttack && GetLeader() != null)
        {
            Exiting = true;
        }
        if (surroundings.IsMissileBreakFormationTime() && ForceAttack && GetLeader() != null)
        {
            Exiting = true;
        }

        if (surroundings.BreakApartFormation.Active)
        {
            if (!BreakingApart)
            {
                BreakingApart = true;
                BreakFormation(personality.Formation.BreakFormationDamageTriggerTime);
            }
        }
        else if (surroundings.IsMissileBreakApartFormationTime())
        {
            if (!BreakingApart)
            {
                BreakingApart = true;
                BreakFormation(personality.Formation.BreakApartFormationMissileReactionTime);
            }
        }
        else
        {
            BreakingApart = false;
        }

        if (Exiting)
        {
            ExitTime += deltaTime;
        }
        else
        {
            ExitTime = 0.0f;
        }
    }

    public bool GetSpeedLimit(SpeedLimit limit)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }

        bool cruise = false;
        Pilot.RequiredShip.IsCruiseActive(ref cruise);
        MotionEstimate.ThrustEquipType thrust = cruise ? MotionEstimate.ThrustEquipType.Cruise : MotionEstimate.ThrustEquipType.Normal;
        float speed = TurnHelper.GetSpeed(Pilot.Ship.Get(), 1.0f, thrust);
        float turnSpeed = float.MaxValue;
        limit.Speed = speed;
        limit.Throttle = 1.0f;
        limit.FollowersInPlace = true;

        uint count = (uint)Pilot.RequiredShip.RequireCommonObject<Ship>().GetFormationFollowers(Followers, MaxFollowers);
        if (count == 0)
        {
            return false;
        }

        ref readonly Matrix3 orientation = ref Pilot.OwnShip.GetOrientation();
        Vector forward = TurnHelper.GetHeading(Pilot.Ship.Get());
        float largestLag = -10000.0f;
        float smallestAlignment = 1.0f;
        for (uint followerIndex = 0; followerIndex < count; followerIndex++)
        {
            SpaceObject? follower = Followers[followerIndex];
            if (follower == null)
            {
                continue;
            }

            float followerSpeed = follower.GetSpeed(1.0f, thrust);
            speed = followerSpeed < speed ? followerSpeed : speed;
            float followerTurnSpeed = follower.GetAngularSpeedXY(1.0f, 0.0f);
            turnSpeed = followerTurnSpeed < turnSpeed ? followerTurnSpeed : turnSpeed;

            Vector offset = default;
            follower.GetFormationOffset(ref offset);
            Vector place = orientation * offset + Pilot.OwnShip.GetCenter();
            Vector toPlace = place - TurnHelper.GetCenter(follower);
            Vector leaderHeading = -Pilot.OwnShip.GetOrientation().GetK();
            float cosine = TurnHelper.ClampedDot(TurnHelper.Normalized(toPlace), leaderHeading);
            float lag = cosine * toPlace.Magnitude();
            largestLag = largestLag < lag ? lag : largestLag;
            float followerAligned = TurnHelper.ClampedDot(forward, TurnHelper.GetHeading(follower));
            smallestAlignment = followerAligned < smallestAlignment ? followerAligned : smallestAlignment;
        }

        if (largestLag > -20.0f)
        {
            float fullSlowdownLag = !cruise ? 300.0f : 1000.0f;
            float slowdown = largestLag / fullSlowdownLag;
            if (largestLag < 20.0f)
            {
                slowdown = slowdown * slowdown;
                if (slowdown < 0.01f)
                {
                    slowdown = 0.0f;
                }
            }
            float slowed = speed - slowdown * speed;
            float halfSpeed = speed * 0.5f;
            float limitedSpeed = slowed < halfSpeed ? halfSpeed : slowed;
            limit.Speed = limitedSpeed;
            limit.Throttle = TurnHelper.GetProjectedThrottle(Pilot.Ship.Get(), limitedSpeed, thrust);

            float angle = global::System.MathF.Acos(smallestAlignment);
            float turnLimit;
            if (angle < FreeTurnAngle)
            {
                turnLimit = float.MaxValue;
            }
            else if (angle < SlowTurnAngle)
            {
                float scaled = turnSpeed / SlowTurnAngle * (SlowTurnAngle - angle);
                float halfTurn = turnSpeed * 0.5f;
                turnLimit = scaled < halfTurn ? halfTurn : scaled;
            }
            else
            {
                turnLimit = turnSpeed * 0.2f;
            }
            turnLimit = turnSpeed < turnLimit ? turnSpeed : turnLimit;
            limit.TurnSpeed = turnLimit;
        }
        else
        {
            limit.Speed = TurnHelper.GetSpeed(Pilot.Ship.Get(), 1.0f, thrust);
            limit.Throttle = 1.0f;
            limit.TurnSpeed = TurnHelper.GetTurnSpeed(Pilot.Ship.Get(), 1.0f, 1.0f);
        }

        if (!cruise)
        {
            limit.FollowersInPlace = largestLag < 20.0f && smallestAlignment > 0.995f;
        }
        return true;
    }

    public bool IsFollower(ObjectId id)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }
        uint count = (uint)Pilot.RequiredShip.GetFormationFollowers(Followers, MaxFollowers);
        for (uint followerIndex = 0; followerIndex < count; followerIndex++)
        {
            if (Followers[followerIndex] is SpaceObject follower && follower.GetId() == id)
            {
                return true;
            }
        }
        return false;
    }

    public void SetFormationInfo(bool newInLane, ObjectId newRing, ObjectId newNextRing, bool newInstant)
    {
        InLane = newInLane;
        LaneRing = newRing;
        LaneNextRing = newNextRing;
        LaneInstant = newInstant;
    }

    public void GetFormationInfo(FormationInfo formationInfo)
    {
        formationInfo.Ring = LaneRing;
        formationInfo.NextRing = LaneNextRing;
        formationInfo.InLane = InLane;
        formationInfo.Instant = LaneInstant;
    }

    public void SetLeaderDying()
    {
        LeaderDying = true;
    }

    public void UpdateLeader()
    {
        SpaceObject? leader = null;
        if (Pilot.Ship.Get() != null)
        {
            Pilot.RequiredShip.GetFormationLeader(ref leader);
        }
        if (leader != null && leader.GetId() != Pilot.OwnShip.GetId() && !leader.IsDying())
        {
            SetLeader(leader);

            LeaderHoldsFire = false;
            if (leader.RequireCommonObject<EquippedObject>().GetBehaviorInterface() is BehaviorManager manager)
            {
                DirectiveInfo directive = manager.GetCurrentDirective();
                LeaderHoldsFire = directive.Kind == DirectiveInfoKind.Behavior && directive.FireWeapons == ShipAi.DirectivePriority.HoldFire;
            }
        }
        else
        {
            if ((leader != null && leader.IsDying()) || (!LeftFormation && !LeaderDying && Leader.Get() != null && !LeaderGone))
            {
                Pilot.RequiredShip.RequestDockCancel(DockCancelReason.FormationLost);
            }
            SetLeader(null);
        }
        LeftFormation = false;
    }

    public void SetLeader(SpaceObject? leader)
    {
        if (leader != null)
        {
            if (leader.GetId() == Pilot.OwnShip.GetId())
            {
                return;
            }
            if (Leader.Get() is SpaceObject oldLeader && oldLeader.GetId() != leader.GetId())
            {
                LeaderDying = false;
            }
            if (Leader.Get() is not SpaceObject currentLeader || leader.GetId() != currentLeader.GetId())
            {
                Reset();
            }
        }
        else
        {
            LeaderDying = false;
        }
        Leader.Set(leader);
    }

    public void SetFollowLeader(SpaceObject? leader)
    {
        if (leader != null && leader.GetId() == Pilot.OwnShip.GetId())
        {
            FollowLeader.Set(null);
        }
        else
        {
            if (leader != null)
            {
                if (FollowLeader.Get() is SpaceObject oldLeader && oldLeader.GetId() != leader.GetId())
                {
                    LeaderDying = false;
                }
                if (FollowLeader.Get() is not SpaceObject currentLeader || leader.GetId() != currentLeader.GetId())
                {
                    Reset();
                }
            }
            else
            {
                LeaderDying = false;
            }
            FollowLeader.Set(leader);
        }
        Pilot.RequiredShip.SetFollowLeader(FollowLeader.Get());
    }

    public SpaceObject? GetLeader()
    {
        return LeaderDying ? null : Leader.Get();
    }

    public SpaceObject? GetFollowLeader()
    {
        return LeaderDying ? null : FollowLeader.Get();
    }

    public SpaceObject? GetFormationLeader()
    {
        if (LeaderDying)
        {
            return null;
        }
        return FollowLeader.Get() != null ? FollowLeader.Get() : Leader.Get();
    }

    public bool IsFollowing()
    {
        if (Pilot.OwnShip.IsPlayer() || !Pilot.Personality.Job.ForceAttackFormation)
        {
            return false;
        }
        SpaceObject? leader = GetLeader();
        if (leader == null)
        {
            return false;
        }
        if (Exiting || !ForceAttack)
        {
            return Pilot.Manager.CurrentBehavior == BehaviorType.Formation && Exiting &&
                ExitTime < Pilot.Personality.Formation.FormationExitMaxTime;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(leader);
        return (manager == null || manager.CurrentBehavior != BehaviorType.Face) &&
            ForceAttackCycleTime <= Pilot.Personality.Formation.ForceAttackFormationActiveTime;
    }

    public bool IsExiting()
    {
        return !Pilot.OwnShip.IsPlayer() && Exiting && ExitTime < Pilot.Personality.Formation.FormationExitMaxTime;
    }

    public void SetForceAttack(bool forceAttack)
    {
        ForceAttack = forceAttack;
    }

    public void BreakFormation(float time)
    {
        SpaceObject? leader = null;
        Pilot.RequiredShip.GetFormationLeader(ref leader);
        if (leader != null)
        {
            Pilot.Manager.NotifyFollowers(leader, FollowerOrder.EndForceAttack, 0.0f);
            if (time > 0.0f)
            {
                Pilot.Manager.NotifyFollowers(leader, FollowerOrder.ForceAttack, time);
            }
        }
    }

    public void Regroup()
    {
        SpaceObject? leader = null;
        Pilot.RequiredShip.GetFormationLeader(ref leader);
        if (leader != null)
        {
            Pilot.Manager.NotifyFollowers(leader, FollowerOrder.ForceAttack, 0.0f);
        }
    }

    public void Leave()
    {
        LeftFormation = true;
        ObjectId id = Pilot.OwnShip.GetId();
        Pilot.RequiredShip.RequestCancel(ShipRequest.Formation, id);
    }
}
