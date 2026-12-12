using System;

namespace Liberty.Game.Common;

public class CargoEquip : InternalEquip
{
    public CargoPodEquip? GetContainer()
    {
        return Container;
    }

    public uint GetCount()
    {
        return Count;
    }

    protected internal CargoPodEquip? Container;
    protected internal float HitPoints;
    protected internal uint Count;

    public CargoEquip(EquippedObject? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(EquipType.Cargo, owner, id, archetype, temporary)
    {
        Container = null;
        HitPoints = 0.0f;
        Count = 0;
        base.Activate(false);
    }

    protected override void Destruct()
    {
        DestroyOwn();
        base.Destruct();
    }

    public virtual void Initialize(float health, uint units, in CacheString hardpoint)
    {
        HitPoints = GetMaxHitPoints() * health;
        Count = units;

        if (hardpoint.GetString().Length == 0 || string.Equals(hardpoint.GetString(), EquipmentItem.CargoBayHardpointName.GetString(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        EquipTraverser traverser = new(EquipType.CargoPod);
        for (CargoPodEquip? pod = CargoPodEquip.Cast(Owner!.EquipManager.Traverse(traverser)); pod != null;
            pod = CargoPodEquip.Cast(Owner.EquipManager.Traverse(traverser)))
        {
            if (pod.IsConnected() && string.Equals(pod.GetParentHardpointName().GetString(), hardpoint.GetString(), StringComparison.OrdinalIgnoreCase))
            {
                Container = pod;
                pod.FillPod(this);
                break;
            }
        }
        if (Container == null)
        {
            GameLog.Error($"{IdentifyEquipment()} cannot find a cargo pod attached to hardpoint {hardpoint.GetString()} for {Owner.GetArchetype()!.Nickname.GetString()}.");
        }
    }

    public void AddToStack(uint units, float health)
    {
        if (GetRelativeHealth() < 1.0f)
        {
            if (health < 1.0f)
            {
                health += GetRelativeHealth();
                uint total = Count + units;
                if (health < 1.0f)
                {
                    Count = total - 1;
                }
                else
                {
                    Count = total;
                    health -= 1.0f;
                }
                SetHitPoints(GetMaxHitPoints() * health);
            }
            else
            {
                Count += units;
            }
        }
        else
        {
            Count += units;
            SetHitPoints(GetMaxHitPoints() * health);
        }
    }

    public void RemoveFromStack(uint units)
    {
        if (Count >= units)
        {
            Count -= units;
        }
        else
        {
            Count = 0;
        }
        SetHitPoints(GetMaxHitPoints());
    }

    public void SetCount(uint units)
    {
        Count = units;
    }

    public float GetDecayDamagePerSecond()
    {
        if (archetype!.GetClassType() == Archetype.ClassType.Commodity)
        {
            return ((Archetype.Commodity)archetype).GetDecayPerSecond();
        }
        return 0.0f;
    }

    public override bool GetEquipmentItem(EquipmentItem item)
    {
        if (Count == 0)
        {
            return false;
        }
        item.SetArchetypeId(archetype!.Nickname.Id);
        item.SetId(Id);
        item.SetStatus(HitPoints / archetype.HitPoints);
        item.SetCount((int)Count);
        item.SetEquipped(false);
        item.SetTemporary(Temporary);
        if (Container != null)
        {
            item.SetHardpoint(Container.GetParentHardpointName());
        }
        else
        {
            item.MakeInternal();
        }
        return true;
    }

    public override bool IsDestroyed()
    {
        if (Count > 0)
        {
            return base.IsDestroyed();
        }
        return true;
    }

    public override void Destroy()
    {
        DestroyOwn();
    }

    private void DestroyOwn()
    {
        if (Container != null)
        {
            Container.EmptyPod();
        }
        base.Destroy();
    }

    public override float GetHitPoints()
    {
        return HitPoints;
    }

    public override void SetHitPoints(float hitPoints)
    {
        HitPoints = hitPoints;
    }

    public new static CargoEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Cargo)
        {
            return (CargoEquip)equip;
        }
        return null;
    }
}
