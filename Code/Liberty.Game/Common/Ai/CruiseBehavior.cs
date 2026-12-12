namespace Liberty.Game.Common.Ai;

public class CruiseBehavior : Behavior
{
    public override bool Initialize(SpaceObject? owner, BehaviorManager? manager, PilotState? state)
    {
        return base.Initialize(owner, manager, state);
    }

    public CruiseBehavior() : base()
    {
    }

    public override void Activate()
    {
        base.Activate();
        Pilot.Thrust.EngageCruise(true);
    }

    public override void Deactivate()
    {
        Pilot.Thrust.EngageCruise(false);
        base.Deactivate();
    }

    public override int Evaluate()
    {
        return 1;
    }

    public override int EvaluateForPlayer()
    {
        return 1;
    }

    public override int Update()
    {
        if (Owner == null)
        {
            return Result = 3;
        }
        return Result = 1;
    }
}
