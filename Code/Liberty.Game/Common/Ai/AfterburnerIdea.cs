namespace Liberty.Game.Common.Ai;

public class AfterburnerIdea : BaseIdea
{
    public AfterburnerIdea()
    {
    }

    public override bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        return base.Initialize(ship, pilotState, manager);
    }

    public override int Update(float deltaTime)
    {
        if (Owner == null)
        {
            return 3;
        }
        Pilot.Thrust.EngageAfterburner(true);
        Pilot.Thrust.SetThrottle(1.0f, ThrustManager.EngineThrottle);
        return 0;
    }

    public override void Stop()
    {
        Pilot.Thrust.EngageAfterburner(false);
    }
}
