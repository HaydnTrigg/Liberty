using System.Collections.Generic;

namespace Liberty.Game.Common;

public class ScannerEquip : InternalEquip, ScanList.IFilter
{
    public enum ScanResult
    {
        OutOfRange,
        NoPower,
        Ok,
        NoTarget,
    }

    public ScanList ScanList = new();
    public List<EquipmentItem> ScannedCargo = [];

    public ObjectTypeSet ScannedTypes;

    public ScannerEquip(EquippedObject owner, ushort id, Archetype.Scanner archetype, bool temporary) : base(EquipType.Scanner, owner, id, archetype, temporary)
    {
        ScannedTypes = [];
        base.Activate(true);
    }

    protected override void Destruct()
    {
        base.Destroy();
        ScanList.Delete();
        base.Destruct();
    }

    public Archetype.Scanner ScannerArchetype()
    {
        return (Archetype.Scanner)archetype;
    }

    public new static ScannerEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Scanner)
        {
            return (ScannerEquip)equip;
        }
        return null;
    }

    public void ScanForTypes(ObjectTypeSet types)
    {
        if (IsFunctioning() && Owner.GetObjectDatabase() != null)
        {
            Solar? solar = Solar.Cast(Owner);
            if (solar != null && !solar.Dynamic)
            {
                types = types.Intersect(s_staticSolarScannedTypes);
            }
            types = types.Except(ScannedTypes);
            ScanList.AddInRange(Owner.GetPosition(), GetRadarRange(), Owner.RequiredObjectDatabase, types, this);
            ScannedTypes = ScannedTypes.Union(types);
        }
    }

    public void ClearCache()
    {
        ScanList.Reset();
        ScannedTypes = [];
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        ClearCache();
        if (IsFunctioning() && level == UpdateLevel.Full)
        {
            ScanForTypes(s_typesToScan);
        }
        return base.Update(delta, level);
    }

    public virtual bool Accepts(SpaceObject candidate)
    {
        if (candidate.GetId() == Owner.GetId())
        {
            return false;
        }
        if (!candidate.IsTargetable())
        {
            return false;
        }
        float interference = candidate.GetScannerInterference();
        if (Owner.GetScannerInterference() < interference)
        {
            float range = (1.0f - interference) * ScannerArchetype().Range;
            if ((candidate.GetPosition() - Owner.GetPosition()).MagnitudeSquared() > range * range)
            {
                return false;
            }
        }
        return true;
    }

    public float GetRadarRange()
    {
        return (1.0f - Owner.GetScannerInterference()) * ScannerArchetype().Range;
    }

    public float GetCargoScanRange()
    {
        return (1.0f - Owner.GetScannerInterference()) * ScannerArchetype().CargoScanRange;
    }

    public ScannerEquip.ScanResult ScanCargo(EquippedObject? target)
    {
        ScannedCargo.Clear();
        if (target == null)
        {
            return ScanResult.NoTarget;
        }

        float targetInterference = target.GetScannerInterference();
        float ownInterference = Owner.GetScannerInterference();
        float interference = targetInterference > ownInterference ? targetInterference : ownInterference;
        float range = (1.0f - interference) * ScannerArchetype().CargoScanRange;
        if ((target.GetPosition() - Owner.GetPosition()).MagnitudeSquared() > range * range)
        {
            return ScanResult.OutOfRange;
        }

        float usage = ScannerArchetype().PowerUsage;
        float power = Owner.GetPower();
        if (usage > power)
        {
            return ScanResult.NoPower;
        }
        Owner.SetPower(power - usage);

        EquipTraverser traverser = new(EquipType.All);
        EquipManager equipment = target.EquipManager;
        for (Equip? equip = equipment.Traverse(traverser); equip != null; equip = equipment.Traverse(traverser))
        {
            EquipmentItem item = new();
            if (equip.GetEquipmentItem(item))
            {
                ScannedCargo.Add(item);
            }
        }
        return ScanResult.Ok;
    }

    internal static readonly ObjectTypeSet s_typesToScan = [.. ObjectTypeSet.Ships, .. ObjectTypeSet.Solars, ObjectType.Guided, ObjectType.Mine, ObjectType.Loot, ObjectType.Asteroid];

    internal static readonly ObjectTypeSet s_staticSolarScannedTypes = [.. ObjectTypeSet.Ships, ObjectType.Waypoint, ObjectType.Guided, ObjectType.Bullet, ObjectType.Mine, ObjectType.Countermeasure, ObjectType.Loot, ObjectType.DynamicAsteroid, ObjectType.Debris];
}
