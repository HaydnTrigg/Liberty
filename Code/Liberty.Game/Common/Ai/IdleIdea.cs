namespace Liberty.Game.Common.Ai;

public class IdleIdea : BaseIdea
{
    public IdleIdea()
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
        Pilot.Thrust.SetThrottle(0.0f, ThrustManager.CruiseThrottle);
        Pilot.Thrust.SetThrottle(0.0f, ThrustManager.EngineThrottle);
        Pilot.Thrust.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetNudgeVector(new Vector(0.0f, 0.0f, 0.0f));
        Pilot.Thrust.SetStrafeDirection((StrafeDirection)0);
        Pilot.Thrust.EngageAfterburner(false);
        return 0;
    }

    public override void Stop()
    {
    }
}
