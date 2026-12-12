using Liberty.Game.Content.Directives;

namespace Liberty.Game.Content.MetaBehaviors;

public class PathTask : BehaviorTask
{
    public PathTask(MetaBehaviorParameters? parameters) : base(parameters.Owner)
    {
        Path = parameters.Route.Patrol.Path;
        Direction = parameters.Route.Patrol.PathDirection;
        TargetPointIndex = parameters.Route.Patrol.PathStart;
        EndPointIndex = parameters.Route.Patrol.PathEnd;
        State = 1;
    }

    public void Turn(int endPointIndex)
    {
        this.EndPointIndex = endPointIndex;
        State = 1;
        if (!Path.Loop)
        {
            Direction = -Direction;
        }
    }

    public SystemPatrolPath? Path;
    public int Direction;
    public int TargetPointIndex;
    public int EndPointIndex;
    public int State;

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

    public override BehaviorTask? CloneTask()
    {
        return Clone();
    }

    public int GetStatus()
    {
        switch (State)
        {
            case 1:
            case 2:
                return 1;

            case 4:
                return 3;
        }
        return 2;
    }

    public bool GetDestination(ref int kind, ref Vector position, ref uint objectId, ref float radius)
    {
        radius = PathPointRadius;
        if (State != 1 && State != 2 && State != 3)
        {
            return false;
        }

        State = 3;
        kind = 3;

        Vector delta = Path.Points[TargetPointIndex] - Owner.GetPosition();
        if (delta.MagnitudeSquared() > RouteBehavior.MaxTradeDistanceSquared)
        {
            delta.Normalize();
            position = delta * RouteBehavior.MaxTradeDistance + Owner.GetPosition();
        }
        else
        {
            position = Path.Points[TargetPointIndex];
        }
        return true;
    }

    public int GetPointsLeft()
    {
        if (State != 2 && State != 1)
        {
            return 0;
        }

        int count = Path.Points.Count;
        if (Direction > 0)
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

        int last = Path.Points.Count - 1;
        if (Direction == -1 && TargetPointIndex == 0)
        {
            if (Path.Loop)
            {
                TargetPointIndex = last - 1;
            }
            else
            {
                Direction = 1;
                TargetPointIndex = 1;
            }
        }
        else if (Direction == 1 && TargetPointIndex == last)
        {
            if (Path.Loop)
            {
                TargetPointIndex = 1;
            }
            else
            {
                TargetPointIndex--;
                Direction = -1;
            }
        }
        else
        {
            TargetPointIndex += Direction;
        }
    }

    public override int Update(DirectiveList directives)
    {
        switch (State)
        {
            case 1:
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective gotoDirective, 1);
                gotoDirective.SetTarget(Path.Points[TargetPointIndex], PathPointRadius, -1.0f, 0, false, false);
                gotoDirective.Operation.KeepMoving = true;
                directives.Add(gotoDirective);
                State = 2;
                break;
            }

            case 2:
            {
                NpcDirective? current = Owner.GetCurrent();
                if (current.GetDirectiveType() == NpcDirectiveType.GotoPosition)
                {
                    Vector target = ((NpcGotoDirective)current).Operation.Position;
                    if (TargetPointIndex != EndPointIndex)
                    {
                        if (target.Equal(Path.Points[TargetPointIndex], 1.0f))
                        {
                            NextPoint();
                        }
                    }
                    else if (target.Equal(Path.Points[TargetPointIndex], 1.0f))
                    {
                        State = 4;
                    }
                }

                if (State != 4)
                {
                    NpcDirective.CreateWithPriority(NpcDirectiveType.GotoPosition, out NpcGotoDirective gotoDirective, 1);
                    gotoDirective.SetTarget(Path.Points[TargetPointIndex], PathPointRadius, -1.0f, 0, false, false);
                    gotoDirective.Operation.KeepMoving = true;
                    directives.Add(gotoDirective);
                }
                break;
            }

            case 3:
                State = 2;
                Update(directives);
                break;
        }

        return GetStatus();
    }

    internal const float PathPointRadius = 500.0f;
}
