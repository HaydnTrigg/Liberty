using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class GotoGuideBehavior : GuideBehavior
{
    public override void DirectiveEvent()
    {
    }

    public GuideWaypoint CurrentWaypoint()
    {
        return Waypoints.Count == 0 ? new GuideWaypoint() : Waypoints[0].Clone();
    }

    public bool TargetInGroup()
    {
        SystemInfo? system = RequiredOwner.GetSystem();
        if (system == null)
        {
            return false;
        }
        NpcDirectives? ship = system.FindShip(Target);
        return ship != null && ship.Leader == RequiredOwner.Leader;
    }

    public void SetState(GuideState state)
    {
        if (state == this.State)
        {
            return;
        }
        LastState = this.State;
        this.State = state;
        StateChanged = true;
    }

    public Vector Offset;
    public Vector Destination;
    public float Radius;
    public string TargetName { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";
    public ObjectId Target;
    public bool Lead;
    public NpcDirective? Directive;
    public GuideState State;
    public GuideState LastState;
    public ShipAi.DirectivePriority Priority;
    public List<GuideWaypoint> Waypoints = new();
    public Vector JoinPoint;
    public float TimeSinceGetGoingCall;
    public int GetGoingCallCount;
    public List<ObjectId> Attackers = new();
    public bool StateChanged;
    public bool NodeEndCalled;

    protected GotoGuideBehavior(GotoGuideBehavior other) : base(other)
    {
        Offset = other.Offset;
        Destination = other.Destination;
        Radius = other.Radius;
        TargetName = other.TargetName;
        Target = other.Target;
        Lead = other.Lead;
        Directive = other.Directive;
        State = other.State;
        LastState = other.LastState;
        Priority = other.Priority;
        Waypoints = other.Waypoints.ConvertAll(waypoint => waypoint.Clone());
        JoinPoint = other.JoinPoint;
        TimeSinceGetGoingCall = other.TimeSinceGetGoingCall;
        GetGoingCallCount = other.GetGoingCallCount;
        Attackers = new List<ObjectId>(other.Attackers);
        StateChanged = other.StateChanged;
        NodeEndCalled = other.NodeEndCalled;
    }

    public GotoGuideBehavior Clone()
    {
        return new GotoGuideBehavior(this);
    }

    public GotoGuideBehavior(GotoGuideDefinition definition) : base(definition)
    {
        Offset = definition.Offset;
        Destination = definition.Destination;
        Radius = definition.Radius;
        TargetName = definition.Target;
        Target = ObjectId.None;
        Lead = definition.Lead;
        State = GuideState.Start;
        LastState = GuideState.None;
        Priority = definition.Priority;
        Waypoints = definition.Waypoints.ConvertAll(waypoint => waypoint.Clone());
        TimeSinceGetGoingCall = 0.0f;
        GetGoingCallCount = 0;
        StateChanged = false;
        NodeEndCalled = false;

        if (Owner != null)
        {
            RefreshOwn();

            SystemInfo? system = Owner.GetSystem();
            if (system != null && Waypoints.Count == 0)
            {
                PlanGuideWaypoints(system, Owner.GetPosition(), Destination, Waypoints);
            }
            ShipQueue.AddGuidedShip(Owner);
        }
    }

    protected override void Destruct()
    {
        ShipAi.LockManeuvers(Target, false);
        ShipQueue.RemoveGuidedShip(Owner);
        base.Destruct();
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void SetOwner(NpcShip? owner)
    {
        bool first = this.Owner == null;
        if (!first)
        {
            ShipQueue.RemoveGuidedShip(this.Owner);
        }

        this.Owner = owner;
        if (owner != null)
        {
            if (first)
            {
                Refresh();
            }

            SystemInfo? system = owner.GetSystem();
            if (system != null)
            {
                PlanGuideWaypoints(system, owner.GetPosition(), Destination, Waypoints);
            }
            ShipQueue.AddGuidedShip(owner);
        }
    }

    public virtual void Refresh()
    {
        RefreshOwn();
    }

    private void RefreshOwn()
    {
        if (Owner != null)
        {
            Target = RequiredOwner.RequiredSystem.FindObjectId(TargetName, RequiredOwner.GetController());
        }
    }

    public override void Reset()
    {
        State = GuideState.Start;
        LastState = GuideState.None;
    }

    public override bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        bool found = false;

        if (Waypoints.Count == 0)
        {
            return false;
        }

        GuideWaypoint waypoint = Waypoints[0].Clone();
        while (!found && Waypoints.Count > 0)
        {
            switch (LastState)
            {
                case GuideState.ToWaypoint:
                    if ((RequiredOwner.GetPosition() - waypoint.Start).Magnitude() < GuideRange)
                    {
                        if (State == GuideState.ToFreeWaypointEnd)
                        {
                            return false;
                        }
                        SetState(GuideState.ToFreeWaypointEnd);
                    }
                    else
                    {
                        kind = FleeDestinationType.Position;
                        position = waypoint.Start;
                        radius = GuideRange;
                        found = true;
                    }
                    break;

                case GuideState.Waiting:
                case GuideState.ToLaneEntry:
                    kind = FleeDestinationType.Position;
                    position = waypoint.End;
                    radius = GuideRange;
                    found = true;
                    break;

                case GuideState.ToFreeWaypointEnd:
                    if ((RequiredOwner.GetPosition() - waypoint.End).Magnitude() < GuideRange)
                    {
                        if (State == GuideState.AtWaypointEnd)
                        {
                            return false;
                        }
                        SetState(GuideState.AtWaypointEnd);
                    }
                    else
                    {
                        kind = FleeDestinationType.Position;
                        position = waypoint.End;
                        radius = GuideRange;
                        found = true;
                    }
                    break;

                case GuideState.AtWaypointEnd:
                    Waypoints.RemoveAt(0);
                    SetState(Waypoints.Count == 0 ? GuideState.AtDestination : GuideState.ToWaypoint);
                    break;

                default:
                    return false;
            }
        }

        return found;
    }

    public bool CheckTarget(BehaviorType maneuver, ObjectId objectId)
    {
        if (maneuver != BehaviorType.Dock)
        {
            return TargetInGroup();
        }

        GuideWaypoint waypoint = CurrentWaypoint();
        SystemInfo? system = RequiredOwner.GetSystem();
        if (waypoint.Kind != GuideWaypointKind.TradeLane || system == null)
        {
            return false;
        }

        List<TradeLaneRing> rings = new();
        if (system.GetTradeLane(objectId, rings))
        {
            foreach (TradeLaneRing ring in rings)
            {
                if (ring.Ring == waypoint.StartRing || ring.Ring == waypoint.EndRing)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public bool FindLaneEntry()
    {
        GuideWaypoint waypoint = CurrentWaypoint();
        if (waypoint.Kind != GuideWaypointKind.TradeLane)
        {
            return false;
        }

        Vector position = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(Target, ref position, ref orientation);

        SystemInfo? system = RequiredOwner.GetSystem();
        if (system == null)
        {
            return false;
        }

        List<TradeLaneRing> rings = new();
        if (!system.GetTradeLane(waypoint.StartRing, rings))
        {
            return false;
        }

        TradeLaneRing ring = LaneRingFinder.FindNearestRing(position, rings, null);
        if ((position - ring.Position).MagnitudeSquared() < LaneEntryRange * LaneEntryRange)
        {
            JoinPoint = ring.Position;
            return true;
        }
        return false;
    }

    public bool FindNearWaypoint()
    {
        if (Waypoints.Count == 0)
        {
            return false;
        }

        Vector position = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(Target, ref position, ref orientation);

        for (int index = 0; index < Waypoints.Count; index++)
        {
            GuideWaypoint waypoint = Waypoints[index];
            if (index != 0 && (position - waypoint.Start).MagnitudeSquared() < WaypointRange * WaypointRange &&
                (RequiredOwner.GetPosition() - position).MagnitudeSquared() >= 4000000.0f)
            {
                JoinPoint = waypoint.Start;
                return true;
            }
            if ((position - waypoint.End).MagnitudeSquared() < WaypointRange * WaypointRange &&
                (RequiredOwner.GetPosition() - position).MagnitudeSquared() >= 4000000.0f)
            {
                JoinPoint = waypoint.End;
                return true;
            }
        }
        return false;
    }

    public override void HandleEvent(ControllerMessage message)
    {
        float range = GuideRange < Radius ? Radius : GuideRange;

        if (Owner == null)
        {
            return;
        }

        if (Waypoints.Count == 0)
        {
            SetState(GuideState.AtDestination);
        }
        GuideWaypoint waypoint = CurrentWaypoint();
        GuideWaypointKind kind = waypoint.Kind;

        switch (message)
        {
            case LaneRequestMessage request:
            {
                if (State >= GuideState.ToWaypoint && State <= GuideState.ToLaneEntry && request.Ship == Target && CheckTarget(BehaviorType.Dock, request.Target))
                {
                    SetState(GuideState.ThroughLane);
                }
                break;
            }

            case TradelaneEnterMessage lane:
            {
                if (lane.Ship == Target && CheckTarget(BehaviorType.Dock, lane.FirstRing))
                {
                    ShipAi.LockManeuvers(Target, true);
                }
                break;
            }

            case FormationRequestMessage request:
            {
                if (State == GuideState.Waiting && Target == request.Ship && Owner.GetId() == request.Target)
                {
                    SetState(GuideState.ThroughLane);
                }
                break;
            }

            case ObjectDestroyedMessage destroyed:
                if (State == GuideState.UnderAttack)
                {
                    Attackers.Remove(destroyed.Object);
                    if (Attackers.Count == 0)
                    {
                        Owner.SetQuiet(false);
                        SetState(LastState);
                    }
                }
                break;

            case HeartbeatMessage heartbeat:
                switch (State)
                {
                    case GuideState.Start:
                        SetState(GuideState.ToWaypoint);
                        break;

                    case GuideState.ToWaypoint:
                        if ((Owner.GetPosition() - waypoint.Start).MagnitudeSquared() < range * range)
                        {
                            if (kind == GuideWaypointKind.TradeLane)
                            {
                                ContentPlayer? player = ContentPlayer.FindByShip(Target);
                                if (player != null)
                                {
                                    if (CheckTarget(player.GetManeuver(), player.GetManeuverTarget()))
                                    {
                                        SetState(GuideState.ThroughLane);
                                    }
                                    else
                                    {
                                        SayGuideLine(Owner, Target, "mb_gg_cmd_enter_tl");
                                        SetState(GuideState.Waiting);
                                    }
                                }
                            }
                            else if (kind == GuideWaypointKind.StraightFlight)
                            {
                                SetState(GuideState.ToFreeWaypointEnd);
                            }
                        }
                        else if (FindNearWaypoint())
                        {
                            SetState(GuideState.ToJoinPoint);
                        }
                        break;

                    case GuideState.Waiting:
                        if ((FindLaneEntry() || TargetInGroup()) && !Owner.IsClassMember(ShipClasses.LargeShips))
                        {
                            TimeSinceGetGoingCall = 0;
                            GetGoingCallCount = 0;
                            SetState(GuideState.ToLaneEntry);
                        }
                        else if (FindNearWaypoint())
                        {
                            TimeSinceGetGoingCall = 0;
                            GetGoingCallCount = 0;
                            SetState(GuideState.ToJoinPoint);
                        }
                        else if (TimeSinceGetGoingCall >= CommandInterval)
                        {
                            if (GetGoingCallCount >= 5)
                            {
                                if (kind == GuideWaypointKind.TradeLane)
                                {
                                    SetState(GuideState.ThroughLane);
                                }
                                else if (kind == GuideWaypointKind.StraightFlight)
                                {
                                    SetState(GuideState.ToFreeWaypointEnd);
                                }
                            }
                            else
                            {
                                SayGuideLine(Owner, Target, "mb_gg_cmd_get_going");
                                GetGoingCallCount++;
                            }
                            TimeSinceGetGoingCall = 0;
                        }
                        TimeSinceGetGoingCall += heartbeat.Seconds;
                        break;

                    case GuideState.ToLaneEntry:
                    {
                        ContentPlayer? player = ContentPlayer.FindByShip(Target);
                        if (FindLaneEntry() || TargetInGroup())
                        {
                            if (player != null && CheckTarget(player.GetManeuver(), player.GetManeuverTarget()))
                            {
                                SetState(GuideState.ThroughLane);
                            }
                            else if ((Owner.GetPosition() - waypoint.End).MagnitudeSquared() < range * range)
                            {
                                SetState(GuideState.AtWaypointEnd);
                            }
                        }
                        else
                        {
                            SetState(GuideState.Waiting);
                        }
                        break;
                    }

                    case GuideState.ToFreeWaypointEnd:
                    case GuideState.ThroughLane:
                        if ((Owner.GetPosition() - waypoint.End).MagnitudeSquared() < range * range)
                        {
                            SetState(GuideState.AtWaypointEnd);
                        }
                        break;

                    case GuideState.ToJoinPoint:
                        if ((Owner.GetPosition() - JoinPoint).MagnitudeSquared() < range * range)
                        {
                            SystemInfo? system = Owner.GetSystem();
                            if (system != null)
                            {
                                PlanGuideWaypoints(system, Owner.GetPosition(), Destination, Waypoints);
                            }
                            SetState(GuideState.ToWaypoint);
                        }
                        break;

                    case GuideState.AtWaypointEnd:
                    {
                        NpcDirectives? ship = null;
                        SystemInfo? system = Owner.GetSystem();
                        if (system != null)
                        {
                            ship = system.FindShip(Target);
                        }

                        if (FindNearWaypoint())
                        {
                            NodeEndCalled = false;
                            SetState(GuideState.ToJoinPoint);
                        }
                        else if (ship != null && (ship.GetPosition() - Owner.GetPosition()).MagnitudeSquared() < 4000000.0f)
                        {
                            NodeEndCalled = false;
                            Waypoints.RemoveAt(0);
                            SetState(Waypoints.Count == 0 ? GuideState.AtDestination : GuideState.ToWaypoint);
                        }
                        else if (!NodeEndCalled)
                        {
                            NodeEndCalled = true;
                            SayGuideLine(Owner, Target, "mb_gg_cmd_at_node_end");
                        }
                        break;
                    }

                    case GuideState.AtDestination:
                        Done = true;
                        break;
                }
                break;

            case TradelaneLeaveMessage lane:
            {
                if (lane.Ship == Target)
                {
                    ShipAi.LockManeuvers(Target, false);
                }
                if (lane.Ship == Owner.GetId() && State == GuideState.ThroughLane &&
                    (Owner.GetPosition() - waypoint.End).MagnitudeSquared() > range * range)
                {
                    SetState(GuideState.Waiting);
                }
                break;
            }

            case CombatStateMessage combat:
            {
                CombatState type = combat.Type;
                ObjectId attacker = combat.Sender;
                bool involved = attacker == Target || attacker == Owner.GetId() || combat.Receiver == Target ||
                    combat.Receiver == Owner.GetId();

                switch (State)
                {
                    case GuideState.UnderAttack:
                        if (type == CombatState.NoTarget)
                        {
                            Attackers.Remove(attacker);
                            if (Attackers.Count == 0)
                            {
                                Owner.SetQuiet(false);
                                SetState(LastState);
                            }
                        }
                        else if (type == CombatState.Attacking && involved)
                        {
                            if (!Attackers.Contains(attacker))
                            {
                                Attackers.Add(attacker);
                            }
                        }
                        break;

                    case GuideState.ToWaypoint:
                    case GuideState.Waiting:
                    case GuideState.ToLaneEntry:
                    case GuideState.ThroughLane:
                        if (type == CombatState.Attacking && involved)
                        {
                            if (!Attackers.Contains(attacker))
                            {
                                Attackers.Add(attacker);
                            }
                            if (State == GuideState.ThroughLane)
                            {
                                State = GuideState.Waiting;
                            }
                            Owner.SetQuiet(true);
                            SetState(GuideState.UnderAttack);
                        }
                        break;
                }
                break;
            }
        }

        if (StateChanged)
        {
            Apply();
        }
    }

    public override void Apply()
    {
        GuideWaypoint waypoint = CurrentWaypoint();

        if (!StateChanged || RequiredOwner.InTradeLane())
        {
            return;
        }

        StateChanged = false;
        DirectiveList directives = new();

        switch (State)
        {
            case GuideState.ToWaypoint:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, waypoint.Start, 500.0f, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case GuideState.Waiting:
                RequiredOwner.CancelDirectives();
                break;

            case GuideState.ToLaneEntry:
            {
                NpcGuideDirective guideDirective = (NpcGuideDirective)NpcDirective.Require(NpcDirectiveType.Guide);
                guideDirective.Setup(Target, Offset, JoinPoint, 500.0f, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case GuideState.ToFreeWaypointEnd:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, waypoint.End, 500.0f, Lead, true);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case GuideState.ThroughLane:
            {
                SystemInfo? system = RequiredOwner.GetSystem();
                if (system != null)
                {
                    List<TradeLaneRing> rings = new();
                    system.GetTradeLane(waypoint.EndRing, rings);
                    TradeLaneRing ring = LaneRingFinder.FindNearestRing(RequiredOwner.GetPosition(), rings, null);

                    NpcDockDirective dock = (NpcDockDirective)NpcDirective.Require(NpcDirectiveType.Dock);
                    dock.SetTarget(ring.Ring, waypoint.EndRing);
                    Directive = dock;
                    directives.Add(Directive);
                }
                break;
            }

            case GuideState.ToJoinPoint:
            {
                SystemInfo? system = RequiredOwner.GetSystem();
                if (system != null)
                {
                    RoutePlanning.PlanRoute(system, RequiredOwner.GetPosition(), JoinPoint, directives, Radius);
                }
                break;
            }

            case GuideState.AtDestination:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, Destination, Radius, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }
        }

        RequiredOwner.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
    }

    internal const float GuideRange = 1500.0f;
    internal const float WaypointRange = 1500.0f;
    internal const float LaneEntryRange = 3000.0f;
    internal const float CommandInterval = 30.0f;

    internal static void PlanGuideWaypoints(SystemInfo system, in Vector origin, in Vector destination, List<GuideWaypoint> waypoints)
    {
        waypoints.Clear();
        RoutePlanning.PlanWaypoints(system, origin, destination, waypoints, 1000.0f);
    }

    internal static void SayGuideLine(NpcShip owner, ObjectId target, string line)
    {
        uint voice = 0;
        SpaceObjects.GetVoiceId(owner.GetId(), ref voice);

        SystemInfo? system = owner.GetSystem();
        if (system != null)
        {
            if (GcsLineParts.GetLineVariant(line, "-", voice, out string text))
            {
                system.SendComm(owner.GetId(), target, GameApi.GetNicknameId(text), 0, StringId.None, null, 0.5f);
            }
        }
    }
}
