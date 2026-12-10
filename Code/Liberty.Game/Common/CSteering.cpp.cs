
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CSteering_cpp;

public partial class CSteering
{
    public CSteering()
    {
        owner = null;
        active = false;
        axisThrottle = new Vector(0.0f, 0.0f, 0.0f);
    }

    public bool Activate(bool on)
    {
        active = on;
        return on;
    }

    public void SetOwner(CShip? ship)
    {
        owner = ship;
    }

    public virtual bool EnableController()
    {
        return ((CPhysControllerEquip)this).ControlObject(owner);
    }

    public float GetAxisSteeringTorque(uint axis, float throttle)
    {
        if (!IsActive())
        {
            return 0.0f;
        }
        float torque = 0.0f;
        ref readonly Vector steering_torque = ref owner!.shiparch()!.steeringTorque;
        if (axis == 0)
        {
            torque = steering_torque.X;
        }
        else if (axis == 1)
        {
            torque = steering_torque.Y;
        }
        else if (axis == 2)
        {
            torque = steering_torque.Z;
        }
        return torque * throttle;
    }

    public void SetAxisThrottle(in Vector throttle)
    {
        Vector clamped = new Vector(clamp(throttle.X, -1.0f, 1.0f), clamp(throttle.Y, -1.0f, 1.0f), clamp(throttle.Z, -1.0f, 1.0f));
        if (!axisThrottle.Equal(clamped, AXIS_CHANGE_THRESHOLD))
        {
            axisThrottle = clamped;
            ((PhySys.Controller)this).wakeup();
        }
    }

    public virtual void simulate(float delta)
    {
        if (IsActive() && axisThrottle.MagnitudeSquared() != 0.0f)
        {
            Vector torque = Matrix3.TransposeMultiply(owner!.get_transform().Orientation, axisThrottle);
            ref readonly Vector steering_torque = ref owner.shiparch()!.steeringTorque;
            torque.X *= steering_torque.X;
            torque.Y *= steering_torque.Y;
            torque.Z *= steering_torque.Z;
            ((PhySys.Controller)this).rotate(owner.get_transform().Rotate(torque), delta);
        }
    }
}

internal static partial class CSteering_cpp
{
    internal static float clamp(float value, float low, float high)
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
