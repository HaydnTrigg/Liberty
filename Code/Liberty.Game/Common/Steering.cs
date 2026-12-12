namespace Liberty.Game.Common;

public class Steering : ISwitchableController
{
    protected virtual void Destruct()
    {
        ISwitchableController.Destruct(this);
        ControllerState.Delete();
    }

    public void Delete() => Destruct();

    public ref readonly Vector GetAxisThrottle()
    {
        return ref AxisThrottle;
    }

    public bool IsActive()
    {
        return ((ISwitchableController)this).IsControllerEnabled() && Active;
    }

    protected const float AxisChangeThreshold = 1e-6f;
    public Ship? Owner;
    public bool Active;
    public Vector AxisThrottle;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public Steering()
    {
        Owner = null;
        Active = false;
        AxisThrottle = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void Activate(bool activate)
    {
        Active = activate;
    }

    public void SetOwner(Ship? ship)
    {
        Owner = ship;
    }

    public virtual void EnableController()
    {
        ((ISwitchableController)this).ControlObject(Owner);
    }

    public float GetAxisSteeringTorque(uint axis, float throttle)
    {
        if (!IsActive())
        {
            return 0.0f;
        }
        float torque = 0.0f;
        ref readonly Vector steeringTorque = ref Owner!.ShipArchetype()!.SteeringTorque;
        if (axis == 0)
        {
            torque = steeringTorque.X;
        }
        else if (axis == 1)
        {
            torque = steeringTorque.Y;
        }
        else if (axis == 2)
        {
            torque = steeringTorque.Z;
        }
        return torque * throttle;
    }

    public void SetAxisThrottle(in Vector throttle)
    {
        Vector clamped = new Vector(Clamp(throttle.X, -1.0f, 1.0f), Clamp(throttle.Y, -1.0f, 1.0f), Clamp(throttle.Z, -1.0f, 1.0f));
        if (!AxisThrottle.Equal(clamped, AxisChangeThreshold))
        {
            AxisThrottle = clamped;
            ((PhysicsSystem.IController)this).Wakeup();
        }
    }

    public virtual void Simulate(float delta)
    {
        if (IsActive() && AxisThrottle.MagnitudeSquared() != 0.0f)
        {
            Vector torque = Matrix3.TransposeMultiply(Owner!.GetTransform().Orientation, AxisThrottle);
            ref readonly Vector steeringTorque = ref Owner.ShipArchetype()!.SteeringTorque;
            torque.X *= steeringTorque.X;
            torque.Y *= steeringTorque.Y;
            torque.Z *= steeringTorque.Z;
            ((PhysicsSystem.IController)this).Rotate(Owner.GetTransform().Rotate(torque), delta);
        }
    }

    internal static float Clamp(float value, float low, float high)
    {
        if (value < low)
        {
            return low;
        }
        if (value > high)
        {
            return high;
        }
        return value;
    }
}
