using System.Collections.Generic;
using Liberty.Game.Common.Ai;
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
    public PatrolState State;
    public PathTask Path;
    public ScanTask Scan;

    public new PatrolBehavior Clone()
    {
        return new PatrolBehavior(this);
    }

    public PatrolBehavior(MetaBehaviorParameters parameters) : base(parameters)
    {
        Underway = true;
        ScanEnabled = true;
        State = PatrolState.Start;

        Path = new PathTask(parameters);
        Scan = new ScanTask(parameters.Owner);
        ShipQueue.AddGuidedShip(Owner);
    }

    protected PatrolBehavior(PatrolBehavior other) : base(other)
    {
        Underway = other.Underway;
        ScanEnabled = other.ScanEnabled;
        State = other.State;

        Path = (PathTask)other.Path.CloneTask();
        Scan = (ScanTask)other.Scan.CloneTask();
    }

    protected override void Destruct()
    {
        if (Owner != null)
        {
            ShipQueue.RemoveGuidedShip(Owner);
        }
        Path.Delete();
        Scan.Delete();
        base.Destruct();
    }

    public override MetaBehavior? CloneBehavior()
    {
        return Clone();
    }

    public override void Reset()
    {
        State = PatrolState.Start;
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

    public override void HandleEvent(ControllerMessage message)
    {
        BehaviorTaskStatus status = Scan.GetStatus();
        BehaviorTaskStatus result = Scan.HandleEvent(message);

        if (result == BehaviorTaskStatus.Running)
        {
            State = PatrolState.Scanning;
            Apply();
        }
        else if (status != result)
        {
            State = PatrolState.FlyingPath;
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
                case PatrolState.Start:
                    State = PatrolState.FlyingPath;
                    break;

                case PatrolState.FlyingPath:
                {
                    DirectiveList directives = new();
                    if (Path.Update(directives) == BehaviorTaskStatus.Done)
                    {
                        State = PatrolState.Dock;
                    }
                    else
                    {
                        RequiredOwner.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
                        done = true;
                    }
                    break;
                }

                case PatrolState.Scanning:
                {
                    DirectiveList directives = new();
                    if (Scan.Update(directives) == BehaviorTaskStatus.Running)
                    {
                        if (directives.Count != 0)
                        {
                            RequiredOwner.SetDirectives(directives, ShipAi.DirectivePriority.HoldFire);
                        }
                        done = true;
                    }
                    else
                    {
                        State = PatrolState.FlyingPath;
                    }
                    break;
                }

                case PatrolState.Dock:
                    Underway = false;
                    Scan.SetEnabled(ScanActive());
                    Dock();
                    State = PatrolState.Docking;
                    done = true;
                    break;

                case PatrolState.Docking:
                {
                    ObjectId target = ObjectId.None;
                    uint index = 0;
                    if (!DockRequests.FindDockReservation(RequiredOwner.GetId(), ref target, ref index))
                    {
                        ReverseRoute();
                        State = PatrolState.FlyingPath;
                    }
                    else
                    {
                        Wait();
                        State = PatrolState.Launch;
                        done = true;
                    }
                    break;
                }

                case PatrolState.Launch:
                {
                    Launch();
                    ReverseRoute();

                    List<int> points = new();
                    Path.RequiredPath.GetObjectPoints(Destination, points);
                    int count = points.Count;
                    Path.Turn(count != 0 ? points[GameRandom.Next(count)] : Path.EndPointIndex);

                    State = PatrolState.FlyingPath;
                    Underway = true;
                    Scan.SetEnabled(ScanActive());
                    done = true;
                    break;
                }
            }
        }
    }

    public override bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        if (!Path.GetDestination(ref kind, ref position, ref objectId, ref radius))
        {
            kind = FleeDestinationType.Dock;
            objectId = Destination;
        }
        return true;
    }

    public override int GetWaypointsLeft()
    {
        return Path.GetPointsLeft();
    }
}
