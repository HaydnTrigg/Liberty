using System;

namespace Liberty.Game.Common;

public partial class CECargo
{
    public CECargo(CEqObj? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(EquipType.CARGO, owner, id, archetype, temporary)
    {
        container = null;
        hit_points = 0.0f;
        count = 0;
        base.Activate(false);
    }

    protected override void Destruct()
    {
        Destroy_Own();
        base.Destruct();
    }

    public virtual void Init(float health, uint units, in CacheString hardpoint)
    {
        hit_points = GetMaxHitPoints() * health;
        count = units;

        if (hardpoint.get_string().Length == 0 || string.Equals(hardpoint.get_string(), EquipDesc.CARGO_BAY_HP_NAME.get_string(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        CEquipTraverser traverser = new(EquipType.CARGO_POD);
        for (CECargoPod? pod = CECargoPod.cast(owner!.equipManager.Traverse(traverser)); pod != null;
            pod = CECargoPod.cast(owner.equipManager.Traverse(traverser)))
        {
            if (pod.IsConnected() && string.Equals(pod.GetParentHPName().get_string(), hardpoint.get_string(), StringComparison.OrdinalIgnoreCase))
            {
                container = pod;
                pod.FillPod(this);
                break;
            }
        }
        if (container == null)
        {
            GameLog.Error($"Common/CECargo.cpp(56) : *** ERROR: {IdentifyEquipment()} cannot find a cargo pod attached to hardpoint {hardpoint.get_string()} for {owner.get_archetype()!.archID.get_string()}.");
        }
    }

    public void AddToStack(uint units, float health)
    {
        if (GetRelativeHealth() < 1.0f)
        {
            if (health < 1.0f)
            {
                health += GetRelativeHealth();
                uint total = count + units;
                if (health < 1.0f)
                {
                    count = total - 1;
                }
                else
                {
                    count = total;
                    health -= 1.0f;
                }
                SetHitPoints(GetMaxHitPoints() * health);
            }
            else
            {
                count += units;
            }
        }
        else
        {
            count += units;
            SetHitPoints(GetMaxHitPoints() * health);
        }
    }

    public void RemoveFromStack(uint units)
    {
        if (count >= units)
        {
            count -= units;
        }
        else
        {
            count = 0;
        }
        SetHitPoints(GetMaxHitPoints());
    }

    public void SetCount(uint units)
    {
        count = units;
    }

    public float GetDecayDamagePerSecond()
    {
        if (archetype!.get_class_type() == Archetype.AClassType.COMMODITY)
        {
            return ((Archetype.Commodity)archetype).get_decay_per_second();
        }
        return 0.0f;
    }

    public override bool GetEquipDesc(EquipDesc desc)
    {
        if (count == 0)
        {
            return false;
        }
        desc.set_arch_id(archetype!.archID.id);
        desc.set_id(id);
        desc.set_status(hit_points / archetype.hitPoints);
        desc.set_count((int)count);
        desc.set_equipped(false);
        desc.set_temporary(temporary);
        if (container != null)
        {
            desc.set_hardpoint(container.GetParentHPName());
        }
        else
        {
            desc.make_internal();
        }
        return true;
    }

    public override bool IsDestroyed()
    {
        if (count > 0)
        {
            return base.IsDestroyed();
        }
        return true;
    }

    public override void Destroy()
    {
        Destroy_Own();
    }

    private void Destroy_Own()
    {
        if (container != null)
        {
            container.EmptyPod();
        }
        base.Destroy();
    }

    public override float GetHitPoints()
    {
        return hit_points;
    }

    public override void SetHitPoints(float hit_pts)
    {
        hit_points = hit_pts;
    }

    public new static CECargo? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.CARGO)
        {
            return (CECargo)equip;
        }
        return null;
    }
}

