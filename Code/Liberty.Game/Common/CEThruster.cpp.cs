
namespace Liberty.Game.Common;

public static partial class ThrusterEquipConsts
{
}

public partial class CEThruster
{
    public CEThruster(CEqObj? owner, ushort id, Archetype.Thruster? archetype, bool temporary) : base(EquipType.THRUSTER, owner, id, archetype, temporary)
    {
        couldThrust = false;
        EnableController();
    }

    protected override void Destruct()
    {
        Destroy();
        CPhysControllerEquip.Destruct(this);
        Controller_state.Delete();
        base.Destruct();
    }

    public new static CEThruster? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.THRUSTER)
        {
            return (CEThruster)equip;
        }
        return null;
    }

    public override bool Activate(bool on)
    {
        bool result = base.Activate(on);
        if (result)
        {
            ((PhySys.Controller)this).wakeup();
        }
        else
        {
            couldThrust = false;
        }
        return result;
    }

    public override void EnableController()
    {
        ((CPhysControllerEquip)this).ControlObject(owner);
    }

    public override void DisableController()
    {
        CPhysControllerEquip.DisableController(this);
    }

    public override bool IsControllerEnabled()
    {
        return CPhysControllerEquip.IsControllerEnabled(this);
    }

    public float GetThrust()
    {
        return ThrusterArch()!.maxForce;
    }

    public float GetPowerDraw()
    {
        return ThrusterArch()!.powerUsage;
    }

    public bool CouldThrust()
    {
        return couldThrust;
    }

    public virtual void simulate(float delta)
    {
        couldThrust = false;
        if (!IsFunctioning())
        {
            return;
        }
        CShip? ship = CShip.cast(owner);
        float power = GetPowerDraw() * delta;
        float available = ship!.get_thrust_power();
        if (power <= available)
        {
            ship.set_thrust_power(available - power);
            ((PhySys.Controller)this).push(-owner!.get_orientation().GetK(), GetThrust() * delta);
            couldThrust = true;
        }
        else
        {
            Notify(INotify.Event.NOT_ENOUGH_POWER, null);
        }
    }
}

