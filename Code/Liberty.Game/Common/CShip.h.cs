global using static Liberty.Game.Common.BayState;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public enum BayState
{
    BAY_CLOSED = 0,
    BAY_CLOSING = 1,
    BAY_OPEN = 2,
    BAY_OPENING = 3,
}

public partial class CShip : CEqObj, PhySys.Controller
{
    public new partial class CreateParms : CEqObj.CreateParms
    {
        public CreateParms()
        {
            rank = 0;
            usingTradelane = false;
        }

        public uint rank;
        public bool usingTradelane;
    }

    public bool is_player()
    {
        return player;
    }

    public float get_throttle()
    {
        return throttle;
    }

    public ref readonly Vector get_axis_throttle()
    {
        return ref steering.GetAxisThrottle();
    }

    public float get_max_bank_angle()
    {
        return shiparch().maxBankAngle;
    }

    public float get_thrust_power()
    {
        return thrustPower;
    }

    public void set_thrust_power(float power)
    {
        thrustPower = power;
    }

    public float get_max_thrust_power()
    {
        return maxThrustPower;
    }

    public float get_thrust_power_ratio()
    {
        if (maxThrustPower <= 0.0f)
        {
            return 0.0f;
        }

        return thrustPower / maxThrustPower;
    }

    public void set_gun_stats_dirty()
    {
        gunStatsDirty = true;
    }

    public Archetype.Ship? shiparch()
    {
        return (Archetype.Ship?)archetype;
    }

    public const float JETTISON_CLEARANCE_TIME = 4.0f;

    public virtual void simulate(float delta)
    {
    }

    public new static CShip? cast(CObject? @object)
    {
        return @object != null && ((int)@object.objectClass & (int)CObject.Class.CSHIP_OBJECT) == (int)CObject.Class.CSHIP_OBJECT ? (CShip)@object : null;
    }

    public new static CShip? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public uint groupID;
    public Watcher<IObjRW> formationLeader = new();
    public Vector formationOffset;
    public List<Watcher<IObjRW>> formationFollowers = [];
    public Watcher<IObjRW> followLeader = new();
    public Vector followOffset;
    public List<Watcher<IObjRW>> followers = [];
    public List<Watcher<CShip>> targetedBy = [];
    public bool launchClear;
    public CSolar? atmosphereSolar;
    public Watcher<IObjRW> target = new();
    public ushort subTarget;
    public ContinualAnimHandle bayAnimation = new();
    public CSteering steering = new();
    public CNudgeEngine nudgeEngine = new();
    public CStrafeEngine strafeEngine = new();
    public float throttle;
    public float thrustPower;
    public float maxThrustPower;
    public uint bayOpenCount;
    public BayState bayState;
    public ActionDB actions = new();
    public float tradelaneSpeed;
    public bool usingTradelane;
    public bool player;
    public float angularDragFactor;
    public bool gunStatsDirty;
    public ShipGunStats gunStats = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
