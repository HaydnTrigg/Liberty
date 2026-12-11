
namespace Liberty.Game.Common;

public partial class DamageEvent
{
    public uint ship;
    public int type;
    public float amount;
}

public partial class MissileEvent
{
    public uint missile;
}

public partial class ManeuverEvent
{
    public uint maneuver;
}

public partial class ObjectGoneEvent
{
    public uint gate;
    public ObjectType gateType;
    public uint ship;
}

public partial class TradelaneEvent
{
    public bool enter;
    public bool exitLane;
    public bool instant;
    public uint ship;
    public uint target;
    public int nextRing;
}

public partial class FormationEvent
{
    public ObjectType targetType;
    public uint leader;
    public bool docking;
}
