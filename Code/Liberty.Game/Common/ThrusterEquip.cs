using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class ThrusterEquip : AttachedEquip, ISwitchableController
{
    public Archetype.Thruster ThrusterArchetype()
    {
        return (Archetype.Thruster)archetype;
    }

    public bool PushedLastStep;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public ThrusterEquip(EquippedObject owner, ushort id, Archetype.Thruster archetype, bool temporary) : base(EquipType.Thruster, owner, id, archetype, temporary)
    {
        PushedLastStep = false;
        EnableController();
    }

    protected override void Destruct()
    {
        Destroy();
        ISwitchableController.Destruct(this);
        ControllerState.Delete();
        base.Destruct();
    }

    public new static ThrusterEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Thruster)
        {
            return (ThrusterEquip)equip;
        }
        return null;
    }

    public override bool Activate(bool activate)
    {
        bool result = base.Activate(activate);
        if (result)
        {
            ((PhysicsSystem.IController)this).Wakeup();
        }
        else
        {
            PushedLastStep = false;
        }
        return result;
    }

    public override void EnableController()
    {
        ((ISwitchableController)this).ControlObject(Owner);
    }

    public override void DisableController()
    {
        ISwitchableController.DisableController(this);
    }

    public override bool IsControllerEnabled()
    {
        return ISwitchableController.IsControllerEnabled(this);
    }

    public float GetThrust()
    {
        return ThrusterArchetype().MaxForce;
    }

    public float GetPowerDraw()
    {
        return ThrusterArchetype().PowerUsage;
    }

    public bool CouldThrust()
    {
        return PushedLastStep;
    }

    public virtual void Simulate(float delta)
    {
        PushedLastStep = false;
        if (!IsFunctioning())
        {
            return;
        }
        Ship ship = (Ship)Owner;
        float power = GetPowerDraw() * delta;
        float available = ship.GetThrustPower();
        if (power <= available)
        {
            ship.SetThrustPower(available - power);
            ((PhysicsSystem.IController)this).Push(-Owner.GetOrientation().GetK(), GetThrust() * delta);
            PushedLastStep = true;
        }
        else
        {
            Notify(new NotEnoughPowerNotification());
        }
    }
}
