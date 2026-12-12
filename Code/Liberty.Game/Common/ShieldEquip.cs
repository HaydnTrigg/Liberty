using System.Collections.Generic;

namespace Liberty.Game.Common;

public class ShieldEquip : AttachedEquip
{
    public override bool GetEquipmentItem(EquipmentItem item)
    {
        return false;
    }

    public override float GetHitPoints()
    {
        return ShieldHitPoints;
    }

    public override float GetMaxHitPoints()
    {
        return MaxHitPoints;
    }

    public float GetOfflineThreshold()
    {
        return OfflineThreshold;
    }

    public float GetOfflineRebuildTime()
    {
        return OfflineRebuildTime;
    }

    public override bool IsLootable()
    {
        return false;
    }

    public Archetype.ShieldGenerator? ShieldGeneratorArchetype()
    {
        return GeneratorArchetype;
    }

    public bool Online;
    public float ShieldHitPoints;

    public double RebuildEndTime;

    public List<ShieldGeneratorEquip> Generators = [];

    public Archetype.ShieldGenerator? GeneratorArchetype;
    public float OfflineThreshold;
    public float OfflineRebuildTime;
    public float MaxHitPoints;

    public ShieldEquip(EquippedObject? owner, ushort id, Archetype.Shield? archetype, bool temporary) : base(EquipType.Shield, owner, id, archetype, temporary)
    {
        Online = false;
        ShieldHitPoints = 0.0f;
        RebuildEndTime = 0.0;
        GeneratorArchetype = null;
        OfflineThreshold = 0.0f;
        OfflineRebuildTime = 0.0f;
        MaxHitPoints = 0.0f;
        Fate = DamageEntry.SubObjectFate.Disappear;
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        base.Destruct();
    }

    public new static ShieldEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Shield)
        {
            return (ShieldEquip)equip;
        }
        return null;
    }

    public override void SetFate(DamageEntry.SubObjectFate fate)
    {
    }

    public override bool IsFunctioning()
    {
        return base.IsFunctioning() && Online;
    }

    public override bool Update(float delta, UpdateFlags flags)
    {
        if (!IsFunctioning() && IsActive() && CanActivate())
        {
            Notify(INotify.Event.UpdateShieldHealth, null);
            ActivateInternal(true);
        }
        return base.Update(delta, flags);
    }

    public override void Destroy()
    {
        foreach (var generator in Generators)
        {
            generator.Shield = null;
        }
        Generators.Clear();
        base.Destroy();
    }

    public override bool Activate(bool activate)
    {
        base.Activate(activate);
        if (!IsActive())
        {
            ActivateInternal(false);
            return false;
        }
        if (CanActivate())
        {
            ActivateInternal(true);
        }
        return true;
    }

    public override void SetHitPoints(float newHitPoints)
    {
        if (newHitPoints > MaxHitPoints)
        {
            newHitPoints = MaxHitPoints;
        }
        ShieldHitPoints = newHitPoints;
        if (IsFunctioning())
        {
            if (GetOfflineThreshold() >= GetRelativeHealth())
            {
                Notify(INotify.Event.ShieldOffline, null);
                RebuildEndTime = GetOfflineRebuildTime() + Timing.GetGlobalTime();
                ActivateInternal(false);
            }
        }
        else if (IsActive() && CanActivate())
        {
            Notify(INotify.Event.UpdateShieldHealth, null);
            ActivateInternal(true);
        }
    }

    public override bool Connect(string? hardpoint)
    {
        bool result = base.Connect(hardpoint);
        if (result)
        {
            GameObject? @object = Attachment!.GetPhysicsOwner();
            @object!.FlagPartAsShield(@object.InstanceToPart(Attachment.GetRootIndex()));
            Attachment.EnableCollisions(Online);

            int root = Attachment.GetRootIndex();
            Vector center = default;
            float radius = Attachment.GetPhysicsOwner()!.GetPhysicalRadius(ref center);
            center = EngineHost.Engine.GetTransform(root).InverseRotateTranslate(center);
            EngineHost.Engine.SetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, radius, center);
        }
        return result;
    }

    protected internal void AddGenerator(ShieldGeneratorEquip? generator)
    {
        Archetype.ShieldGenerator? addedArchetype = generator!.ShieldGeneratorArchetype();
        if (GeneratorArchetype == null || GeneratorArchetype.Toughness < addedArchetype!.Toughness)
        {
            GeneratorArchetype = addedArchetype;
        }
        int count = Generators.Count;
        OfflineThreshold = (count * OfflineThreshold + addedArchetype!.OfflineThreshold) / (count + 1);
        if (addedArchetype.OfflineRebuildTime > OfflineRebuildTime)
        {
            OfflineRebuildTime = addedArchetype.OfflineRebuildTime;
        }
        float capacity = addedArchetype.MaxCapacity;
        MaxHitPoints += capacity;
        SetHitPoints(GetHitPoints() + capacity);
        Generators.Add(generator!);
        Update(0.0f, 0);
    }

    protected internal void RemoveGenerator(ShieldGeneratorEquip? generator)
    {
        Archetype.ShieldGenerator? previousArchetype = GeneratorArchetype;
        GeneratorArchetype = null;
        OfflineThreshold = 0.0f;
        OfflineRebuildTime = 0.0f;
        MaxHitPoints = 0.0f;

        Generators.RemoveAll(other => other == generator);
        foreach (ShieldGeneratorEquip other in Generators)
        {
            Archetype.ShieldGenerator? otherArchetype = other.ShieldGeneratorArchetype();
            if (GeneratorArchetype == null || GeneratorArchetype.Toughness < otherArchetype!.Toughness)
            {
                GeneratorArchetype = otherArchetype;
            }
            OfflineThreshold += otherArchetype!.OfflineThreshold;
            if (otherArchetype.OfflineRebuildTime > OfflineRebuildTime)
            {
                OfflineRebuildTime = otherArchetype.OfflineRebuildTime;
            }
            MaxHitPoints += otherArchetype.MaxCapacity;
        }

        if (GeneratorArchetype != null && GeneratorArchetype.GetId() != previousArchetype!.GetId())
        {
            Notify(INotify.Event.RemoveShieldGenerator, null);
        }
        if (Generators.Count != 0)
        {
            OfflineThreshold /= Generators.Count;
        }
        if (MaxHitPoints == 0.0f)
        {
            SetHitPoints(0.0f);
        }
        Update(0.0f, 0);
    }

    public float GetWeaponModifier(in IdString weaponType)
    {
        float sum = 0.0f;
        foreach (var generator in Generators)
        {
            sum += WeaponModifierDatabase.GetModifier(weaponType, generator!.ShieldGeneratorArchetype()!.ShieldType);
        }
        float count = (float)Generators.Count;
        if (count != 0.0f)
        {
            return sum / count;
        }
        return 1.0f;
    }

    protected internal bool CanActivate()
    {
        return Timing.GetGlobalTime() >= RebuildEndTime && GetOfflineThreshold() < GetRelativeHealth();
    }

    public void ShieldBatteryBoost(float amount)
    {
        if (MaxHitPoints > 0.0f)
        {
            RebuildEndTime = 0.0;
            SetHitPoints(amount);
        }
    }

    protected internal void ActivateInternal(bool raise)
    {
        if (Online != raise)
        {
            if (Attachment != null)
            {
                Attachment.EnableCollisions(raise);
                Online = raise;
                Notify(INotify.Event.SetShieldInternal, Online);
            }
            else
            {
                GameLog.Warning("Tried to change change activation state on non-connected shield.");
            }
        }
    }
}
