using System;

namespace Liberty.Game.Common;

public class ShieldGeneratorEquip : AttachedEquip
{
    public bool IsLinked()
    {
        return Shield != null;
    }

    public ShieldEquip? Shield;

    public double LastUpdateTime;

    public ShieldGeneratorEquip(EquippedObject owner, ushort id, Archetype.ShieldGenerator archetype, bool temporary) : base(EquipType.ShieldGenerator, owner, id, archetype, temporary)
    {
        Shield = null;
        LastUpdateTime = Timing.GetGlobalTime();
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        base.Destruct();
    }

    public Archetype.ShieldGenerator ShieldGeneratorArchetype()
    {
        return (Archetype.ShieldGenerator)archetype;
    }

    public new static ShieldGeneratorEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.ShieldGenerator)
        {
            return (ShieldGeneratorEquip)equip;
        }
        return null;
    }

    public override bool IsFunctioning()
    {
        return base.IsFunctioning() && IsLinked();
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        delta = (float)(Timing.GetGlobalTime() - LastUpdateTime);
        LastUpdateTime = Timing.GetGlobalTime();
        if (IsFunctioning() && Shield is { } shield)
        {
            bool charging = shield.GetRelativeHealth() < 1.0f;
            float power = delta * ShieldGeneratorArchetype().ConstantPowerDraw;
            if (charging)
            {
                power += delta * ShieldGeneratorArchetype().RebuildPowerDraw;
            }
            float available = Owner.GetPower();
            if (power <= available)
            {
                Owner.SetPower(available - power);
                if (charging)
                {
                    shield.SetHitPoints(shield.GetHitPoints() + delta * ShieldGeneratorArchetype().RegenerationRate);
                }
            }
        }
        return base.Update(delta, level);
    }

    public override void Destroy()
    {
        UnlinkShield();
        base.Destroy();
    }

    public void LinkShield(ShieldEquip linked)
    {
        Shield = linked;
        linked.AddGenerator(this);
    }

    public void UnlinkShield()
    {
        if (Shield != null)
        {
            Shield.RemoveGenerator(this);
            Shield = null;
        }
    }
}
