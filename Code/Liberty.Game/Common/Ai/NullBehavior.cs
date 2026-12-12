namespace Liberty.Game.Common.Ai;

public class NullBehavior : Behavior
{
    public NullBehavior() : base()
    {
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        return true;
    }

    public override void Activate()
    {
    }

    public override void Deactivate()
    {
    }

    public override int Evaluate()
    {
        return 1;
    }

    public override int Update()
    {
        return 2;
    }
}
