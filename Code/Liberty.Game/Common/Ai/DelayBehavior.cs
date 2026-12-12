namespace Liberty.Game.Common.Ai;

public class DelayBehavior : Behavior
{
    public IdleIdea Idle = new();
    public float Delay;
    public float Elapsed;

    public DelayBehavior() : base()
    {
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Idle.Initialize(Owner, Pilot, manager);
            Delay = 0.0f;
            Elapsed = 0.0f;
        }
        return initialized;
    }

    public override void Activate()
    {
        base.Activate();
        Elapsed = 0.0f;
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
        Elapsed += DeltaTime;
        if (Elapsed > Delay)
        {
            Elapsed = -100000000.0f;
            Manager.SetBehaviorResult(20);
        }
        return Result = 1;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
    {
        ShipAi.DelayDirective delayDirective = (ShipAi.DelayDirective)directive;
        Elapsed = Delay = delayDirective.Time;
        Directed = true;
        return true;
    }
}
