using System.Collections.Generic;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class ApproachTask : BehaviorTask
{
    public ApproachTask(NpcShip? owner, in Vector position, float radius) : base(owner)
    {
        State = ApproachState.Start;
        this.Position = position;
        this.Radius = radius;
    }

    protected ApproachTask(ApproachTask other) : base(other)
    {
        State = other.State;
        Position = other.Position;
        Radius = other.Radius;
    }

    public BehaviorTaskStatus GetStatus()
    {
        return State == ApproachState.Done ? BehaviorTaskStatus.Done : BehaviorTaskStatus.Running;
    }

    public ApproachState State;
    public Vector Position;
    public float Radius;

    public new ApproachTask Clone()
    {
        return new ApproachTask(this);
    }

    public override BehaviorTask CloneTask()
    {
        return Clone();
    }

    public override BehaviorTaskStatus Update(DirectiveList directives)
    {
        for (;;)
        {
            switch (State)
            {
                case ApproachState.Start:
                    RoutePlanning.PlanRoute(RequiredOwner.RequiredSystem, RequiredOwner.GetPosition(), Position, directives, Radius);
                    if (directives.Count == 0)
                    {
                        State = ApproachState.Done;
                    }
                    else
                    {
                        State = directives[0].GetDirectiveType() == NpcDirectiveType.Dock ? ApproachState.Docking : ApproachState.Flying;
                    }
                    break;

                case ApproachState.Flying:
                {
                    Vector from = default;
                    NpcDirective current = RequiredOwner.RequiredCurrent;
                    if (current.GetDirectiveType() == NpcDirectiveType.GotoPosition)
                    {
                        from = ((NpcGotoDirective)current).Operation.Position;
                    }
                    else
                    {
                        from = RequiredOwner.GetPosition();
                    }

                    RoutePlanning.PlanRoute(RequiredOwner.RequiredSystem, from, Position, directives, Radius);
                    if (directives.Count == 0)
                    {
                        State = ApproachState.Done;
                    }
                    else
                    {
                        switch (directives[0].GetDirectiveType())
                        {
                            case NpcDirectiveType.GotoPosition:
                                State = ApproachState.Flying;
                                break;

                            case NpcDirectiveType.Dock:
                                State = ApproachState.Docking;
                                break;
                        }
                    }
                    break;
                }

                case ApproachState.Docking:
                    State = ApproachState.Regrouping;
                    continue;

                case ApproachState.Regrouping:
                    if (WaitForFollowers(directives))
                    {
                        break;
                    }
                    State = ApproachState.Flying;
                    continue;

                case ApproachState.Done:
                    break;

                default:
                    continue;
            }

            return GetStatus();
        }
    }

    public bool WaitForFollowers(DirectiveList directives)
    {
        List<NpcDirectives> group = NpcGroups.CollectFollowers(RequiredOwner.Leader);

        foreach (NpcDirectives ship in group)
        {
            if (ship.GetId() != RequiredOwner.GetId() && ship.InTradeLane())
            {
                NpcDirective.CreateWithPriority(NpcDirectiveType.Delay, out NpcDelayDirective delay, ShipAi.DirectivePriority.MayFight);
                delay.SetDelay(1.0f);
                directives.Add(delay);
                return true;
            }
        }
        return false;
    }
}
