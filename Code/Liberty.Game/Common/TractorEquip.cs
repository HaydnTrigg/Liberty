using System.Collections.Generic;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class TractorEquip : InternalEquip
{
    private Ship OwningShip => (Ship)Owner;

    public Archetype.Tractor TractorArchetype()
    {
        return (Archetype.Tractor)archetype;
    }

    public Transform Source = Transform.Identity;

    public List<TractorArm> Arms = [];

    public TractorEquip(Ship ship, ushort id, Archetype.Tractor archetype, bool temporary) : base(EquipType.Tractor, ship, id, archetype, temporary)
    {
        if (Ship.Cast(ship) != null)
        {
            EngineInstance? hardpoint = null;
            HardpointInfo hardpointInfo = default;
            if (Hierarchy.FindHardpointInParentSpace(ship.Instance, ship.ShipArchetype().TractorSourceHardpoint.Value, ref hardpoint, ref hardpointInfo))
            {
                Source.Orientation = hardpointInfo.Orientation;
                Source.Translation = hardpointInfo.Point;
            }
            else
            {
                Source = Transform.Identity;
            }
        }
    }

    protected override void Destruct()
    {
        Destroy();
        foreach (var arm in Arms)
        {
            arm.Delete();
        }
        base.Destruct();
    }

    public new static TractorEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Tractor)
        {
            return (TractorEquip)equip;
        }
        return null;
    }

    public int CountActiveArms()
    {
        int count = 0;
        foreach (var arm in Arms)
        {
            if (arm.IsOn())
            {
                count++;
            }
        }
        return count;
    }

    public TractorFailureCode AddTarget(Loot? loot)
    {
        TractorFailureCode code = VerifyTarget(loot);
        if (code != TractorFailureCode.Ok)
        {
            Notify(new TractorRefusedNotification(code));
            return code;
        }

        TractorArm? arm = null;
        foreach (var candidate in Arms)
        {
            if (!candidate.IsOn())
            {
                arm = candidate;
                break;
            }
        }
        if (arm == null)
        {
            arm = new TractorArm(this);
            Arms.Add(arm);
        }
        arm.SetTarget(loot);

        if (!IsActive())
        {
            Activate(true);
        }
        return code;
    }

    public void RemoveTarget(ObjectId id)
    {
        int count = 0;
        foreach (var arm in Arms)
        {
            if (arm.IsOn())
            {
                Loot? loot = arm.GetTarget();
                if (loot != null && loot.GetId() == id)
                {
                    arm.TurnOff();
                }
                else
                {
                    count++;
                }
            }
        }
        if (count == 0)
        {
            Activate(false);
        }
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (IsFunctioning())
        {
            int count = 0;
            foreach (var arm in Arms)
            {
                arm.Update(delta);
                if (arm.IsOn())
                {
                    count++;
                }
            }
            if (count == 0)
            {
                Activate(false);
            }
        }
        return base.Update(delta, level);
    }

    public TractorFailureCode VerifyTarget(Loot? loot)
    {
        if (loot == null || loot.Units == 0)
        {
            return TractorFailureCode.NoTarget;
        }
        if (!CanSeeTarget(loot))
        {
            return TractorFailureCode.OutOfRange;
        }

        Ship ship = OwningShip;
        float volume = loot.RequiredContents.Volume;
        if (volume > 0.0f && ship.GetCargoHoldRemaining() < volume)
        {
            return TractorFailureCode.NoCargoRoom;
        }

        switch (loot.RequiredContents.GetClassType())
        {
            case Archetype.ClassType.RepairKit:
                if (ship.GetRepairKitCapacityRemaining() == 0)
                {
                    return TractorFailureCode.NoRepairKitRoom;
                }
                break;
            case Archetype.ClassType.ShieldBattery:
                if (ship.GetShieldBatteryCapacityRemaining() == 0)
                {
                    return TractorFailureCode.NoBatteryRoom;
                }
                break;
            case Archetype.ClassType.Munition:
            case Archetype.ClassType.Mine:
            case Archetype.ClassType.CounterMeasure:
                if (ship.GetAmmoCapacityRemaining(loot.RequiredContents) == 0)
                {
                    return TractorFailureCode.NoAmmoRoom;
                }
                break;
            default:
                break;
        }
        return TractorFailureCode.Ok;
    }

    protected bool CanSeeTarget(Loot loot)
    {
        Vector reach = loot.GetPosition() - GetSourcePosition();
        float maxLength = TractorArchetype().MaxLength;
        return !(maxLength != 0.0f && reach.MagnitudeSquared() > maxLength * maxLength);
    }

    public Vector GetSourcePosition()
    {
        return (Owner.GetTransform() * Source).Translation;
    }

    public float GetRange()
    {
        return TractorArchetype().MaxLength;
    }

    public TractorArm? GetTractorArm(ObjectId id)
    {
        foreach (var arm in Arms)
        {
            Loot? loot = arm.GetTarget();
            if (loot != null && loot.GetId() == id)
            {
                return arm;
            }
        }
        return null;
    }
}
