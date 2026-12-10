
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CInternalEquip_cpp;

public partial class CInternalEquip
{
    public CInternalEquip(uint type, CEqObj? owner, ushort id, Archetype.Equipment? archetype, bool temporary) : base(type, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool GetEquipDesc(EquipDesc desc)
    {
        bool result = base.GetEquipDesc(desc);
        desc.make_internal();
        return result;
    }

    public static CInternalEquip? cast(CEquip? equip)
    {
        if (equip != null && (equip.GetType() & INTERNAL_TYPES) != 0)
        {
            return (CInternalEquip)equip;
        }
        return null;
    }
}

public partial class CEPower
{
    public CEPower(CEqObj? owner, ushort id, Archetype.Power? archetype, bool temporary) : base(POWER_TYPE, owner, id, archetype, temporary)
    {
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public override bool Update(float delta, uint flags)
    {
        if (IsFunctioning())
        {
            float power = GetChargeRate() * delta + owner!.get_power();
            owner.set_power(power < owner.get_max_power() ? power : owner.get_max_power());

            CShip? ship = CShip.cast(owner);
            if (ship != null)
            {
                float thrust = GetThrustChargeRate() * delta + ship.get_thrust_power();
                ship.set_thrust_power(thrust < ship.get_max_thrust_power() ? thrust : ship.get_max_thrust_power());
            }
        }
        return base.Update(delta, flags);
    }
}

public partial class CEScanner
{
    public CEScanner(CEqObj? owner, ushort id, Archetype.Scanner? archetype, bool temporary) : base(SCANNER_TYPE, owner, id, archetype, temporary)
    {
        scannedTypes = 0;
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        scanList.Delete();
        base.Destruct();
    }

    public Archetype.Scanner? ScannerArch()
    {
        return (Archetype.Scanner?)archetype;
    }

    public new static CEScanner? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == SCANNER_TYPE)
        {
            return (CEScanner)equip;
        }
        return null;
    }

    public void scan_for_types(uint types)
    {
        if (IsFunctioning() && owner!.get_object_database() != null)
        {
            CSolar? solar = CSolar.cast(owner);
            if (solar != null && !solar.dynamic)
            {
                types &= STATIC_SOLAR_SCANNED_TYPES;
            }
            types &= ~scannedTypes;
            scanList.add_in_range(owner.get_position(), GetRadarRange(), owner.get_object_database(), types, this);
            scannedTypes |= types;
        }
    }

    public void clear_cache()
    {
        scanList.reset();
        scannedTypes = 0;
    }

    public override bool Update(float delta, uint flags)
    {
        clear_cache();
        if (IsFunctioning() && (flags & CObject.NO_SCANNER) == 0)
        {
            scan_for_types(SCANNED_TYPES);
        }
        return base.Update(delta, flags);
    }

    public virtual bool add_obj(IObjRW? obj)
    {
        if (obj!.get_id() == owner!.get_id())
        {
            return false;
        }
        if (!obj.is_targetable())
        {
            return false;
        }
        float interference = obj.get_scanner_interference();
        if (owner.get_scanner_interference() < interference)
        {
            float range = (1.0f - interference) * ScannerArch()!.range;
            if ((obj.get_position() - owner.get_position()).MagnitudeSquared() > range * range)
            {
                return false;
            }
        }
        return true;
    }

    public float GetRadarRange()
    {
        return (1.0f - owner!.get_scanner_interference()) * ScannerArch()!.range;
    }

    public float GetCargoScanRange()
    {
        return (1.0f - owner!.get_scanner_interference()) * ScannerArch()!.cargoScanRange;
    }

    public CEScanner.ScanResult ScanCargo(CEqObj? target)
    {
        scannedCargo.clear();
        if (target == null)
        {
            return ScanResult.SCAN_NO_TARGET;
        }

        float target_interference = target.get_scanner_interference();
        float own_interference = owner!.get_scanner_interference();
        float interference = target_interference > own_interference ? target_interference : own_interference;
        float range = (1.0f - interference) * ScannerArch()!.cargoScanRange;
        if ((target.get_position() - owner.get_position()).MagnitudeSquared() > range * range)
        {
            return ScanResult.SCAN_OUT_OF_RANGE;
        }

        float usage = ScannerArch()!.powerUsage;
        float power = owner.get_power();
        if (usage > power)
        {
            return ScanResult.SCAN_NO_POWER;
        }
        owner.set_power(power - usage);

        CEquipTraverser traverser = new(-1);
        CEquipManager equipment = target.equipManager;
        for (CEquip? equip = equipment.Traverse(traverser); equip != null; equip = equipment.Traverse(traverser))
        {
            EquipDesc desc = new();
            if (equip.GetEquipDesc(desc))
            {
                scannedCargo.push_back(desc);
            }
        }
        return ScanResult.SCAN_OK;
    }
}

public partial class CERepairDroid
{
    public CERepairDroid(CEqObj? owner, ushort id, Archetype.RepairDroid? archetype, bool temporary) : base(REPAIR_DROID_TYPE, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.RepairDroid? RepairDroidArch()
    {
        return (Archetype.RepairDroid?)archetype;
    }

    public override void SetHitPoints(float hit_pts)
    {
        hit_points = hit_pts;
        if (hit_pts <= 0.0f)
        {
            Activate(false);
        }
    }

    public new static CERepairDroid? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == REPAIR_DROID_TYPE)
        {
            return (CERepairDroid)equip;
        }
        return null;
    }
}

public partial class CETradeLaneEquip
{
    public Archetype.TradeLaneEquip? TradeLaneArch()
    {
        return (Archetype.TradeLaneEquip?)archetype;
    }

    public new static CETradeLaneEquip? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == TRADE_LANE_EQUIP_TYPE)
        {
            return (CETradeLaneEquip)equip;
        }
        return null;
    }
}

public partial class CEInternalFX
{
    public CEInternalFX(CEqObj? owner, ushort id, Archetype.InternalFXEquip? archetype, bool temporary) : base(INTERNAL_FX_TYPE, owner, id, archetype, temporary)
    {
        string animation = archetype!.useAnimation.value;
        if (animation.Length != 0)
        {
            effect.handle = DALib.Anim.CreateScriptInstance(owner!.get_archetype()!.get_script_index(), owner.get_index(),
                animation);
            if (effect.handle != -1)
            {
                DALib.Anim.ScriptStart(effect.handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop,
                    global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                AnimDB.Add(effect.handle);
            }
        }
    }

    protected override void Destruct()
    {
        Destroy_Own();
        effect.Destruct();
        base.Destruct();
    }

    public Archetype.InternalFXEquip? InternalFXArch()
    {
        return (Archetype.InternalFXEquip?)archetype;
    }

    public override void Destroy()
    {
        Destroy_Own();
    }

    private void Destroy_Own()
    {
        if (effect.handle != -1)
        {
            AnimDB.Rem(effect.handle);
            DALib.Anim.ScriptStop(effect.handle);
            DALib.Anim.ReleaseScriptInstance(effect.handle);
            effect.handle = -1;
        }
        base.Destroy();
    }

    public new static CEInternalFX? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == INTERNAL_FX_TYPE)
        {
            return (CEInternalFX)equip;
        }
        return null;
    }
}

internal static partial class CInternalEquip_cpp
{
    internal const uint SCANNED_TYPES = 0x357FFDFF;
    internal const uint STATIC_SOLAR_SCANNED_TYPES = 0xDFFF0200;
}
