
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CETractor_cpp;

public partial class TractorArm
{
    public TractorArm(CETractor? owner)
    {
        tractor = owner;
        mode = Mode.MODE_OFF;
        reach = new Vector(0.0f, 0.0f, 0.0f);
        holdTime = 0.0f;
        errorCode = TRACTOR_OK;
    }

    protected virtual void Destruct()
    {
        TurnOff();
        target.Delete();
    }

    public void Delete() => Destruct();

    public TractorArm.Mode GetMode()
    {
        return mode;
    }

    public void Update(float delta)
    {
        if (mode == Mode.MODE_OFF)
        {
            return;
        }
        TractorFailureCode code = tractor!.VerifyTarget(GetTarget());
        if (code != TRACTOR_OK)
        {
            errorCode = code;
            tractor.Notify(INotify.Event.TRACTOR_ARM_FAILED, this);
            TurnOff();
            return;
        }

        switch (mode)
        {
            case Mode.MODE_REACHING:
            {
                Vector source = tractor.GetSourcePos();
                Vector target_position = GetTarget()!.get_position();
                Vector step_vector = target_position - (source + reach);
                float step = delta * tractor.TractorArch()!.reachSpeed;
                float distance = step_vector.MagnitudeSquared();
                if (distance > step * step)
                {
                    step_vector *= step / (float)global::System.Math.Sqrt(distance);
                    reach += step_vector;
                }
                else
                {
                    reach = target_position - source;
                    tractor.Notify(INotify.Event.TRACTOR_ARM_HOLDING, this);
                    mode = Mode.MODE_HOLDING;
                    holdTime = ACQUIRE_DELAY;
                }
                break;
            }
            case Mode.MODE_HOLDING:
                holdTime -= delta;
                if (holdTime < 0.0f)
                {
                    tractor.Notify(INotify.Event.TRACTORED_LOOT_ARRIVED, this);
                }
                break;
            default:
                break;
        }
    }

    public void TurnOff()
    {
        target.set(null);
        mode = Mode.MODE_OFF;
        reach = default;
        holdTime = 0.0f;
        errorCode = TRACTOR_OK;
    }

    public void SetTarget(CLoot? loot)
    {
        target.set(loot);
        reach = default;
        holdTime = 0.0f;
        mode = Mode.MODE_REACHING;
        errorCode = TRACTOR_OK;
    }

    public Vector GetTipPos()
    {
        switch (mode)
        {
            case Mode.MODE_REACHING:
                return tractor!.GetSourcePos() + reach;
            case Mode.MODE_HOLDING:
                if (GetTarget() != null)
                {
                    return GetTarget()!.get_position();
                }
                return tractor!.GetSourcePos();
            default:
                return tractor!.GetSourcePos();
        }
    }
}

public partial class CETractor
{
    public CETractor(CShip? ship, ushort id, Archetype.Tractor? archetype, bool temporary) : base(TRACTOR_TYPE, ship, id, archetype, temporary)
    {
        if (CShip.cast(ship) != null)
        {
            int hardpoint = default;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (FindHardpoint_PS(ship!.get_index(), ship.shiparch()!.hpTractorSource.value, ref hardpoint, ref info))
            {
                source.Orientation = info.Orientation;
                source.Translation = info.Point;
            }
            else
            {
                source = Transform.Identity;
            }
        }
    }

    protected override void Destruct()
    {
        Destroy();
        foreach (var arm in arms)
        {
            arm.Delete();
        }
        base.Destruct();
    }

    public new static CETractor? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == TRACTOR_TYPE)
        {
            return (CETractor)equip;
        }
        return null;
    }

    public int CountActiveArms()
    {
        int count = 0;
        foreach (var arm in arms)
        {
            if (arm.IsOn())
            {
                count++;
            }
        }
        return count;
    }

    public TractorFailureCode AddTarget(CLoot? loot)
    {
        TractorFailureCode code = VerifyTarget(loot);
        if (code != TRACTOR_OK)
        {
            Notify(INotify.Event.TRACTOR_REFUSED, code);
            return code;
        }

        TractorArm? arm = null;
        foreach (var candidate in arms)
        {
            if (!candidate.IsOn())
            {
                arm = candidate;
                break;
            }
        }
        if (arm == null)
        {
            arms.push_back(new TractorArm(this));
            arm = arms.back();
        }
        arm.SetTarget(loot);

        if (!IsActive())
        {
            Activate(true);
        }
        return code;
    }

    public void RemoveTarget(uint id)
    {
        int count = 0;
        foreach (var arm in arms)
        {
            if (arm.IsOn())
            {
                CLoot? loot = arm.GetTarget();
                if (loot != null && loot.get_id() == id)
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

    public override bool Update(float delta, uint flags)
    {
        if (IsFunctioning())
        {
            int count = 0;
            foreach (var arm in arms)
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
        return base.Update(delta, flags);
    }

    public TractorFailureCode VerifyTarget(CLoot? loot)
    {
        if (loot == null || loot.get_units() == 0)
        {
            return TRACTOR_NO_TARGET;
        }
        if (!CanSeeTarget(loot))
        {
            return TRACTOR_OUT_OF_RANGE;
        }

        CShip? ship = CShip.cast(owner);
        float volume = loot.contents_arch()!.volume;
        if (volume > 0.0f && ship!.get_cargo_hold_remaining() < volume)
        {
            return TRACTOR_NO_CARGO_ROOM;
        }

        switch (loot.contents_arch()!.get_class_type())
        {
            case Archetype.AClassType.REPAIR_KIT:
                if (ship!.get_repair_kit_capacity_remaining() == 0)
                {
                    return TRACTOR_NO_REPAIR_KIT_ROOM;
                }
                break;
            case Archetype.AClassType.SHIELD_BATTERY:
                if (ship!.get_shield_battery_capacity_remaining() == 0)
                {
                    return TRACTOR_NO_BATTERY_ROOM;
                }
                break;
            case Archetype.AClassType.MUNITION:
            case Archetype.AClassType.MINE:
            case Archetype.AClassType.COUNTER_MEASURE:
                if (ship!.get_ammo_capacity_remaining(loot.contents_arch()) == 0)
                {
                    return TRACTOR_NO_AMMO_ROOM;
                }
                break;
            default:
                break;
        }
        return TRACTOR_OK;
    }

    protected bool CanSeeTarget(CLoot? loot)
    {
        Vector reach = loot!.get_position() - GetSourcePos();
        float max_length = TractorArch()!.maxLength;
        return !(max_length != 0.0f && reach.MagnitudeSquared() > max_length * max_length);
    }

    public Vector GetSourcePos()
    {
        return (owner!.get_transform() * source).Translation;
    }

    public float GetRange()
    {
        return TractorArch()!.maxLength;
    }

    public TractorArm? GetTractorArm(uint id)
    {
        foreach (var arm in arms)
        {
            CLoot? loot = arm.GetTarget();
            if (loot != null && loot.get_id() == id)
            {
                return arm;
            }
        }
        return null;
    }
}

internal static partial class CETractor_cpp
{
}
