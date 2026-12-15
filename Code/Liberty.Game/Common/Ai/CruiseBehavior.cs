namespace Liberty.Game.Common.Ai;

public class CruiseBehavior : Behavior
{
    public CruiseBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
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

    public override EvaluateResult Evaluate()
    {
        return EvaluateResult.Allowed;
    }

    public override EvaluateResult EvaluateForPlayer()
    {
        return EvaluateResult.Allowed;
    }

    public override BehaviorStatus Update()
    {
        return Result = BehaviorStatus.Running;
    }
}
