namespace Liberty.Game.Common.Ai;

public class NullBehavior : Behavior
{
    public NullBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
    }

    public override void Activate()
    {
    }

    public override void Deactivate()
    {
    }

    public override EvaluateResult Evaluate()
    {
        return EvaluateResult.Allowed;
    }

    public override BehaviorStatus Update()
    {
        return BehaviorStatus.Finished;
    }
}
