namespace Liberty.Game.Common.Ai;

public class DrasticEvadeBehavior : Behavior
{
    public DrasticEvadeBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
    }

    public float ElapsedTime;
    private const float Duration = 4.0f;

    public override EvaluateResult Evaluate()
    {
        return Directed ? EvaluateResult.Required : EvaluateResult.Refused;
    }

    public override void Activate()
    {
        base.Activate();
        ElapsedTime = 0.0f;
    }

    public override void Deactivate()
    {
        base.Deactivate();
        Directed = true;
    }

    public override BehaviorStatus Update()
    {
        ElapsedTime += DeltaTime;
        Owner.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        return Result = ElapsedTime < Duration ? BehaviorStatus.Running : BehaviorStatus.Finished;
    }
}
