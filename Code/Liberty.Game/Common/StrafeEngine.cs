using System;

namespace Liberty.Game.Common;

public class StrafeEngine : ISwitchableController
{
    protected virtual void Destruct()
    {
        ISwitchableController.Destruct(this);
        ControllerState.Delete();
    }

    public void Delete() => Destruct();

    public StrafeDirection GetStrafe()
    {
        return Direction;
    }

    public readonly Ship Owner;

    public StrafeDirection Direction;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public StrafeEngine(Ship owner)
    {
        Owner = owner;
    }

    public virtual void EnableController()
    {
        ((ISwitchableController)this).ControlObject(Owner);
    }

    public void SetStrafe(StrafeDirection direction)
    {
        if (direction != Direction)
        {
            Direction = direction;
            if (Direction != StrafeDirection.None)
            {
                ((PhysicsSystem.IController)this).Wakeup();
            }
        }
    }

    public virtual void Simulate(float delta)
    {
        if (Direction == StrafeDirection.None)
        {
            return;
        }
        Ship ship = Owner;
        float usage = ship.ShipArchetype().StrafePowerUsage * delta;
        float power = ship.ThrustPower;
        if (usage > power)
        {
            Direction = StrafeDirection.None;
            return;
        }
        ship.ThrustPower = power - usage;

        Vector force = default;
        switch (Direction)
        {
            case StrafeDirection.Left:
                force = -ship.GetOrientation().GetI();
                break;
            case StrafeDirection.Right:
                force = ship.GetOrientation().GetI();
                break;
            case StrafeDirection.Up:
                force = ship.GetOrientation().GetJ();
                break;
            case StrafeDirection.Down:
                force = -ship.GetOrientation().GetJ();
                break;
            default:
                Log.Error("No strafe direction!");
                return;
        }
        force *= ship.ShipArchetype().StrafeForce;
        ((PhysicsSystem.IController)this).Push(force, delta);
    }
}
