namespace Liberty.Game.Common.Ai;

public class IdleBehavior : Behavior
{
    public IdleIdea Idle = new();

    public IdleBehavior() : base()
    {
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Idle.Initialize(Owner, Pilot, manager);
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
    }

    public override void Deactivate()
    {
        Idle.Stop();
        base.Deactivate();
    }

    public override int Evaluate()
    {
        return 1;
    }

    public override int Update()
    {
        if (Owner == null)
        {
            return Result = 3;
        }
        Idle.Update(DeltaTime);
        return Result = 1;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        Directed = true;
        return true;
    }
}
