namespace Liberty.Game.Common;

public class PowerEquip : InternalEquip
{
    public float GetChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype().ChargeRate;
    }

    public float GetCapacity()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype().Capacity;
    }

    public float GetThrustChargeRate()
    {
        return IsDestroyed() ? 0.0f : PowerArchetype().ThrustChargeRate;
    }

    protected Archetype.Power PowerArchetype()
    {
        return (Archetype.Power)archetype;
    }

    public PowerEquip(EquippedObject owner, ushort id, Archetype.Power archetype, bool temporary) : base(EquipType.Power, owner, id, archetype, temporary)
    {
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (IsFunctioning())
        {
            float power = GetChargeRate() * delta + Owner.Power;
            Owner.Power = power < Owner.MaxPower ? power : Owner.MaxPower;

            Ship? ship = Ship.Cast(Owner);
            if (ship != null)
            {
                float thrust = GetThrustChargeRate() * delta + ship.ThrustPower;
                ship.ThrustPower = thrust < ship.MaxThrustPower ? thrust : ship.MaxThrustPower;
            }
        }
        return base.Update(delta, level);
    }
}
