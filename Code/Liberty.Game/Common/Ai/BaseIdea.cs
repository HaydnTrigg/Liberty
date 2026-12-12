namespace Liberty.Game.Common.Ai;

public abstract class BaseIdea
{
    public BaseIdea()
    {
        Owner = null;
        Pilot = null;
        Initialized = false;
    }

    public virtual bool Initialize(SpaceObject? ship, PilotState? pilotState, BehaviorManager? manager)
    {
        if (ship == null || pilotState == null)
        {
            return false;
        }
        Owner = ship;
        Pilot = pilotState;
        Manager = manager;
        Initialized = true;
        return true;
    }

    public abstract int Update(float deltaTime);

    public virtual void UpdateCruise()
    {
    }

    public abstract void Stop();

    public SpaceObject? Owner;
    public PilotState? Pilot;
    public BehaviorManager? Manager;
    public bool Initialized;

    public void SetTargetObject(uint id)
    {
        Manager.PathfindManager.Target = id;
    }
}
