namespace Liberty.Game.Common;

public class PowerEquip : InternalEquip
{
    public float GetChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype()!.ChargeRate;
    }

    public float GetCapacity()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype()!.Capacity;
    }

    public float GetThrustChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype()!.ThrustChargeRate;
    }

    protected Archetype.Power? PowerArchetype()
    {
        return (Archetype.Power?)archetype;
    }

    public PowerEquip(EquippedObject? owner, ushort id, Archetype.Power? archetype, bool temporary) : base(EquipType.Power, owner, id, archetype, temporary)
    {
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public override bool Update(float delta, UpdateFlags flags)
    {
        if (IsFunctioning())
        {
            float power = GetChargeRate() * delta + Owner!.GetPower();
            Owner.SetPower(power < Owner.GetMaxPower() ? power : Owner.GetMaxPower());

            Ship? ship = Ship.Cast(Owner);
            if (ship != null)
            {
                float thrust = GetThrustChargeRate() * delta + ship.GetThrustPower();
                ship.SetThrustPower(thrust < ship.GetMaxThrustPower() ? thrust : ship.GetMaxThrustPower());
            }
        }
        return base.Update(delta, flags);
    }
}
