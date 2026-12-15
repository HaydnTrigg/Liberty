using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class DockGuideBehavior : GotoGuideBehavior
{
    public void SetDockState(GuideState state)
    {
        if (this.State != state)
        {
            LastState = this.State;
            this.State = state;
            DockStateChanged = true;
        }
    }

    public ObjectId DockTarget;
    public bool DockStateChanged;
    public bool DockingStarted;

    public new DockGuideBehavior Clone()
    {
        return new DockGuideBehavior(this);
    }

    public DockGuideBehavior(DockGuideDefinition definition) : base(definition)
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

    public override void HandleEvent(ControllerMessage message)
    {
        switch (message)
        {
            case HeartbeatMessage:
                switch (State)
                {
                    case GuideState.Docked:
                        Done = true;
                        break;

                    case GuideState.AtDestination:
                        DockingStarted = true;
                        Done = false;
                        SetDockState(GuideState.Docking);
                        break;

                    default:
                        if (!DockingStarted)
                        {
                            base.HandleEvent(message);
                        }
                        break;
                }
                break;

            case DockedMessage dock:
                if (State != GuideState.Docking)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(message);
                    }
                }
                else
                {
                    ObjectType type = ObjectType.None;
                    if (dock.Ship == RequiredOwner.GetId() && SpaceObjects.GetType(DockTarget, ref type))
                    {
                        BaseId @base = BaseId.None;
                        SpaceObjects.GetDockingTarget(DockTarget, ref @base);
                        if ((type == ObjectType.Station && dock.Target.IsValid && @base == dock.Target) ||
                            (type == ObjectType.DockingRing && DockTarget == dock.Host))
                        {
                            SetDockState(GuideState.Docked);
                        }
                    }
                }
                break;

            case JumpOutMessage jump:
                if (State != GuideState.Docking)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(message);
                    }
                }
                else
                {
                    ObjectType type = ObjectType.None;
                    if (jump.Ship == RequiredOwner.GetId() && SpaceObjects.GetType(DockTarget, ref type) &&
                        type.IsGate && DockTarget == jump.Gate)
                    {
                        SetDockState(GuideState.Docked);
                    }
                }
                break;

            case TradelaneEnterMessage lane:
                if (State != GuideState.Docking)
                {
                    if (!DockingStarted)
                    {
                        base.HandleEvent(message);
                    }
                }
                else
                {
                    if (lane.Ship == RequiredOwner.GetId() && lane.FirstRing == DockTarget)
                    {
                        SetDockState(GuideState.Docked);
                    }
                }
                break;

            default:
                if (!DockingStarted)
                {
                    base.HandleEvent(message);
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

        if (DockStateChanged && !RequiredOwner.InTradeLane())
        {
            if (State == GuideState.Docking)
            {
                DirectiveList directives = new();
                NpcDockDirective dock = (NpcDockDirective)NpcDirective.Require(NpcDirectiveType.Dock);
                dock.SetTarget(DockTarget, ObjectId.None);
                Directive = dock;
                directives.Add(Directive);
                RequiredOwner.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
            }
            DockStateChanged = false;
        }
    }
}
