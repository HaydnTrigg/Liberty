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

    public void SetOwner(Ship? ship)
    {
        Owner = ship;
    }

    public Ship? Owner;
    public StrafeDirection Direction;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public StrafeEngine()
    {
        Owner = null;
        Direction = StrafeDirection.None;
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
        Ship? ship = Owner;
        float usage = ship!.ShipArchetype()!.StrafePowerUsage * delta;
        float power = ship.GetThrustPower();
        if (usage > power)
        {
            Direction = StrafeDirection.None;
            return;
        }
        ship.SetThrustPower(power - usage);

        Vector force = default;
        switch (Direction)
        {
            case StrafeDirection.Left:
                force = -Owner!.GetOrientation().GetI();
                break;
            case StrafeDirection.Right:
                force = Owner!.GetOrientation().GetI();
                break;
            case StrafeDirection.Up:
                force = Owner!.GetOrientation().GetJ();
                break;
            case StrafeDirection.Down:
                force = -Owner!.GetOrientation().GetJ();
                break;
            default:
                GameLog.Error("No strafe direction!");
                return;
        }
        force *= Owner!.ShipArchetype()!.StrafeForce;
        ((PhysicsSystem.IController)this).Push(force, delta);
    }
}
