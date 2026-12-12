namespace Liberty.Game.Common.Ai;

public class DrasticEvadeBehavior : Behavior
{
    public override bool Initialize(SpaceObject? owner, BehaviorManager? manager, PilotState? state)
    {
        return base.Initialize(owner, manager, state);
    }

    public float ElapsedTime;
    private const float Duration = 4.0f;

    public override int Evaluate()
    {
        return Directed ? 0 : 2;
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

    public override int Update()
    {
        ElapsedTime += DeltaTime;
        Owner.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        return Result = ElapsedTime < Duration ? 1 : 2;
    }
}
