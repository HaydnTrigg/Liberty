namespace Liberty.Game.Common.Ai;

public class StopIdea : BaseIdea
{
    public override bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        return true;
    }

    public override int Update(float deltaTime)
    {
        return 0;
    }

    public override void Stop()
    {
    }
}
