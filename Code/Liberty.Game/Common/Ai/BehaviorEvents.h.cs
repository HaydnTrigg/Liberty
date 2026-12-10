
namespace Liberty.Game.Common;

public partial class DamageEvent
{
    public uint system;
    public uint inflictor;
    public uint ship;
    public uint equipType;
    public uint groupType;
    public int type;
    public float amount;
}

public partial class MissileEvent
{
    public uint owner;
    public uint missile;
}

public partial class ObjectGoneEvent
{
    public uint gate;
    public uint gateType;
    public uint ship;
}

public partial class TradelaneEvent
{
    public bool enter;
    public bool exitLane;
    public bool instant;
    public float position;
    public int unknown08;
    public uint ship;
    public uint target;
    public int nextRing;
}

public partial class FormationEvent
{
    public int value;
    public uint flags;
    public uint leader;
    public bool flag;
}
