namespace Liberty.Game.Common.Ai;

public class AfterburnerIdea : BaseIdea
{
    public AfterburnerIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
    }

    public override IdeaStatus Update(float deltaTime)
    {
        Pilot.Thrust.EngageAfterburner(true);
        Pilot.Thrust.SetThrottle(1.0f, ThrottleType.Engine);
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
        Pilot.Thrust.EngageAfterburner(false);
    }
}
