namespace Liberty.Game.Common.Ai;

public abstract class BaseFollowerBehavior : Behavior
{
    public abstract override int EvaluateForPlayer();

    public abstract override bool SetDirective(ShipAi.Operation? directive);

    public abstract void FlyToLeader();

    public abstract Vector GetLeaderOffset();

    public Watcher<SpaceObject> Leader = new();
    public MatchThrottleIdea Match = new();
    public FaceIdea Face = new();
    public MoveIdea Move = new();
    public BreakAwayIdea BreakAway = new();
    public AfterburnerIdea Afterburner = new();
    public DockBehavior? Dock;
    public GotoBehavior? Goto;
    public bool LeftLane;
    public bool InLane;
    public bool Docking;
    public bool CatchUp;
    public bool GotoActive;
    public new bool LeaderLeftSystem;
    public bool KeepThrottle;
    public Vector Offset;

    protected override void Destruct()
    {
        BreakAway.Delete();
        Move.Delete();
        Face.Delete();
        Match.Delete();
        Leader.Delete();
        base.Destruct();
    }

    public BaseFollowerBehavior() : base()
    {
        InLane = false;
        LeftLane = false;
        LeaderLeftSystem = false;
        KeepThrottle = false;
        Dock = null;
        Docking = false;
        Goto = null;
        GotoActive = false;
        CatchUp = false;
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Leader.Set(null);
            Face.Initialize(Owner, Pilot, manager);
            Match.Initialize(Owner, Pilot, manager);
            Match.SetMatchNudge(true);
            Match.SetUseAfterburner(true);
            Move.Initialize(Owner, Pilot, manager);
            BreakAway.Initialize(Owner, Pilot, manager);
            Afterburner.Initialize(Owner, Pilot, manager);
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
        LeaderLeftSystem = false;
        InLane = false;
        LeftLane = false;
        Pilot.Thrust.SetStrafeDirection((StrafeDirection)0);
        Pilot.Thrust.EngageAfterburner(false);
        SetAvoidance(true, 3);
        Docking = false;
        Dock = (DockBehavior?)Manager.Behaviors[7];
        GotoActive = false;
        if (Pilot.OwnShip.IsPlayer())
        {
            CatchUp = true;
        }
        Goto = (GotoBehavior?)Manager.Behaviors[2];
    }

    public override void Deactivate()
    {
        if (InLane && Owner.IsPlayer())
        {
            if (Ship.Cast(Owner.GetCommonObject()) is Ship ship)
            {
                ship.RequestExitTradelane();
            }
        }
        InLane = false;
        Face.Stop();
        Match.Stop();
        Move.Stop();
        BreakAway.Stop();
        Afterburner.Stop();
        if (Docking && Dock != null)
        {
            Dock.Deactivate();
        }
        if (GotoActive && Goto != null)
        {
            Goto.Deactivate();
        }
        Docking = false;
        GotoActive = false;
        Goto = null;
        Dock = null;
        base.Deactivate();
    }

    public override void FrameUpdate()
    {
        if (!Docking && !InLane)
        {
            Match.UpdateCruise();
        }
    }

    public override int Update()
    {
        if (Owner == null)
        {
            return Result = 3;
        }
        if (LeaderLeftSystem)
        {
            return Result = 0;
        }
        Leader.Set(Pilot.Formation.GetFormationLeader());
        if (Pilot.OwnShip.IsPlayer() && !CanFollow(Owner, Leader.Get()))
        {
            return Result = 3;
        }

        if (Pilot.Formation.LeaderDocking)
        {
            Match.Stop();
            Face.Stop();
            return Result = 1;
        }
        if (Leader.Get() == null)
        {
            return Result = 2;
        }

        if (CatchUp)
        {
            if (!TurnHelper.IsReachable(Pilot.OwnShip, Leader.Get(), 200.0f) &&
                Leader.Get().GetVelocity().MagnitudeSquared() < 100.0f)
            {
                if (!GotoActive)
                {
                    ShipAi.GotoDirective directive = new ShipAi.GotoDirective();
                    directive.GotoType = 0;
                    directive.Target = Leader.Get().GetId();
                    directive.Range = 100.0f;
                    Goto.SetDirective(directive);
                    Goto.Activate();
                    GotoActive = true;
                }
                Goto.SetDeltaTime(DeltaTime);
                int result = Goto.Update();
                if (result == 1 || result == 0)
                {
                    return Result = result;
                }
                CatchUp = false;
            }
            else
            {
                CatchUp = false;
            }
        }
        else if (GotoActive)
        {
            GotoActive = false;
            Goto.Deactivate();
        }

        if (Docking && Dock != null)
        {
            Dock.SetDeltaTime(DeltaTime);
            int result = Dock.Update();
            if (result == 1 || result == 0)
            {
                return Result = result;
            }
            Docking = false;
            Dock.Deactivate();
        }

        FormationInfo formationInfo = new FormationInfo();
        Pilot.Formation.GetFormationInfo(formationInfo);
        if (InLane)
        {
            if (formationInfo.InLane || !LeftLane)
            {
                return Result = 0;
            }
            LeftLane = false;
            InLane = false;
        }
        else if ((formationInfo.InLane ? Pilot.Surroundings.Find(formationInfo.Ring) : null) is SpaceObject ring)
        {
            float radius = 0.0f;
            Vector ringCenter = default;
            ring.GetPhysicalRadius(ref radius, ref ringCenter);
            if (formationInfo.Instant || (Pilot.OwnShip.GetCenter() - ringCenter).Magnitude() < radius)
            {
                SpaceObject? nextRing = Pilot.Surroundings.Find(formationInfo.NextRing);
                if (Owner.GoTradelane(ring, nextRing, formationInfo.Instant) == 0)
                {
                    InLane = true;
                    return Result = 0;
                }
            }
            else
            {
                ShipAi.DockDirective directive = new ShipAi.DockDirective();
                directive.Target = formationInfo.Ring;
                directive.DirectionRing = formationInfo.NextRing;
                Dock.SetDirective(directive);
                Dock.SetFormationOffset(GetLeaderOffset());
                Dock.Activate();
                Docking = true;
            }
            return Result = 1;
        }

        if (Pilot.Formation.LeaderGone)
        {
            Pilot.Formation.LeaderGone = false;
            LeaderLeftSystem = true;
            return Result = 0;
        }
        if (Pilot.Formation.IsExiting() && Pilot.Personality.Job.ForceAttackFormation)
        {
            ExitFormation(DeltaTime);
            return Result = 1;
        }
        FlyToLeader();
        return Result = 1;
    }

    protected void ExitFormation(float deltaTime)
    {
        ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
        switch (formation.FormationExitMode)
        {
            case 0:
            case 1:
                if (formation.FormationExitMode == 1)
                {
                    Afterburner.Update(deltaTime);
                }
                Face.FaceDirection(Pilot.OwnShip.GetCenter() - TurnHelper.GetCenter(Leader.Get()));
                Face.SetThrottle(formation.FormationExitTopTurnBreakAwayThrottle);
                Face.Update(deltaTime);
                Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
                Move.Update(deltaTime);
                break;

            case 2:
                Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                Pilot.Thrust.SetThrottle(-1.0f, ThrustManager.EngineThrottle);
                break;

            case 3:
                BreakAway.SetRollThrottle(formation.FormationExitRollOutrunThrottle);
                BreakAway.SetStyle(0);
                BreakAway.Update(deltaTime);
                break;
        }
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (Docking && Dock != null)
        {
            Dock.Notify(@event);
        }
        if (@event.Type == 4)
        {
            TradelaneEvent laneEvent = (TradelaneEvent)@event.Data;
            SpaceObject? leader = Pilot.Formation.GetFormationLeader();
            uint leaderId = leader != null ? leader.GetId() : 0;
            if (!laneEvent.Enter && leaderId == laneEvent.Ship && laneEvent.ExitLane)
            {
                bool usingLane = false;
                Owner.IsUsingTradelane(ref usingLane);
                if (usingLane)
                {
                    Ship.Cast(Owner.GetCommonObject()).RequestExitTradelane();
                }
                else if (Docking && Dock != null)
                {
                    Docking = false;
                    Dock.Deactivate();
                }
            }
            if (Pilot.OwnShip.GetId() == laneEvent.Ship && !laneEvent.Enter)
            {
                LeftLane = true;
                if (!Docking)
                {
                    const uint noTarget = 0;
                    Owner.RequestCancel(2, noTarget, 0);
                }
            }
        }
    }

    public override void UpdateAfterburner(bool engaged)
    {
    }

    public override void UpdateSlideStrafeBurst(StrafeDirection direction)
    {
        Pilot.Thrust.SetStrafeDirection((StrafeDirection)0);
    }

    public override void ObjectDestroyed(uint id)
    {
        if (Leader.Get() != null && Leader.Get().GetId() == id)
        {
            Leader.Set(null);
        }
    }

    internal static bool CanFollow(SpaceObject? follower, SpaceObject? leader)
    {
        if (leader == null)
        {
            return false;
        }
        if (!GameMode.IsSinglePlayer())
        {
            Ship? ship = Ship.Cast(follower.GetCommonObject());
            Ship? leaderShip = Ship.Cast(leader.GetCommonObject());
            if (ship != null && leaderShip != null && ship.Player && leaderShip.Player &&
                (ship.PlayerGroupId == 0 || leaderShip.PlayerGroupId == 0 || ship.PlayerGroupId != leaderShip.PlayerGroupId))
            {
                return false;
            }
        }
        ObjectType type = ObjectType.None;
        if (leader.QueryObjectType(ref type) != 0 || (type & ObjectType.Ships) == 0 || (type & ObjectType.Capital) != 0)
        {
            return false;
        }
        int behavior = leader.GetBehaviorId();
        if (behavior == BehaviorTypes.Follow || behavior == BehaviorTypes.Launch)
        {
            return false;
        }
        SpaceObject? next = null;
        SpaceObject? current = leader;
        do
        {
            current.GetFollowLeader(ref next);
            if (next == null)
            {
                current.GetFormationLeader(ref next);
            }
            if (next == current)
            {
                break;
            }
            if (next != null && next.GetId() == follower.GetId())
            {
                return false;
            }
            current = next;
        }
        while (next != null);
        return true;
    }
}
