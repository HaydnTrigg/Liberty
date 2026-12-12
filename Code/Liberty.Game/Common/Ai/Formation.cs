namespace Liberty.Game.Common.Ai;

public class Formation
{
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
    public PilotState? Pilot;
    public Watcher<SpaceObject> Leader = new();
    public Watcher<SpaceObject> FollowLeader = new();
    public SpaceObject?[] Followers = new SpaceObject?[32];
    public float FreeTurnAngle;
    public float SlowTurnAngle;
    public int LaneRing;
    public int LaneNextRing;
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

    public Formation()
    {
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
        LaneRing = 0;
        LaneNextRing = 0;
        LeaderHoldsFire = false;
        ForceAttack = false;
        LeaderDying = false;
        BreakingApart = false;
        LeftFormation = false;
    }

    public void Initialize(PilotState? pilot)
    {
        if (pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
    }

    public void UpdatePersonality()
    {
        if (Pilot != null)
        {
            ForceAttack = Pilot.Personality.Job.ForceAttackFormation;
        }
    }

    public void ObjectDestroyed(uint id)
    {
        if (Leader.Get() != null && Leader.Get().GetId() == id)
        {
            Leader.Set(null);
        }
        if (FollowLeader.Get() != null && FollowLeader.Get().GetId() == id)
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
        Pilot.Ship.Get().IsCruiseActive(ref cruise);
        int thrust = cruise ? (int)MotionEstimate.ThrustEquipType.Cruise : (int)MotionEstimate.ThrustEquipType.Normal;
        float speed = TurnHelper.GetSpeed(Pilot.Ship.Get(), 1.0f, thrust);
        float turnSpeed = float.MaxValue;
        limit.Speed = speed;
        limit.Throttle = 1.0f;
        limit.FollowersInPlace = true;

        uint count = (uint)Ship.Cast(Pilot.Ship.Get().GetCommonObject()).GetFormationFollowers(Followers, 32);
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

            float followerSpeed = follower.GetSpeed(1.0f, (MotionEstimate.ThrustEquipType)thrust);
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

    public bool IsFollower(uint id)
    {
        if (Pilot.Ship.Get() == null)
        {
            return false;
        }
        uint count = (uint)Pilot.Ship.Get().GetFormationFollowers(Followers, 32);
        for (uint followerIndex = 0; followerIndex < count; followerIndex++)
        {
            if (Followers[followerIndex] != null && Followers[followerIndex].GetId() == id)
            {
                return true;
            }
        }
        return false;
    }

    public void SetFormationInfo(bool newInLane, int newRing, int newNextRing, bool newInstant)
    {
        InLane = newInLane;
        LaneRing = newRing;
        LaneNextRing = newNextRing;
        LaneInstant = newInstant;
    }

    public void GetFormationInfo(FormationInfo formationInfo)
    {
        formationInfo.Ring = (uint)LaneRing;
        formationInfo.NextRing = (uint)LaneNextRing;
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
        if (Pilot != null && Pilot.Ship.Get() != null)
        {
            Pilot.Ship.Get().GetFormationLeader(ref leader);
        }
        if (leader != null && leader.GetId() != Pilot.OwnShip.GetId() && !leader.IsDying())
        {
            SetLeader(leader);

            LeaderHoldsFire = false;
            if (EquippedObject.Cast(leader.GetCommonObject()).GetBehaviorInterface() is BehaviorManager manager)
            {
                DirectiveInfo? directive = manager.GetCurrentDirective();
                LeaderHoldsFire = directive.Kind == 1 && directive.FireWeapons == 0;
            }
        }
        else
        {
            if ((leader != null && leader.IsDying()) || (!LeftFormation && !LeaderDying && Leader.Get() != null && !LeaderGone))
            {
                Pilot.Ship.Get().RequestDockCancel(5);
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
            if (Leader.Get() != null && Leader.Get().GetId() != leader.GetId())
            {
                LeaderDying = false;
            }
            if (Leader.Get() == null || leader.GetId() != Leader.Get().GetId())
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
                if (FollowLeader.Get() != null && FollowLeader.Get().GetId() != leader.GetId())
                {
                    LeaderDying = false;
                }
                if (FollowLeader.Get() == null || leader.GetId() != FollowLeader.Get().GetId())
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
        Pilot.Ship.Get().SetFollowLeader(FollowLeader.Get());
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
            return Pilot.Manager.CurrentBehavior == BehaviorTypes.Formation && Exiting &&
                ExitTime < Pilot.Personality.Formation.FormationExitMaxTime;
        }
        BehaviorManager? manager = BehaviorManager.GetOrCreate(leader);
        return (manager == null || manager.CurrentBehavior != BehaviorTypes.Face) &&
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
        Pilot.Ship.Get().GetFormationLeader(ref leader);
        if (leader != null)
        {
            Pilot.Manager.NotifyFollowers(leader, 1, 0.0f);
            if (time > 0.0f)
            {
                Pilot.Manager.NotifyFollowers(leader, 2, time);
            }
        }
    }

    public void Regroup()
    {
        SpaceObject? leader = null;
        Pilot.Ship.Get().GetFormationLeader(ref leader);
        if (leader != null)
        {
            Pilot.Manager.NotifyFollowers(leader, 2, 0.0f);
        }
    }

    public void Leave()
    {
        LeftFormation = true;
        uint id = Pilot.OwnShip.GetId();
        Pilot.Ship.Get().RequestCancel(1, id, 0xFFFFFFFFu);
    }
}
