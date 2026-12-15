using System;

namespace Liberty.Game.Common;

public class JumpIn : ObjectAction, PhysicsSystem.IController
{
    private const float ArrivalSpeed = 2000.0f;

    public JumpIn(SpaceObject? @object, in Vector position, in Matrix3 orientation, float jumpDuration)
    {
        Ship.Set(@object);
        Done = false;
        Ship ship = Jumping;
        Destination.Translation = position;
        Destination.Orientation = orientation;
        StartDistance = jumpDuration * ArrivalSpeed;
        Duration = jumpDuration;
        ElapsedTime = 0.0f;
        ship.EnableCollisions(false);
        ship.SetThrottle(0.0f);
        ship.BeamObject(position, orientation, false);
        PhysicsSystem.IController.Register(this, ship);
    }

    protected override void Destruct()
    {
        if (Ship.Get() is { } jumper)
        {
            GameObject? @object = Liberty.Game.Common.Ship.ObjectOf(jumper);
            if (@object != null)
            {
                @object.EnableCollisions(true);
            }
        }
        PhysicsSystem.IController.UnRegister(this);
        Ship.Delete();
        ControllerState.Delete();
        base.Destruct();
    }

    public override string? GetId()
    {
        return "JumpIn";
    }

    public override bool Update(float delta)
    {
        if (!Done)
        {
            ((PhysicsSystem.IController)this).Wakeup();
        }
        return !Done;
    }

    public Watcher<SpaceObject> Ship = new();

    private SpaceObject RequiredShip => Ship.Get() ?? throw new InvalidOperationException("The jumping ship is gone.");

    private Liberty.Game.Common.Ship Jumping => (Liberty.Game.Common.Ship)RequiredShip.RequiredCommonObject;
    public float ElapsedTime;
    public float Duration;
    public float StartDistance;
    public Transform Destination = Transform.Identity;
    public bool Done;

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public virtual void Simulate(float delta)
    {
        if (Ship.Get() == null)
        {
            Done = true;
            return;
        }

        Ship ship = Jumping;
        ElapsedTime += delta;
        if (ElapsedTime >= Duration)
        {
            Done = true;
            ship.BeamObject(Destination.Translation, Destination.Orientation, false);
            ship.SetThrottle(0.0f);
            SpaceObjectDatabase? database = ship.GetObjectDatabase();
            if (database != null)
            {
                Universe.StarSystem? system = database.GetSystem();
                if (system != null)
                {
                    RequiredShip.ReportJumpInComplete(system.GetId());
                }
            }
        }
        else
        {
            float left = (Duration - ElapsedTime) / Duration;
            left *= left;
            if (left > 1.0f)
            {
                left = 1.0f;
            }
            else if (left < 0.0f)
            {
                left = 0.0f;
            }
            left *= StartDistance;
            ship.BeamObject(Destination.Orientation.GetK() * left + Destination.Translation, Destination.Orientation, false);
        }
    }
}
