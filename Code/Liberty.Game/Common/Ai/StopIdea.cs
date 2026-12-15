namespace Liberty.Game.Common.Ai;

public class StopIdea : BaseIdea
{
    public StopIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
    }

    public override IdeaStatus Update(float deltaTime)
    {
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
    }
}
