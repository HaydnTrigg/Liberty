using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Directives;

namespace Liberty.Game.Content.MetaBehaviors;

public class PathTask : BehaviorTask
{
    public PathTask(MetaBehaviorParameters parameters) : base(parameters.Owner)
    {
        Path = parameters.Route.Patrol.Path;
        Direction = parameters.Route.Patrol.PathDirection;
        TargetPointIndex = parameters.Route.Patrol.PathStart;
        EndPointIndex = parameters.Route.Patrol.PathEnd;
        State = PathTaskState.Start;
    }

    public void Turn(int endPointIndex)
    {
        this.EndPointIndex = endPointIndex;
        State = PathTaskState.Start;
        if (!RequiredPath.Loop)
        {
            Direction = (PathDirection)(-(int)Direction);
        }
    }

    public SystemPatrolPath? Path;
    public SystemPatrolPath RequiredPath => Path ?? throw new System.InvalidOperationException("The way has no patrol path.");
    public PathDirection Direction;
    public int TargetPointIndex;
    public int EndPointIndex;
    public PathTaskState State;

    protected PathTask(PathTask other) : base(other.Owner)
    {
        Path = other.Path;
        Direction = other.Direction;
        TargetPointIndex = other.TargetPointIndex;
        EndPointIndex = other.EndPointIndex;
        State = other.State;
    }

    public new PathTask Clone()
    {
        return new PathTask(this);
    }

    public override BehaviorTask CloneTask()
    {
        return Clone();
    }

    public BehaviorTaskStatus GetStatus()
    {
        switch (State)
        {
            case PathTaskState.Start:
            case PathTaskState.Flying:
                return BehaviorTaskStatus.Running;

            case PathTaskState.Done:
                return BehaviorTaskStatus.Done;
        }
        return BehaviorTaskStatus.Unavailable;
    }

    public bool GetDestination(ref FleeDestinationType kind, ref Vector position, ref ObjectId objectId, ref float radius)
    {
        radius = PathPointRadius;
        if (State != PathTaskState.Start && State != PathTaskState.Flying && State != PathTaskState.Diverted)
        {
            return false;
        }

        State = PathTaskState.Diverted;
        kind = FleeDestinationType.Position;

        Vector delta = RequiredPath.Points[TargetPointIndex] - RequiredOwner.GetPosition();
        if (delta.MagnitudeSquared() > RouteBehavior.MaxTradeDistanceSquared)
        {
            delta.Normalize();
            position = delta * RouteBehavior.MaxTradeDistance + RequiredOwner.GetPosition();
        }
        else
        {
            position = RequiredPath.Points[TargetPointIndex];
        }
        return true;
    }

    public int GetPointsLeft()
    {
        if (State != PathTaskState.Flying && State != PathTaskState.Start)
        {
            return 0;
        }

        int count = RequiredPath.Points.Count;
        if (Direction == PathDirection.Forward)
        {
            return TargetPointIndex <= EndPointIndex ? EndPointIndex - TargetPointIndex : EndPointIndex - TargetPointIndex + count + 1;
        }
        return TargetPointIndex >= EndPointIndex ? TargetPointIndex - EndPointIndex : TargetPointIndex - EndPointIndex + count + 1;
    }

    public void NextPoint()
    {
        if (TargetPointIndex == EndPointIndex)
        {
            return;
        }

        int last = RequiredPath.Points.Count - 1;
        if (Direction == PathDirection.Backward && TargetPointIndex == 0)
        {
            if (RequiredPath.Loop)
            {
                TargetPointIndex = last - 1;
            }
            else
            {
                Direction = PathDirection.Forward;
                TargetPointIndex = 1;
            }
        }
        else if (Direction == PathDirection.Forward && TargetPointIndex == last)
        {
            if (RequiredPath.Loop)
            {
                TargetPointIndex = 1;
            }
            else
            {
                TargetPointIndex--;
                Direction = PathDirection.Backward;
            }
        }
        else
        {
            TargetPointIndex += (int)Direction;
        }
    }

    public override BehaviorTaskStatus Update(DirectiveList directives)
    {
        switch (State)
        {
            case PathTaskState.Start:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective gotoDirective, ShipAi.DirectivePriority.MayFight);
                gotoDirective.SetTarget(RequiredPath.Points[TargetPointIndex], PathPointRadius, -1.0f, ObjectId.None, false, false);
                gotoDirective.Operation.KeepMoving = true;
                directives.Add(gotoDirective);
                State = PathTaskState.Flying;
                break;
            }

            case PathTaskState.Flying:
            {
                NpcDirective current = RequiredOwner.RequiredCurrent;
                if (current.GetDirectiveType() == NpcDirectiveType.GotoPosition)
                {
                    Vector target = ((NpcGotoDirective)current).Operation.Position;
                    if (TargetPointIndex != EndPointIndex)
                    {
                        if (target.Equal(RequiredPath.Points[TargetPointIndex], 1.0f))
                        {
                            NextPoint();
                        }
                    }
                    else if (target.Equal(RequiredPath.Points[TargetPointIndex], 1.0f))
                    {
                        State = PathTaskState.Done;
                    }
                }

                if (State != PathTaskState.Done)
                {
                    NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective gotoDirective, ShipAi.DirectivePriority.MayFight);
                    gotoDirective.SetTarget(RequiredPath.Points[TargetPointIndex], PathPointRadius, -1.0f, ObjectId.None, false, false);
                    gotoDirective.Operation.KeepMoving = true;
                    directives.Add(gotoDirective);
                }
                break;
            }

            case PathTaskState.Diverted:
                State = PathTaskState.Flying;
                Update(directives);
                break;
        }

        return GetStatus();
    }

    internal const float PathPointRadius = 500.0f;
}
