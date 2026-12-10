
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEEngine_cpp;

public partial class ExhaustNozzleInfo
{
    public bool GetHardpointOffset_NS(ref Transform offset)
    {
        if (subObjID == SUBOBJ_ID_NONE)
        {
            return false;
        }
        offset.Orientation = orientation;
        offset.Translation = position;
        return true;
    }
}

public partial class CEEngine
{
    public CEEngine(CShip? ship, ushort id, Archetype.Engine? archetype, bool temporary) : base(ENGINE_TYPE, ship, id, archetype, temporary)
    {
        lastThrottle = 0.0f;
        cruiseAccelTimeElapsed = 0.0f;
        cruiseChargeTimeElapsed = 0.0f;
        cruiseEngaged = false;
        CacheString hp_name = new();
        int hardpoint = -1;
        int count = ship!.shiparch()!.numExhaustNozzles;
        for (int i = 1; i <= count; i++)
        {
            BuildNozzleHPName(i, ref hp_name);
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (FindHardpoint_OS(owner!.get_index(), hp_name.get_string(), ref hardpoint, ref info))
            {
                ExhaustNozzleInfo nozzle = new ExhaustNozzleInfo();
                nozzle.subObjID = ship.inst_to_subobj_id(hardpoint);
                nozzle.number = i;
                nozzle.hardpoint = hardpoint;
                nozzle.orientation = info.Orientation;
                nozzle.position = info.Point;
                nozzles.push_back(nozzle);
            }
        }
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        CPhysControllerEquip.Destruct(this);
        Controller_state.Delete();
        base.Destruct();
    }

    public Archetype.Engine? EngineArch()
    {
        return (Archetype.Engine?)archetype;
    }

    public new static CEEngine? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == ENGINE_TYPE)
        {
            return (CEEngine)equip;
        }
        return null;
    }

    public static void BuildNozzleHPName(int number, ref CacheString name)
    {
        string buffer = CFormat.Sprintf("HpEngine0%d", number);
        name.value = StringAlloc(buffer, false);
    }

    public override bool IsFunctioning()
    {
        bool thrust = nozzles.size() == 0 ? EngineArch()!.indestructible : true;
        return base.IsFunctioning() && IsControllerEnabled() && thrust;
    }

    public override bool Activate(bool on)
    {
        if (!on)
        {
            EngageCruise(false, false);
        }
        bool active = base.Activate(on);
        if (active)
        {
            EnableController();
        }
        else
        {
            DisableController();
        }
        return active;
    }

    public override bool Update(float delta, uint flags)
    {
        if (IsFunctioning())
        {
            if (cruiseEngaged)
            {
                if (cruiseChargeTimeElapsed < EngineArch()!.cruiseChargeTime)
                {
                    float elapsed = cruiseChargeTimeElapsed;
                    cruiseChargeTimeElapsed += delta;
                    if (elapsed < 0.0f)
                    {
                        if (cruiseChargeTimeElapsed >= 0.0f)
                        {
                            int state = (int)(EngineArch()!.cruiseChargeTime > 0.0f ? CruiseState.CRUISE_CHARGING : CruiseState.CRUISE_CHARGED);
                            Notify(INotify.Event.CRUISE_STATE, state);
                        }
                    }
                    else
                    {
                        float charge_time = EngineArch()!.cruiseChargeTime;
                        if (elapsed < charge_time && cruiseChargeTimeElapsed >= charge_time)
                        {
                            int state = (int)CruiseState.CRUISE_CHARGED;
                            Notify(INotify.Event.CRUISE_STATE, state);
                        }
                    }
                }
            }
            else if (cruiseChargeTimeElapsed < 0.0f)
            {
                cruiseChargeTimeElapsed += delta;
                if (cruiseChargeTimeElapsed > 0.0f)
                {
                    cruiseChargeTimeElapsed = 0.0f;
                }
            }

            if ((flags & CObject.NO_DYNAMICS) == 0)
            {
                float throttle = CShip.cast(owner)!.get_throttle();
                if (throttle != lastThrottle && throttle != 0.0f)
                {
                    ((PhySys.Controller)this).wakeup();
                    lastThrottle = throttle;
                }
            }
        }
        return base.Update(delta, flags);
    }

    public override void NotifyArchGroupDestroyed(ushort group)
    {
        StdVector<ExhaustNozzleInfo>.Iterator it = nozzles.begin();
        while (it != nozzles.end())
        {
            if (it.Value.subObjID == group)
            {
                it = nozzles.erase(it);
                Notify(INotify.Event.ARCH_GROUP_DESTROYED, (long)group);
            }
            else
            {
                ++it;
            }
        }
    }

    public override bool EnableController()
    {
        if (IsActive())
        {
            return ((CPhysControllerEquip)this).ControlObject(owner);
        }
        return false;
    }

    public override bool DisableController()
    {
        return CPhysControllerEquip.DisableController(this);
    }

    public override bool IsControllerEnabled()
    {
        return CPhysControllerEquip.IsControllerEnabled(this);
    }

    public float GetLinearDrag()
    {
        return EngineArch()!.linearDrag;
    }

    public float GetThrust(float throttle)
    {
        if (throttle < 0.0f)
        {
            throttle *= EngineArch()!.reverseFraction;
        }
        return throttle * EngineArch()!.maxForce;
    }

    public float GetPowerDraw(float throttle)
    {
        if (IsFunctioning())
        {
            return global::System.MathF.Abs(throttle) * EngineArch()!.powerUsage;
        }
        return 0.0f;
    }

    public float GetCruiseDrag()
    {
        return GetLinearDrag() + EngineEquipConsts.CRUISE_DRAG;
    }

    public float GetCruiseThrust(float throttle)
    {
        return CShip.cast(owner)!.get_linear_drag() * EngineEquipConsts.CRUISING_SPEED * throttle;
    }

    public float GetCruisePowerDraw()
    {
        return EngineArch()!.cruisePowerUsage;
    }

    public bool EngageCruise(bool on, bool instant)
    {
        if (!IsActive() || cruiseEngaged == on)
        {
            return cruiseEngaged;
        }
        cruiseEngaged = on;
        if (on)
        {
            CShip.cast(owner)!.set_throttle(1.0f);
            if (instant)
            {
                cruiseChargeTimeElapsed = GetCruiseChargeTime();
                int state = (int)CruiseState.CRUISE_CHARGED;
                Notify(INotify.Event.CRUISE_STATE, state);
                ((PhySys.Controller)this).wakeup();
                return cruiseEngaged;
            }

            float thrust = GetThrust(1.0f);
            float cruise_thrust = GetCruiseThrust(1.0f);
            cruiseAccelTimeElapsed = EngineEquipConsts.CRUISE_ACCEL_TIME * thrust / cruise_thrust;
            if (cruiseChargeTimeElapsed >= 0.0f)
            {
                int state = (int)CruiseState.CRUISE_CHARGING;
                Notify(INotify.Event.CRUISE_STATE, state);
                ((PhySys.Controller)this).wakeup();
                return cruiseEngaged;
            }
        }
        else
        {
            CShip.cast(owner)!.set_throttle(1.0f);
            if (instant)
            {
                cruiseChargeTimeElapsed = -EngineEquipConsts.CRUISE_DISRUPT_TIME;
                int state = (int)CruiseState.CRUISE_DISRUPTED;
                Notify(INotify.Event.CRUISE_STATE, state);
            }
            else
            {
                if (cruiseChargeTimeElapsed > 0.0f)
                {
                    cruiseChargeTimeElapsed = 0.0f;
                }
                int state = (int)CruiseState.CRUISE_OFF;
                Notify(INotify.Event.CRUISE_STATE, state);
            }
            cruiseAccelTimeElapsed = 0.0f;
        }
        ((PhySys.Controller)this).wakeup();
        return cruiseEngaged;
    }

    public virtual void simulate(float delta)
    {
        if (!IsFunctioning())
        {
            return;
        }
        CShip? ship = CShip.cast(owner);
        float thrust;
        float draw;
        if (cruiseEngaged)
        {
            if (cruiseChargeTimeElapsed < EngineArch()!.cruiseChargeTime)
            {
                thrust = GetThrust(ship!.get_throttle());
            }
            else
            {
                cruiseAccelTimeElapsed += delta;
                float ramp = 1.0f;
                if (cruiseAccelTimeElapsed < EngineEquipConsts.CRUISE_ACCEL_TIME)
                {
                    ramp = cruiseAccelTimeElapsed / EngineEquipConsts.CRUISE_ACCEL_TIME;
                }
                thrust = GetCruiseThrust(ship!.get_throttle()) * ramp;
            }
            draw = GetCruisePowerDraw();
        }
        else
        {
            float throttle = ship!.get_throttle();
            draw = GetPowerDraw(throttle);
            thrust = GetThrust(throttle);
        }

        float power = ship.get_power() - draw * delta;
        if (power >= 0.0f)
        {
            ship.set_power(power);
            if (thrust != 0.0f)
            {
                ((PhySys.Controller)this).push(ship.get_orientation().GetK(), -(thrust * delta));
            }
        }
    }
}

internal static partial class CEEngine_cpp
{
    public enum CruiseState
    {
        CRUISE_OFF = 0,
        CRUISE_DISRUPTED = 1,
        CRUISE_CHARGING = 2,
        CRUISE_CHARGED = 3,
    }
}
