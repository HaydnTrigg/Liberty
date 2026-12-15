namespace Liberty.Game.Common.Ai;

public class IdleIdea : BaseIdea
{
    public IdleIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager) : base(owner, pilot, manager)
    {
    }

    public override IdeaStatus Update(float deltaTime)
    {
        Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Cruise);
        Pilot.Thrust.SetThrottle(0.0f, ThrottleType.Engine);
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetStrafeDirection(StrafeDirection.None);
        Pilot.Thrust.EngageAfterburner(false);
        return IdeaStatus.Running;
    }

    public override void Stop()
    {
    }
}
