namespace Liberty.Game.Common.Ai;

public abstract class BaseIdea
{
    protected BaseIdea(SpaceObject owner, PilotState pilot, BehaviorManager manager)
    {
        Owner = owner;
        Pilot = pilot;
        Manager = manager;
    }

    public abstract IdeaStatus Update(float deltaTime);

    public virtual void UpdateCruise()
    {
    }

    public abstract void Stop();

    public readonly SpaceObject Owner;
    public readonly PilotState Pilot;
    public readonly BehaviorManager Manager;

    public void SetTargetObject(ObjectId id)
    {
        Manager.PathfindManager.Target = id;
    }
}
