
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CNudgeEngine_cpp;

public partial class CNudgeEngine
{
    public CNudgeEngine()
    {
        owner = null;
        active = false;
        nudgeVec = new Vector(0.0f, 0.0f, 0.0f);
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

    public void SetNudgeVec(in Vector nudge)
    {
        if (nudgeVec.Equal(nudge, NUDGE_CHANGE_THRESHOLD))
        {
            return;
        }
        ((PhySys.Controller)this).wakeup();
        float length = nudge.Magnitude();
        nudgeVec = nudge;
        if (length > 1.0)
        {
            nudgeVec *= 1.0f / length;
        }
    }

    public virtual void simulate(float delta)
    {
        if (IsActive() && nudgeVec.MagnitudeSquared() != 0.0f)
        {
            Vector force = owner!.get_transform().Rotate(nudgeVec);
            force *= owner.shiparch()!.nudgeForce;
            ((PhySys.Controller)this).push(force, delta);
        }
    }
}

internal static partial class CNudgeEngine_cpp
{
}
