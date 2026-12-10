
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CStrafeEngine_cpp;

public partial class CStrafeEngine
{
    public CStrafeEngine()
    {
        owner = null;
        strafe = (StrafeDir)0;
    }

    public virtual bool EnableController()
    {
        return ((CPhysControllerEquip)this).ControlObject(owner);
    }

    public void SetStrafe(StrafeDir direction)
    {
        if (direction != strafe)
        {
            strafe = direction;
            if ((int)strafe != 0)
            {
                ((PhySys.Controller)this).wakeup();
            }
        }
    }

    public virtual void simulate(float delta)
    {
        if ((int)strafe == 0)
        {
            return;
        }
        CShip? ship = owner;
        float usage = ship!.shiparch()!.strafePowerUsage * delta;
        float power = ship.get_thrust_power();
        if (usage > power)
        {
            strafe = (StrafeDir)0;
            return;
        }
        ship.set_thrust_power(power - usage);

        Vector force = default;
        switch ((int)strafe)
        {
            case 1:
                force = -owner!.get_orientation().GetI();
                break;
            case 2:
                force = owner!.get_orientation().GetI();
                break;
            case 3:
                force = owner!.get_orientation().GetJ();
                break;
            case 4:
                force = -owner!.get_orientation().GetJ();
                break;
            default:
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Common/CStrafeEngine.cpp", 71, "No strafe direction!");
                return;
        }
        force *= owner!.shiparch()!.strafeForce;
        ((PhySys.Controller)this).push(force, delta);
    }
}

internal static partial class CStrafeEngine_cpp
{
}
