using System.Collections.Generic;
using System.Globalization;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class EngineEquip : InternalEquip, ISwitchableController
{
    private Ship OwningShip => (Ship)Owner;

    public bool IsCruiseEngaged()
    {
        return CruiseEngaged;
    }

    public float GetCruiseChargeTime()
    {
        return EngineArchetype().CruiseChargeTime;
    }

    public float GetCruiseChargeTimeElapsed()
    {
        return CruiseChargeTimeElapsed;
    }

    public List<ExhaustNozzleInfo> Nozzles = [];
    public float LastThrottle;
    public float CruiseAccelerationTimeElapsed;
    public float CruiseChargeTimeElapsed;
    public bool CruiseEngaged;

    public SwitchableControllerState SwitchableControllerState { get; } = new();

    public PhysicsSystem.ControllerState ControllerState { get; } = new();

    public EngineEquip(Ship ship, ushort id, Archetype.Engine archetype, bool temporary) : base(EquipType.Engine, ship, id, archetype, temporary)
    {
        LastThrottle = 0.0f;
        CruiseAccelerationTimeElapsed = 0.0f;
        CruiseChargeTimeElapsed = 0.0f;
        CruiseEngaged = false;
        CacheString hardpointName = new();
        int hardpoint = -1;
        int nozzleCount = ship.ShipArchetype().ExhaustNozzleCount;
        for (int nozzleNumber = 1; nozzleNumber <= nozzleCount; nozzleNumber++)
        {
            BuildNozzleHardpointName(nozzleNumber, ref hardpointName);
            global::Liberty.Engine.Scene.HardpointInfo hardpointInfo = default;
            if (Hierarchy.FindHardpointInObjectSpace(Owner.GetIndex(), hardpointName.GetString(), ref hardpoint, ref hardpointInfo))
            {
                ExhaustNozzleInfo nozzle = new ExhaustNozzleInfo();
                nozzle.SubObjectId = ship.InstanceToSubObjectId(hardpoint);
                nozzle.Hardpoint = hardpoint;
                nozzle.Orientation = hardpointInfo.Orientation;
                nozzle.Position = hardpointInfo.Point;
                Nozzles.Add(nozzle);
            }
        }
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        ISwitchableController.Destruct(this);
        ControllerState.Delete();
        base.Destruct();
    }

    public Archetype.Engine EngineArchetype()
    {
        return (Archetype.Engine)archetype;
    }

    public new static EngineEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Engine)
        {
            return (EngineEquip)equip;
        }
        return null;
    }

    public static void BuildNozzleHardpointName(int number, ref CacheString name)
    {
        name.Value = StringCache.Allocate(string.Create(CultureInfo.InvariantCulture, $"HpEngine0{number}"), false);
    }

    public override bool IsFunctioning()
    {
        bool thrust = Nozzles.Count == 0 ? EngineArchetype().Indestructible : true;
        return base.IsFunctioning() && IsControllerEnabled() && thrust;
    }

    public override bool Activate(bool activate)
    {
        if (!activate)
        {
            EngageCruise(false, false);
        }
        bool active = base.Activate(activate);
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

    public override bool Update(float delta, UpdateLevel level)
    {
        if (IsFunctioning())
        {
            if (CruiseEngaged)
            {
                if (CruiseChargeTimeElapsed < EngineArchetype().CruiseChargeTime)
                {
                    float elapsed = CruiseChargeTimeElapsed;
                    CruiseChargeTimeElapsed += delta;
                    if (elapsed < 0.0f)
                    {
                        if (CruiseChargeTimeElapsed >= 0.0f)
                        {
                            CruiseState state = EngineArchetype().CruiseChargeTime > 0.0f ? CruiseState.Charging : CruiseState.Charged;
                            Notify(new CruiseStateNotification(state));
                        }
                    }
                    else
                    {
                        float chargeTime = EngineArchetype().CruiseChargeTime;
                        if (elapsed < chargeTime && CruiseChargeTimeElapsed >= chargeTime)
                        {
                            CruiseState state = CruiseState.Charged;
                            Notify(new CruiseStateNotification(state));
                        }
                    }
                }
            }
            else if (CruiseChargeTimeElapsed < 0.0f)
            {
                CruiseChargeTimeElapsed += delta;
                if (CruiseChargeTimeElapsed > 0.0f)
                {
                    CruiseChargeTimeElapsed = 0.0f;
                }
            }

            if (level != UpdateLevel.Dumb)
            {
                float throttle = OwningShip.GetThrottle();
                if (throttle != LastThrottle && throttle != 0.0f)
                {
                    ((PhysicsSystem.IController)this).Wakeup();
                    LastThrottle = throttle;
                }
            }
        }
        return base.Update(delta, level);
    }

    public override void NotifyCollisionGroupDestroyed(ushort group)
    {
        for (int index = 0; index < Nozzles.Count;)
        {
            if (Nozzles[index].SubObjectId == group)
            {
                Nozzles.RemoveAt(index);
                Notify(new CollisionGroupDestroyedNotification(group));
            }
            else
            {
                index++;
            }
        }
    }

    public override void EnableController()
    {
        if (IsActive())
        {
            ((ISwitchableController)this).ControlObject(Owner);
            return;
        }
    }

    public override void DisableController()
    {
        ISwitchableController.DisableController(this);
    }

    public override bool IsControllerEnabled()
    {
        return ISwitchableController.IsControllerEnabled(this);
    }

    public float GetLinearDrag()
    {
        return EngineArchetype().LinearDrag;
    }

    public float GetThrust(float throttle)
    {
        if (throttle < 0.0f)
        {
            throttle *= EngineArchetype().ReverseFraction;
        }
        return throttle * EngineArchetype().MaxForce;
    }

    public float GetPowerDraw(float throttle)
    {
        if (IsFunctioning())
        {
            return global::System.MathF.Abs(throttle) * EngineArchetype().PowerUsage;
        }
        return 0.0f;
    }

    public float GetCruiseDrag()
    {
        return GetLinearDrag() + EngineConstants.CruiseDrag;
    }

    public float GetCruiseThrust(float throttle)
    {
        return OwningShip.GetLinearDrag() * EngineConstants.CruisingSpeed * throttle;
    }

    public float GetCruisePowerDraw()
    {
        return EngineArchetype().CruisePowerUsage;
    }

    public void EngageCruise(bool engage, bool instant)
    {
        if (!IsActive() || CruiseEngaged == engage)
        {
            return;
        }
        CruiseEngaged = engage;
        if (engage)
        {
            OwningShip.SetThrottle(1.0f);
            if (instant)
            {
                CruiseChargeTimeElapsed = GetCruiseChargeTime();
                CruiseState state = CruiseState.Charged;
                Notify(new CruiseStateNotification(state));
                ((PhysicsSystem.IController)this).Wakeup();
                return;
            }

            float thrust = GetThrust(1.0f);
            float cruiseThrust = GetCruiseThrust(1.0f);
            CruiseAccelerationTimeElapsed = EngineConstants.CruiseAccelerationTime * thrust / cruiseThrust;
            if (CruiseChargeTimeElapsed >= 0.0f)
            {
                CruiseState state = CruiseState.Charging;
                Notify(new CruiseStateNotification(state));
                ((PhysicsSystem.IController)this).Wakeup();
                return;
            }
        }
        else
        {
            OwningShip.SetThrottle(1.0f);
            if (instant)
            {
                CruiseChargeTimeElapsed = -EngineConstants.CruiseDisruptTime;
                CruiseState state = CruiseState.Disrupted;
                Notify(new CruiseStateNotification(state));
            }
            else
            {
                if (CruiseChargeTimeElapsed > 0.0f)
                {
                    CruiseChargeTimeElapsed = 0.0f;
                }
                CruiseState state = CruiseState.Off;
                Notify(new CruiseStateNotification(state));
            }
            CruiseAccelerationTimeElapsed = 0.0f;
        }
        ((PhysicsSystem.IController)this).Wakeup();
    }

    public virtual void Simulate(float delta)
    {
        if (!IsFunctioning())
        {
            return;
        }
        Ship ship = OwningShip;
        float thrust;
        float draw;
        if (CruiseEngaged)
        {
            if (CruiseChargeTimeElapsed < EngineArchetype().CruiseChargeTime)
            {
                thrust = GetThrust(ship.GetThrottle());
            }
            else
            {
                CruiseAccelerationTimeElapsed += delta;
                float ramp = 1.0f;
                if (CruiseAccelerationTimeElapsed < EngineConstants.CruiseAccelerationTime)
                {
                    ramp = CruiseAccelerationTimeElapsed / EngineConstants.CruiseAccelerationTime;
                }
                thrust = GetCruiseThrust(ship.GetThrottle()) * ramp;
            }
            draw = GetCruisePowerDraw();
        }
        else
        {
            float throttle = ship.GetThrottle();
            draw = GetPowerDraw(throttle);
            thrust = GetThrust(throttle);
        }

        float power = ship.GetPower() - draw * delta;
        if (power >= 0.0f)
        {
            ship.SetPower(power);
            if (thrust != 0.0f)
            {
                ((PhysicsSystem.IController)this).Push(ship.GetOrientation().GetK(), -(thrust * delta));
            }
        }
    }

    public enum CruiseState
    {
        Off,
        Disrupted,
        Charging,
        Charged,
    }
}
