using System;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Common.Ai;

public abstract class BaseFollowerBehavior : Behavior
{
    public abstract override EvaluateResult EvaluateForPlayer();

    public abstract override bool SetDirective(ShipAi.Operation directive);

    public abstract void FlyToLeader();

    public abstract Vector GetLeaderOffset(SpaceObject leader);

    public Watcher<SpaceObject> Leader = new();
    public readonly MatchThrottleIdea Match;
    public readonly FaceIdea Face;
    public readonly MoveIdea Move;
    public readonly BreakAwayIdea BreakAway;
    public readonly AfterburnerIdea Afterburner;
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

    public BaseFollowerBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        InLane = false;
        LeftLane = false;
        LeaderLeftSystem = false;
        KeepThrottle = false;
        Docking = false;
        GotoActive = false;
        CatchUp = false;
        Leader.Set(null);
        Face = new(owner, pilot, manager);
        Match = new(owner, pilot, manager);
        Match.SetMatchNudge(true);
        Match.SetUseAfterburner(true);
        Move = new(owner, pilot, manager);
        BreakAway = new(owner, pilot, manager);
        Afterburner = new(owner, pilot, manager);
    }

    public override void Activate()
    {
        base.Activate();
        LeaderLeftSystem = false;
        InLane = false;
        LeftLane = false;
        Pilot.Thrust.SetStrafeDirection(StrafeDirection.None);
        Pilot.Thrust.EngageAfterburner(false);
        SetAvoidance(true);
        Docking = false;
        GotoActive = false;
        if (Pilot.OwnShip.IsPlayer())
        {
            CatchUp = true;
        }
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
        if (Docking)
        {
            Manager.Dock.Deactivate();
        }
        if (GotoActive)
        {
            Manager.Goto.Deactivate();
        }
        Docking = false;
        GotoActive = false;
        base.Deactivate();
    }

    public override void FrameUpdate()
    {
        if (!Docking && !InLane)
        {
            Match.UpdateCruise();
        }
    }

    public override BehaviorStatus Update()
    {
        if (LeaderLeftSystem)
        {
            return Result = BehaviorStatus.Committed;
        }
        Leader.Set(Pilot.Formation.GetFormationLeader());
        if (Pilot.OwnShip.IsPlayer() && !CanFollow(Owner, Leader.Get()))
        {
            return Result = BehaviorStatus.Failed;
        }

        if (Pilot.Formation.LeaderDocking)
        {
            Match.Stop();
            Face.Stop();
            return Result = BehaviorStatus.Running;
        }
        if (Leader.Get() is not { } leader)
        {
            return Result = BehaviorStatus.Finished;
        }

        if (CatchUp)
        {
            if (!TurnHelper.IsReachable(Pilot.OwnShip, leader, 200.0f) &&
                leader.GetVelocity().MagnitudeSquared() < 100.0f)
            {
                if (!GotoActive)
                {
                    ShipAi.GotoDirective directive = new ShipAi.GotoDirective();
                    directive.GotoType = GotoType.Object;
                    directive.Target = leader.GetId();
                    directive.Range = 100.0f;
                    Manager.Goto.SetDirective(directive);
                    Manager.Goto.Activate();
                    GotoActive = true;
                }
                Manager.Goto.SetDeltaTime(DeltaTime);
                BehaviorStatus result = Manager.Goto.Update();
                if (result == BehaviorStatus.Running || result == BehaviorStatus.Committed)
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
            Manager.Goto.Deactivate();
        }

        if (Docking)
        {
            Manager.Dock.SetDeltaTime(DeltaTime);
            BehaviorStatus result = Manager.Dock.Update();
            if (result == BehaviorStatus.Running || result == BehaviorStatus.Committed)
            {
                return Result = result;
            }
            Docking = false;
            Manager.Dock.Deactivate();
        }

        FormationInfo formationInfo = new FormationInfo();
        Pilot.Formation.GetFormationInfo(formationInfo);
        if (InLane)
        {
            if (formationInfo.InLane || !LeftLane)
            {
                return Result = BehaviorStatus.Committed;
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
                if (Owner.GoTradelane(ring, nextRing, formationInfo.Instant) == ObjectResult.Ok)
                {
                    InLane = true;
                    return Result = BehaviorStatus.Committed;
                }
            }
            else
            {
                ShipAi.DockDirective directive = new ShipAi.DockDirective();
                directive.Target = formationInfo.Ring;
                directive.DirectionRing = formationInfo.NextRing;
                Manager.Dock.SetDirective(directive);
                Manager.Dock.SetFormationOffset(GetLeaderOffset(leader));
                Manager.Dock.Activate();
                Docking = true;
            }
            return Result = BehaviorStatus.Running;
        }

        if (Pilot.Formation.LeaderGone)
        {
            Pilot.Formation.LeaderGone = false;
            LeaderLeftSystem = true;
            return Result = BehaviorStatus.Committed;
        }
        if (Pilot.Formation.IsExiting() && Pilot.Personality.Job.ForceAttackFormation)
        {
            ExitFormation(DeltaTime);
            return Result = BehaviorStatus.Running;
        }
        FlyToLeader();
        return Result = BehaviorStatus.Running;
    }

    protected void ExitFormation(float deltaTime)
    {
        ShipAi.Personality.FormationUse formation = Pilot.Personality.Formation;
        switch (formation.FormationExitMode)
        {
            case FormationExitMode.BreakAwayFromCenter:
            case FormationExitMode.BreakAwayFromCenterAfterburner:
                if (formation.FormationExitMode == FormationExitMode.BreakAwayFromCenterAfterburner)
                {
                    Afterburner.Update(deltaTime);
                }
                Face.FaceDirection(Pilot.OwnShip.GetCenter() - TurnHelper.GetCenter(Leader.Get()));
                Face.SetThrottle(formation.FormationExitTopTurnBreakAwayThrottle);
                Face.Update(deltaTime);
                Move.SetDirection(-Pilot.OwnShip.GetOrientation().GetK());
                Move.Update(deltaTime);
                break;

            case FormationExitMode.BrakeReverse:
                Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
                Pilot.Thrust.SetThrottle(-1.0f, ThrottleType.Engine);
                break;

            case FormationExitMode.Outrun:
                BreakAway.SetRollThrottle(formation.FormationExitRollOutrunThrottle);
                BreakAway.SetStyle(BreakAwayStyle.Sideways);
                BreakAway.Update(deltaTime);
                break;
        }
    }

    public override void Notify(BehaviorEvent @event)
    {
        if (Docking)
        {
            Manager.Dock.Notify(@event);
        }
        if (@event is TradelaneEvent laneEvent)
        {
            SpaceObject? leader = Pilot.Formation.GetFormationLeader();
            ObjectId leaderId = leader != null ? leader.GetId() : ObjectId.None;
            if (!laneEvent.Enter && leaderId == laneEvent.Ship && laneEvent.ExitLane)
            {
                bool usingLane = false;
                Owner.IsUsingTradelane(ref usingLane);
                if (usingLane)
                {
                    Owner.RequireCommonObject<Ship>().RequestExitTradelane();
                }
                else if (Docking)
                {
                    Docking = false;
                    Manager.Dock.Deactivate();
                }
            }
            if (Pilot.OwnShip.GetId() == laneEvent.Ship && !laneEvent.Enter)
            {
                LeftLane = true;
                if (!Docking)
                {
                    Owner.RequestCancel(ShipRequest.Lane, ObjectId.None);
                }
            }
        }
    }

    public override void UpdateAfterburner(bool engaged)
    {
    }

    public override void UpdateSlideStrafeBurst(StrafeDirection direction)
    {
        Pilot.Thrust.SetStrafeDirection(StrafeDirection.None);
    }

    public override void ObjectDestroyed(ObjectId id)
    {
        if (Leader.Get() is SpaceObject leader && leader.GetId() == id)
        {
            Leader.Set(null);
        }
    }

    internal static bool CanFollow(SpaceObject follower, SpaceObject? leader)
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
        if (leader.QueryObjectType(ref type) != ObjectResult.Ok || !type.IsShip || type == ObjectType.Capital)
        {
            return false;
        }
        BehaviorType behavior = leader.GetBehaviorId();
        if (behavior == BehaviorType.Follow || behavior == BehaviorType.Launch)
        {
            return false;
        }
        SpaceObject? next = null;
        for (SpaceObject? current = leader; current != null; current = next)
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
        }
        return true;
    }
}
