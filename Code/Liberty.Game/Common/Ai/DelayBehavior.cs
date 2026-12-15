namespace Liberty.Game.Common.Ai;

public class DelayBehavior : Behavior
{
    public readonly IdleIdea Idle;
    public float Delay;
    public float Elapsed;

    public DelayBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Idle = new(owner, pilot, manager);
        Delay = 0.0f;
        Elapsed = 0.0f;
    }

    public override void Activate()
    {
        base.Activate();
        Elapsed = 0.0f;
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
        Elapsed += DeltaTime;
        if (Elapsed > Delay)
        {
            Elapsed = -100000000.0f;
            Manager.SetBehaviorResult(BehaviorType.Delay);
        }
        return Result = BehaviorStatus.Running;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        ShipAi.DelayDirective delayDirective = (ShipAi.DelayDirective)directive;
        Elapsed = Delay = delayDirective.Time;
        Directed = true;
        return true;
    }
}
