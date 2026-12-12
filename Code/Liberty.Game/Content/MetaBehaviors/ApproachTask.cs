using System.Collections.Generic;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class ApproachTask : BehaviorTask
{
    public ApproachTask(NpcShip? owner, in Vector position, float radius) : base(owner)
    {
        State = 0;
        this.Position = position;
        this.Radius = radius;
    }

    protected ApproachTask(ApproachTask other) : base(other)
    {
        State = other.State;
        Position = other.Position;
        Radius = other.Radius;
    }

    public int GetStatus()
    {
        return State == 4 ? 3 : 1;
    }

    public int State;
    public Vector Position;
    public float Radius;

    public new ApproachTask Clone()
    {
        return new ApproachTask(this);
    }

    public override BehaviorTask? CloneTask()
    {
        return Clone();
    }

    public override int Update(DirectiveList directives)
    {
        for (;;)
        {
            switch (State)
            {
                case 0:
                    RoutePlanning.PlanRoute(Owner.GetSystem(), Owner.GetPosition(), Position, directives, Radius);
                    if (directives.Count == 0)
                    {
                        State = 4;
                    }
                    else
                    {
                        State = directives[0].GetDirectiveType() == NpcDirectiveType.Dock ? 2 : 1;
                    }
                    break;

                case 1:
                {
                    Vector from = default;
                    NpcDirective? current = Owner.GetCurrent();
                    if (current.GetDirectiveType() == NpcDirectiveType.GotoPosition)
                    {
                        from = ((NpcGotoDirective)current).Operation.Position;
                    }
                    else
                    {
                        from = Owner.GetPosition();
                    }

                    RoutePlanning.PlanRoute(Owner.GetSystem(), from, Position, directives, Radius);
                    if (directives.Count == 0)
                    {
                        State = 4;
                    }
                    else
                    {
                        switch (directives[0].GetDirectiveType())
                        {
                            case NpcDirectiveType.GotoPosition:
                                State = 1;
                                break;

                            case NpcDirectiveType.Dock:
                                State = 2;
                                break;
                        }
                    }
                    break;
                }

                case 2:
                    State = 3;
                    continue;

                case 3:
                    if (WaitForFollowers(directives))
                    {
                        break;
                    }
                    State = 1;
                    continue;

                case 4:
                    break;

                default:
                    continue;
            }

            return GetStatus();
        }
    }

    public bool WaitForFollowers(DirectiveList directives)
    {
        List<NpcDirectives?> group = NpcGroups.CollectFollowers(Owner.Leader);

        foreach (NpcDirectives? ship in group)
        {
            if (ship.GetId() != Owner.GetId() && ship.InTradeLane())
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective delay, 1);
                delay.SetDelay(1.0f);
                directives.Add(delay);
                return true;
            }
        }
        return false;
    }
}
