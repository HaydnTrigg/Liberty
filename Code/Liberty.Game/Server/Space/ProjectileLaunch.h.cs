
namespace Liberty.Game.Server;

public partial class MineLaunch
{
    public MineLaunch()
    {
        ownerPlayer = 0;
        ownerID = 0;
        launcherID = SUBOBJ_ID_NONE;
        mine = null;
    }

    public uint ownerPlayer;
    public uint ownerID;
    public ushort launcherID;
    public Archetype.Mine? mine;
    public Vector position;
    public Matrix3 orientation;
    public Vector velocity;
}

public partial class CounterMeasureLaunch
{
    public CounterMeasureLaunch()
    {
        ownerPlayer = 0;
        ownerID = 0;
        launcherID = SUBOBJ_ID_NONE;
        counterMeasure = null;
    }

    public uint ownerPlayer;
    public uint ownerID;
    public ushort launcherID;
    public Archetype.CounterMeasure? counterMeasure;
    public Vector position;
    public Matrix3 orientation;
    public Vector velocity;
}

public partial class MunitionLaunch
{
    public MunitionLaunch()
    {
        ownerPlayer = 0;
        ownerID = 0;
        launcherID = SUBOBJ_ID_NONE;
        munition = null;
        targetID = 0;
        targetSubObj = SUBOBJ_ID_NONE;
    }

    public uint ownerPlayer;
    public uint ownerID;
    public ushort launcherID;
    public Archetype.Munition? munition;
    public Vector position;
    public Matrix3 orientation;
    public Vector velocity;
    public uint targetID;
    public ushort targetSubObj;
}

public partial class ProjectileLaunch
{
    public uint ownerID;
    public Archetype.Munition? munition;
    public ushort launcherID;
    public Vector position;
    public Matrix3 orientation;
    public Vector velocity;
}

public partial class LootLaunch
{
    public LootLaunch()
    {
        id = 0;
        crate = null;
        hitPts = 0.0f;
        contents = null;
        contentsHitPts = 0.0f;
        units = 0;
        flag = 0;
        infocard = 0;
        canAITractor = true;
        temporary = false;
    }

    public uint id;
    public Archetype.Equipment? crate;
    public float hitPts;
    public Archetype.Equipment? contents;
    public float contentsHitPts;
    public uint units;
    public uint flag;
    public uint infocard;
    public Vector velocity;
    public Vector position;
    public Matrix3 orientation;
    public Vector angularVelocity;
    public bool canAITractor;
    public bool temporary;

    public LootLaunch Clone()
    {
        return (LootLaunch)MemberwiseClone();
    }
}
