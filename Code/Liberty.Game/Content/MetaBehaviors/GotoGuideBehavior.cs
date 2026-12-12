using System.Collections.Generic;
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
        SystemInfo? system = Owner.GetSystem();
        if (system == null)
        {
            return false;
        }
        NpcDirectives? ship = system.FindShip(Target);
        return ship != null && ship.Leader == Owner.Leader;
    }

    public void SetState(int state)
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
    public uint Target;
    public bool Lead;
    public NpcDirective? Directive;
    public int State;
    public int LastState;
    public int Priority;
    public List<GuideWaypoint> Waypoints = new();
    public Vector JoinPoint;
    public float TimeSinceGetGoingCall;
    public int GetGoingCallCount;
    public List<uint> Attackers = new();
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
        Attackers = new List<uint>(other.Attackers);
        StateChanged = other.StateChanged;
        NodeEndCalled = other.NodeEndCalled;
    }

    public GotoGuideBehavior Clone()
    {
        return new GotoGuideBehavior(this);
    }

    public GotoGuideBehavior(GotoGuideDefinition? definition) : base(definition)
    {
        Offset = definition.Offset;
        Destination = definition.Destination;
        Radius = definition.Radius;
        TargetName = definition.Target;
        Target = 0;
        Lead = definition.Lead;
        State = 1;
        LastState = 0;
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
            Target = Owner.GetSystem().FindObjectId(TargetName, Owner.GetController());
        }
    }

    public override void Reset()
    {
        State = 1;
        LastState = 0;
    }

    public override bool GetDestination(ref int kind, ref Vector position, ref uint objectId, ref float radius)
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
                case 2:
                    if ((Owner.GetPosition() - waypoint.Start).Magnitude() < GuideRange)
                    {
                        if (State == 6)
                        {
                            return false;
                        }
                        SetState(6);
                    }
                    else
                    {
                        kind = 3;
                        position = waypoint.Start;
                        radius = GuideRange;
                        found = true;
                    }
                    break;

                case 3:
                case 5:
                    kind = 3;
                    position = waypoint.End;
                    radius = GuideRange;
                    found = true;
                    break;

                case 6:
                    if ((Owner.GetPosition() - waypoint.End).Magnitude() < GuideRange)
                    {
                        if (State == 9)
                        {
                            return false;
                        }
                        SetState(9);
                    }
                    else
                    {
                        kind = 3;
                        position = waypoint.End;
                        radius = GuideRange;
                        found = true;
                    }
                    break;

                case 9:
                    Waypoints.RemoveAt(0);
                    SetState(Waypoints.Count == 0 ? 10 : 2);
                    break;

                default:
                    return false;
            }
        }

        return found;
    }

    public bool CheckTarget(int state, uint objectId)
    {
        if (state != 7)
        {
            return TargetInGroup();
        }

        GuideWaypoint waypoint = CurrentWaypoint();
        SystemInfo? system = Owner.GetSystem();
        if (waypoint.Kind != 0 || system == null)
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
        if (waypoint.Kind != 0)
        {
            return false;
        }

        Vector position = default;
        Matrix3 orientation = default;
        SpaceObjects.GetLocation(Target, ref position, ref orientation);

        SystemInfo? system = Owner.GetSystem();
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
                (Owner.GetPosition() - position).MagnitudeSquared() >= 4000000.0f)
            {
                JoinPoint = waypoint.Start;
                return true;
            }
            if ((position - waypoint.End).MagnitudeSquared() < WaypointRange * WaypointRange &&
                (Owner.GetPosition() - position).MagnitudeSquared() >= 4000000.0f)
            {
                JoinPoint = waypoint.End;
                return true;
            }
        }
        return false;
    }

    public override void HandleEvent(int @event, object? data)
    {
        float range = GuideRange < Radius ? Radius : GuideRange;

        if (Owner == null)
        {
            return;
        }

        if (Waypoints.Count == 0)
        {
            SetState(10);
        }
        GuideWaypoint waypoint = CurrentWaypoint();
        int kind = waypoint.Kind;

        switch (@event)
        {
            case (int)ControllerMessage.LaneRequest:
            {
                LaneRequestMessage request = (LaneRequestMessage)data;
                if (State >= 2 && State <= 5 && request.Ship == Target && CheckTarget(7, request.Target))
                {
                    SetState(7);
                }
                break;
            }

            case (int)ControllerMessage.TradelaneEnter:
            {
                TradelaneMessage lane = (TradelaneMessage)data;
                if (lane.Ship == Target && CheckTarget(7, lane.FirstRing))
                {
                    ShipAi.LockManeuvers(Target, true);
                }
                break;
            }

            case (int)ControllerMessage.FormationRequest:
            {
                ShipRequestMessage request = (ShipRequestMessage)data;
                if (State == 3 && Target == request.Ship && Owner.GetId() == request.Target)
                {
                    SetState(7);
                }
                break;
            }

            case (int)ControllerMessage.ObjectDestroyed:
                if (State == 4)
                {
                    ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                    Attackers.Remove(destroyed.Object);
                    if (Attackers.Count == 0)
                    {
                        Owner.SetQuiet(false);
                        SetState(LastState);
                    }
                }
                break;

            case (int)ControllerMessage.Heartbeat:
                switch (State)
                {
                    case 1:
                        SetState(2);
                        break;

                    case 2:
                        if ((Owner.GetPosition() - waypoint.Start).MagnitudeSquared() < range * range)
                        {
                            if (kind == 0)
                            {
                                ContentPlayer? player = ContentPlayer.FindByShip(Target);
                                if (player != null)
                                {
                                    if (CheckTarget(player.GetManeuver(), (uint)player.GetManeuverTarget()))
                                    {
                                        SetState(7);
                                    }
                                    else
                                    {
                                        SayGuideLine(Owner, Target, "mb_gg_cmd_enter_tl");
                                        SetState(3);
                                    }
                                }
                            }
                            else if (kind == 1)
                            {
                                SetState(6);
                            }
                        }
                        else if (FindNearWaypoint())
                        {
                            SetState(8);
                        }
                        break;

                    case 3:
                        if ((FindLaneEntry() || TargetInGroup()) && !Owner.IsClassMember(ShipClasses.LargeShips))
                        {
                            TimeSinceGetGoingCall = 0;
                            GetGoingCallCount = 0;
                            SetState(5);
                        }
                        else if (FindNearWaypoint())
                        {
                            TimeSinceGetGoingCall = 0;
                            GetGoingCallCount = 0;
                            SetState(8);
                        }
                        else if (TimeSinceGetGoingCall >= CommandInterval)
                        {
                            if (GetGoingCallCount >= 5)
                            {
                                if (kind == 0)
                                {
                                    SetState(7);
                                }
                                else if (kind == 1)
                                {
                                    SetState(6);
                                }
                            }
                            else
                            {
                                SayGuideLine(Owner, Target, "mb_gg_cmd_get_going");
                                GetGoingCallCount++;
                            }
                            TimeSinceGetGoingCall = 0;
                        }
                        TimeSinceGetGoingCall += (float)data;
                        break;

                    case 5:
                    {
                        ContentPlayer? player = ContentPlayer.FindByShip(Target);
                        if (FindLaneEntry() || TargetInGroup())
                        {
                            if (player != null && CheckTarget(player.GetManeuver(), (uint)player.GetManeuverTarget()))
                            {
                                SetState(7);
                            }
                            else if ((Owner.GetPosition() - waypoint.End).MagnitudeSquared() < range * range)
                            {
                                SetState(9);
                            }
                        }
                        else
                        {
                            SetState(3);
                        }
                        break;
                    }

                    case 6:
                    case 7:
                        if ((Owner.GetPosition() - waypoint.End).MagnitudeSquared() < range * range)
                        {
                            SetState(9);
                        }
                        break;

                    case 8:
                        if ((Owner.GetPosition() - JoinPoint).MagnitudeSquared() < range * range)
                        {
                            SystemInfo? system = Owner.GetSystem();
                            if (system != null)
                            {
                                PlanGuideWaypoints(system, Owner.GetPosition(), Destination, Waypoints);
                            }
                            SetState(2);
                        }
                        break;

                    case 9:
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
                            SetState(8);
                        }
                        else if (ship != null && (ship.GetPosition() - Owner.GetPosition()).MagnitudeSquared() < 4000000.0f)
                        {
                            NodeEndCalled = false;
                            Waypoints.RemoveAt(0);
                            SetState(Waypoints.Count == 0 ? 10 : 2);
                        }
                        else if (!NodeEndCalled)
                        {
                            NodeEndCalled = true;
                            SayGuideLine(Owner, Target, "mb_gg_cmd_at_node_end");
                        }
                        break;
                    }

                    case 10:
                        Done = true;
                        break;
                }
                break;

            case (int)ControllerMessage.TradelaneLeave:
            {
                TradelaneMessage lane = (TradelaneMessage)data;
                if (lane.Ship == Target)
                {
                    ShipAi.LockManeuvers(Target, false);
                }
                if (lane.Ship == Owner.GetId() && State == 7 &&
                    (Owner.GetPosition() - waypoint.End).MagnitudeSquared() > range * range)
                {
                    SetState(3);
                }
                break;
            }

            case ContentMessage.CombatState:
            {
                CombatStateMessage combat = (CombatStateMessage)data;
                int type = (int)combat.Type;
                uint attacker = combat.Sender;
                bool involved = attacker == Target || attacker == Owner.GetId() || combat.Receiver == Target ||
                    combat.Receiver == Owner.GetId();

                switch (State)
                {
                    case 4:
                        if (type == 4 || type == 3)
                        {
                            Attackers.Remove(attacker);
                            if (Attackers.Count == 0)
                            {
                                Owner.SetQuiet(false);
                                SetState(LastState);
                            }
                        }
                        else if (type == 0 && involved)
                        {
                            if (!Attackers.Contains(attacker))
                            {
                                Attackers.Add(attacker);
                            }
                        }
                        break;

                    case 2:
                    case 3:
                    case 5:
                    case 7:
                        if (type == 0 && involved)
                        {
                            if (!Attackers.Contains(attacker))
                            {
                                Attackers.Add(attacker);
                            }
                            if (State == 7)
                            {
                                State = 3;
                            }
                            Owner.SetQuiet(true);
                            SetState(4);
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

        if (!StateChanged || Owner.InTradeLane())
        {
            return;
        }

        StateChanged = false;
        DirectiveList directives = new();

        switch (State)
        {
            case 2:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, waypoint.Start, 500.0f, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case 3:
                Owner.CancelDirectives();
                break;

            case 5:
            {
                NpcGuideDirective? guideDirective = (NpcGuideDirective?)NpcDirective.Create(NpcDirectiveType.Guide);
                guideDirective.Setup(Target, Offset, JoinPoint, 500.0f, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case 6:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, waypoint.End, 500.0f, Lead, true);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }

            case 7:
            {
                SystemInfo? system = Owner.GetSystem();
                if (system != null)
                {
                    List<TradeLaneRing> rings = new();
                    system.GetTradeLane(waypoint.EndRing, rings);
                    TradeLaneRing ring = LaneRingFinder.FindNearestRing(Owner.GetPosition(), rings, null);

                    NpcDockDirective? dock = (NpcDockDirective?)NpcDirective.Create(NpcDirectiveType.Dock);
                    dock.SetTarget(ring.Ring, waypoint.EndRing);
                    Directive = dock;
                    directives.Add(Directive);
                }
                break;
            }

            case 8:
            {
                SystemInfo? system = Owner.GetSystem();
                if (system != null)
                {
                    RoutePlanning.PlanRoute(system, Owner.GetPosition(), JoinPoint, directives, Radius);
                }
                break;
            }

            case 10:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Guide, out NpcGuideDirective guideDirective, Priority);
                guideDirective.Setup(Target, Offset, Destination, Radius, Lead, false);
                Directive = guideDirective;
                directives.Add(Directive);
                break;
            }
        }

        Owner.SetDirectives(directives, (ShipAi.DirectivePriority)0);
    }

    internal const float GuideRange = 1500.0f;
    internal const float WaypointRange = 1500.0f;
    internal const float LaneEntryRange = 3000.0f;
    internal const float CommandInterval = 30.0f;

    internal static void PlanGuideWaypoints(SystemInfo? system, in Vector origin, in Vector destination, List<GuideWaypoint> waypoints)
    {
        waypoints.Clear();
        RoutePlanning.PlanWaypoints(system, origin, destination, waypoints, 1000.0f);
    }

    internal static void SayGuideLine(NpcShip? owner, uint target, string? line)
    {
        uint voice = 0;
        SpaceObjects.GetVoiceId(owner.GetId(), ref voice);

        SystemInfo? system = owner.GetSystem();
        if (system != null)
        {
            if (GcsLineParts.GetLineVariant(line, "-", voice, out string text))
            {
                system.SendComm(owner.GetId(), target, GameApi.GetNicknameId(text), 0, 0, null, 0.5f);
            }
        }
    }
}
