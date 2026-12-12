using System.Collections.Generic;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class PatrolBehavior : RouteBehavior
{
    public override void DirectiveEvent()
    {
        Apply();
    }

    public bool ScanActive()
    {
        return ScanEnabled ? Underway : false;
    }

    public bool Underway;
    public bool ScanEnabled;
    public int State;
    public PathTask? Path;
    public ScanTask? Scan;

    public new PatrolBehavior Clone()
    {
        return new PatrolBehavior(this);
    }

    public PatrolBehavior(MetaBehaviorParameters? parameters) : base(parameters)
    {
        Underway = true;
        ScanEnabled = true;
        State = 0;

        Path = new PathTask(parameters);
        Scan = new ScanTask(parameters.Owner);
        ShipQueue.AddGuidedShip(Owner);
    }

    protected PatrolBehavior(PatrolBehavior other) : base(other)
    {
        Underway = other.Underway;
        ScanEnabled = other.ScanEnabled;
        State = other.State;

        Path = other.Path != null ? (PathTask)other.Path.CloneTask() : null;
        Scan = other.Scan != null ? (ScanTask)other.Scan.CloneTask() : null;
    }

    protected override void Destruct()
    {
        if (Owner != null)
        {
            ShipQueue.RemoveGuidedShip(Owner);
        }
        Path?.Delete();
        Scan?.Delete();
        base.Destruct();
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Reset()
    {
        State = 0;
    }

    public override void SetOwner(NpcShip? owner)
    {
        if (this.Owner != null)
        {
            ShipQueue.RemoveGuidedShip(this.Owner);
        }
        this.Owner = owner;
        Path.SetOwner(owner);
        Scan.SetOwner(owner);
        if (this.Owner != null)
        {
            ShipQueue.AddGuidedShip(this.Owner);
        }
    }

    public override void ScanStateChange(bool enable)
    {
        ScanEnabled = enable;
        Scan.SetEnabled(enable && Underway);
    }

    public override void HandleEvent(int @event, object? data)
    {
        int status = Scan.GetStatus();
        int result = Scan.HandleEvent(@event, data);

        if (result == 1)
        {
            State = 5;
            Apply();
        }
        else if (status != result)
        {
            State = 1;
            Apply();
        }
    }

    public override void Apply()
    {
        bool done = false;

        while (!done)
        {
            switch (State)
            {
                case 0:
                    State = 1;
                    break;

                case 1:
                {
                    DirectiveList directives = new();
                    if (Path.Update(directives) == 3)
                    {
                        State = 2;
                    }
                    else
                    {
                        Owner.SetDirectives(directives, (ShipAi.DirectivePriority)0);
                        done = true;
                    }
                    break;
                }

                case 5:
                {
                    DirectiveList directives = new();
                    if (Scan.Update(directives) == 1)
                    {
                        if (directives.Count != 0)
                        {
                            Owner.SetDirectives(directives, (ShipAi.DirectivePriority)0);
                        }
                        done = true;
                    }
                    else
                    {
                        State = 1;
                    }
                    break;
                }

                case 2:
                    Underway = false;
                    Scan.SetEnabled(ScanActive());
                    Dock();
                    State = 3;
                    done = true;
                    break;

                case 3:
                {
                    uint target = 0;
                    uint index = 0;
                    if (!DockRequests.FindDockReservation(Owner.GetId(), ref target, ref index))
                    {
                        ReverseRoute();
                        State = 1;
                    }
                    else
                    {
                        Wait();
                        State = 4;
                        done = true;
                    }
                    break;
                }

                case 4:
                {
                    Launch();
                    ReverseRoute();

                    List<int> points = new();
                    Path.Path.GetObjectPoints(Destination, points);
                    int count = points.Count;
                    Path.Turn(count != 0 ? points[GameRandom.Next(count)] : Path.EndPointIndex);

                    State = 1;
                    Underway = true;
                    Scan.SetEnabled(ScanActive());
                    done = true;
                    break;
                }
            }
        }
    }

    public override bool GetDestination(ref int kind, ref Vector position, ref uint objectId, ref float radius)
    {
        if (!Path.GetDestination(ref kind, ref position, ref objectId, ref radius))
        {
            kind = 2;
            objectId = Destination;
        }
        return true;
    }

    public override int GetWaypointsLeft()
    {
        return Path.GetPointsLeft();
    }
}
