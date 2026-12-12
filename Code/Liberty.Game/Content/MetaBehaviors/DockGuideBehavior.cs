using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class DockGuideBehavior : GotoGuideBehavior
{
    public void SetDockState(int state)
    {
        if (this.State != state)
        {
            LastState = this.State;
            this.State = state;
            DockStateChanged = true;
        }
    }

    public uint DockTarget;
    public bool DockStateChanged;
    public bool DockingStarted;

    public new DockGuideBehavior Clone()
    {
        return new DockGuideBehavior(this);
    }

    public DockGuideBehavior(DockGuideDefinition? definition) : base(definition)
    {
        DockTarget = definition.DockTarget;
        DockStateChanged = false;
        DockingStarted = false;

        RefreshOwn();
        if (Owner != null)
        {
            SystemInfo? system = Owner.GetSystem();
            if (system != null)
            {
                GotoGuideBehavior.PlanGuideWaypoints(system, Owner.GetPosition(), Destination, Waypoints);
            }
        }
    }

    protected DockGuideBehavior(DockGuideBehavior other) : base(other)
    {
        DockTarget = other.DockTarget;
        DockStateChanged = other.DockStateChanged;
        DockingStarted = false;

        RefreshOwn();
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Refresh()
    {
        RefreshOwn();
    }

    private void RefreshOwn()
    {
        Matrix3 orientation = default;

        base.Refresh();
        SpaceObjects.GetLocation(DockTarget, ref Destination, ref orientation);
    }

    public override void HandleEvent(int @event, object? data)
    {
        switch (@event)
        {
            case (int)ControllerMessage.Heartbeat:
                switch (State)
                {
                    case 13:
                        Done = true;
                        break;

                    case 10:
                        DockingStarted = true;
                        Done = false;
                        SetDockState(12);
                        break;

                    default:
                        if (!DockingStarted)
                        {
                            base.HandleEvent(@event, data);
                        }
                        break;
                }
                break;

            case (int)ControllerMessage.Docked:
                if (State != 12)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(@event, data);
                    }
                }
                else
                {
                    DockedMessage dock = (DockedMessage)data;
                    ObjectType type = ObjectType.None;
                    if (dock.Ship == Owner.GetId() && SpaceObjects.GetType(DockTarget, ref type))
                    {
                        uint @base = 0;
                        SpaceObjects.GetDockingTarget(DockTarget, ref @base);
                        if (((type & ObjectType.Station) != 0 && !NicknameId.IsNull(dock.Target) && @base == dock.Target) ||
                            ((type & ObjectType.DockingRing) != 0 && DockTarget == dock.Host))
                        {
                            SetDockState(13);
                        }
                    }
                }
                break;

            case (int)ControllerMessage.JumpOut:
                if (State != 12)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(@event, data);
                    }
                }
                else
                {
                    JumpOutMessage jump = (JumpOutMessage)data;
                    ObjectType type = ObjectType.None;
                    if (jump.Ship == Owner.GetId() && SpaceObjects.GetType(DockTarget, ref type) &&
                        (type & ObjectType.Gates) != 0 && DockTarget == jump.Gate)
                    {
                        SetDockState(13);
                    }
                }
                break;

            case (int)ControllerMessage.TradelaneEnter:
                if (State != 12)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(@event, data);
                    }
                }
                else
                {
                    TradelaneMessage lane = (TradelaneMessage)data;
                    if (lane.Ship == Owner.GetId() && lane.FirstRing == DockTarget)
                    {
                        SetDockState(13);
                    }
                }
                break;

            default:
                if (!DockingStarted)
                {
                    base.HandleEvent(@event, data);
                }
                break;
        }

        if (DockStateChanged)
        {
            Apply();
        }
    }

    public override void Apply()
    {
        if (!DockingStarted)
        {
            base.Apply();
        }

        if (DockStateChanged && !Owner.InTradeLane())
        {
            if (State == 12)
            {
                DirectiveList directives = new();
                NpcDockDirective? dock = (NpcDockDirective?)NpcDirective.Create(NpcDirectiveType.Dock);
                dock.SetTarget(DockTarget, ObjectIds.All);
                Directive = dock;
                directives.Add(Directive);
                Owner.SetDirectives(directives, (ShipAi.DirectivePriority)0);
            }
            DockStateChanged = false;
        }
    }
}
