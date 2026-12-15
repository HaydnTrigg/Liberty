namespace Liberty.Game.Common.Ai;

public class IdleBehavior : Behavior
{
    public readonly IdleIdea Idle;

    public IdleBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Idle = new(owner, pilot, manager);
    }

    public override void Activate()
    {
        base.Activate();
    }

    public override void Deactivate()
    {
        Idle.Stop();
        base.Deactivate();
    }

    public override EvaluateResult Evaluate()
    {
        return EvaluateResult.Allowed;
    }

    public override BehaviorStatus Update()
    {
        Idle.Update(DeltaTime);
        return Result = BehaviorStatus.Running;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        Directed = true;
        return true;
    }
}
