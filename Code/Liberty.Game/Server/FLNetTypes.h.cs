
namespace Liberty.Game.Server;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 4)]
public partial struct CHAT_ID
{
    public CHAT_ID()
    {
        id = 0;
        channel = false;
    }

    public CHAT_ID(uint client)
    {
        id = (ushort)client;
        channel = false;
    }

    public CHAT_ID(ushort number, bool is_channel)
    {
        id = number;
        channel = is_channel;
    }

    public static bool operator ==(CHAT_ID left, CHAT_ID right)
    {
        return left.value() == right.value();
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is CHAT_ID other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return (int)value();
    }

    public static bool operator !=(CHAT_ID left, CHAT_ID right)
    {
        return left.value() != right.value();
    }

    public static implicit operator CHAT_ID(uint client) => new CHAT_ID(client);

    public readonly uint value()
    {
        return id | ((uint)(channel ? 1 : 0) << 16);
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public ushort id;
    [global::System.Runtime.InteropServices.FieldOffset(2)] public bool channel;
}

public partial class XFireWeaponInfo
{
    public XFireWeaponInfo()
    {
        @object = 0;
        target = new Vector(float.MaxValue, float.MaxValue, float.MaxValue);
    }

    public uint @object;
    public Vector target;
    public StdVector<ushort> hpIds = new();
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 24)]
public partial struct GroupPosition
{
    public GroupPosition()
    {
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    [global::System.Runtime.InteropServices.FieldOffset(12)] public uint @base = 0;
    [global::System.Runtime.InteropServices.FieldOffset(16)] public uint system = 0;
    [global::System.Runtime.InteropServices.FieldOffset(20)] public int reputation = 0;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
public partial struct VisitEntry
{
    public VisitEntry()
    {
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint id = 0;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public byte flags = 0;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 20)]
public partial struct BestPathWaypoint
{
    public BestPathWaypoint()
    {
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    [global::System.Runtime.InteropServices.FieldOffset(12)] public uint @object = 0;
    [global::System.Runtime.InteropServices.FieldOffset(16)] public uint system = 0;
}

public partial class BestPath : IClone<BestPath>
{
    public uint id = 0;
    public bool failed = false;
    public StdVector<BestPathWaypoint> waypoints = new();

    public BestPath Clone()
    {
        BestPath copy = new BestPath();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BestPath other)
    {
        id = other.id;
        failed = other.failed;
        waypoints.CopyFrom(other.waypoints);
    }
}

public partial class MissionLogData : IClone<MissionLogData>
{
    public int type = 0;
    public StdList<FmtStr> entries = new(() => new FmtStr());

    public MissionLogData Clone()
    {
        MissionLogData copy = new MissionLogData();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionLogData other)
    {
        type = other.type;
        if (!ReferenceEquals(entries, other.entries))
        {
            entries.clear();
            foreach (FmtStr entry in other.entries)
            {
                entries.push_back(entry.Clone());
            }
        }
    }
}

public partial class XTractorObjects
{
    public uint ship;
    public ushort tractor;
    public StdVector<uint> objects = new();
}

public partial class XActivateEquip
{
    public uint ship;
    public ushort id;
    public bool activate;
}

public partial class XActivateCruise
{
    public uint ship;
    public bool activate;
    public bool disrupted;
}

public partial class XActivateThrusters
{
    public uint ship;
    public bool activate;
}

public partial class XGoTradelane
{
    public uint ship;
    public uint ring1;
    public uint ring2;
    public bool instant;
}

public partial class XSetTarget
{
    public uint ship;
    public ushort slot;
    public uint target;
    public ushort subObjID;
}

public partial class XJettisonCargo
{
    public uint ship;
    public ushort slot;
    public uint count;
}

public partial struct XSetManeuver
{
    public uint target;
    public uint ship;
    public uint maneuver;
}

public partial class SSPMunitionCollisionInfo
{
    public uint munition;
    public uint attacker;
    public uint target;
    public ushort targetSubObj;
}

public partial struct SSPBadLandsObjCollisionInfo
{
    public uint mine;
    public uint @object;
}

public partial struct SSPObjCollisionInfo
{
    public uint attacker;
    public uint target;
    public ushort targetSubObj;
    public float damage;
}

public partial struct SSPUseItem
{
    public uint ship;
    public ushort id;
    public ushort count;
}

public partial class SLoginInfo
{
    public ushort[] account = new ushort[80];
    public bool newAccount;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 514)]
public partial struct SLoginData
{
    [global::System.Runtime.InteropServices.FieldOffset(0)] public Array256<ushort> account;
    [global::System.Runtime.InteropServices.FieldOffset(512)] public bool newAccount;

    public void Zero()
    {
        this = default;
    }
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 64)]
public partial struct SCreateCharacterInfo
{
    [global::System.Runtime.InteropServices.FieldOffset(0)] public Array24<ushort> name;
    [global::System.Runtime.InteropServices.FieldOffset(48)] public uint nickName;
    [global::System.Runtime.InteropServices.FieldOffset(52)] public uint @base;
    [global::System.Runtime.InteropServices.FieldOffset(56)] public uint package;
    [global::System.Runtime.InteropServices.FieldOffset(60)] public uint pilot;
}

public partial class SSPObjUpdateInfo
{
    public uint objID;
    public Quaternion dir;
    public Vector pos;
    public double timestamp;
    public float throttle;
    public sbyte state;
}

public partial class SSPObjUpdateInfoSimple
{
    public uint objID;
    public Quaternion dir;
    public Vector pos;
    public float timestamp;
    public float throttle;
    public sbyte state;
}

public partial class FLPACKET_LOGINRESPONSE
{
    public byte result;
}

public partial class FLPACKET_ITEMTRACTORED
{
    public FLPACKET_ITEMTRACTORED()
    {
        loot = 0;
        ship = 0;
        tractor = SUBOBJ_ID_NONE;
        count = 0;
    }

    public uint loot;
    public uint ship;
    public ushort tractor;
    public ushort count;
}

public partial class FLPACKET_USEITEM
{
    public uint ship;
    public ushort id;
    public ushort count;
}

public partial class FLPACKET_DESTROYOBJECT
{
    public FLPACKET_DESTROYOBJECT()
    {
        id = 0;
        type = 0;
    }

    public uint id;
    public uint type;
}

public partial class FLPACKET_ACTIVATEOBJECT
{
    public uint id;
    public bool active;
    public uint index;
}

public partial class FLPACKET_CHARSELECTVERIFIED
{
    public uint vibe;
    public bool accepted;
}

public partial class FLPACKET_EXPLODEASTEROIDMINE
{
    public uint id;
    public Vector position;
}

public partial class FLPACKET_SYSTEM_SWITCH_OUT
{
    public uint ship;
    public uint gate;
}

public partial class FLPACKET_SYSTEM_SWITCH_IN
{
    public uint ship;
    public uint gateType;
    public Vector position;
    public Quaternion orientation;
}

public partial class FLPACKET_LAND
{
    public uint ship;
    public uint dockObject;
    public uint @base;
}

public partial class FLPACKET_LAUNCH
{
    public uint ship;
    public uint dockObject;
    public uint dockIndex;
    public Quaternion orientation;
    public Vector position;
}

public partial class FLPACKET_SETMISSIONOBJECTIVESTATE
{
    public uint missionId;
    public byte objective;
    public uint state;
}

public partial class FLPACKET_CREATEMINE
{
    public FLPACKET_CREATEMINE()
    {
        id = 0;
        archID = 0;
        ownerID = 0;
        launcherID = SUBOBJ_ID_NONE;
        position = new Vector(0.0f, 0.0f, 0.0f);
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint id;
    public uint archID;
    public uint ownerID;
    public ushort launcherID;
    public Vector position;
    public Quaternion orientation;
    public Vector velocity;
    public Vector angularVelocity;
}

public partial class FLPACKET_CREATEGUIDED
{
    public uint id;
    public Vector position;
    public Quaternion orientation;
    public uint targetID;
    public ushort targetSubObj;
    public uint archID;
    public uint ownerID;
    public ushort launcherID;
}

public partial class FLPACKET_SETCAMERA
{
    public Vector position;
    public Quaternion orientation;
}

public partial class FLPACKET_BURNFUSE
{
    public FLPACKET_BURNFUSE()
    {
        inflictor = 0;
        @object = 0;
        fuseId = 0;
        subObj = SUBOBJ_ID_NONE;
        time = 0.0f;
        lifetime = -1.0f;
        ignite = 1;
    }

    public uint inflictor;
    public uint @object;
    public uint fuseId;
    public ushort subObj;
    public float time;
    public float lifetime;
    public byte ignite;
}

public partial class FLPACKET_CREATELOOT_ITEM
{
    public FLPACKET_CREATELOOT_ITEM()
    {
        id = 0;
        contentsArchID = 0;
        contentsHitPts = 0;
        units = 0;
        archID = 0;
        hitPts = 0;
        name = 0;
        temporary = false;
        flagged = false;
    }

    public uint id;
    public uint contentsArchID;
    public float contentsHitPts;
    public uint units;
    public uint archID;
    public float hitPts;
    public uint name;
    public Vector position;
    public Quaternion orientation;
    public Vector velocity;
    public bool temporary;
    public bool flagged;
}

public partial class FLPACKET_CREATELOOT
{
    public FLPACKET_CREATELOOT()
    {
        items = null;
        count = 0;
    }

    public uint ownerID;
    public uint kind;
    public FLPACKET_CREATELOOT_ITEM[]? items;
    public byte count;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
public partial struct FLPACKET_REPRELATION
{
    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint group;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public float feeling;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
public partial struct ShipTypeKills
{
    public ShipTypeKills()
    {
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint type = 0;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public int count = 0;
}

public partial class PlayerStats : IClone<PlayerStats>
{
    public int missionsCompleted = 0;
    public float timePlayed = 0.0f;
    public int systemsVisited = 0;
    public int basesVisited = 0;
    public int holesVisited = 0;
    public int rank = 0;
    public int worth = 0;
    public int moneyToNextRank = 0;
    public StdVector<ShipTypeKills> kills = new();
    public StdVector<FLPACKET_REPRELATION> feelings = new();

    public PlayerStats Clone()
    {
        PlayerStats copy = new PlayerStats();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PlayerStats other)
    {
        missionsCompleted = other.missionsCompleted;
        timePlayed = other.timePlayed;
        systemsVisited = other.systemsVisited;
        basesVisited = other.basesVisited;
        holesVisited = other.holesVisited;
        rank = other.rank;
        worth = other.worth;
        moneyToNextRank = other.moneyToNextRank;
        kills.CopyFrom(other.kills);
        feelings.CopyFrom(other.feelings);
    }
}

public partial class FLPACKET_SETREPUTATION
{
    public FLPACKET_SETREPUTATION()
    {
        relations = null;
        relationCount = 0;
        name[0] = 0;
    }

    public int vibe;
    public float attitude;
    public uint affiliation;
    public uint rank;
    public FLPACKET_REPRELATION[]? relations;
    public byte relationCount;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public ushort[] name = new ushort[24];
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 148)]
public partial struct FLPACKET_SETDIRECTIVE
{
    public FLPACKET_SETDIRECTIVE()
    {
        dockUseIndex = 0;
        delayTime = 0;
        dockTarget = 0;
        dockDirectionRing = 0;
        dockIndex = -1;
        paceObject = 0;
        paceNearDistance = 0;
        paceFarDistance = 0;
        followTarget = 0;
        followDistance = 0;
        followOffset = new Vector(0, 0, 0);
        followMaxRange = 0;
        gotoType = 3;
        gotoPosition = new Vector(0, 0, 0);
        gotoTarget = 0;
        gotoSpline0 = new Vector(0, 0, 0);
        gotoSpline1 = new Vector(0, 0, 0);
        gotoSpline2 = new Vector(0, 0, 0);
        gotoSpline3 = new Vector(0, 0, 0);
        gotoRange = 0;
        gotoThrust = 0;
        gotoKeepMoving = 0;
        gotoForceCruise = 0;
        gotoNoCruise = 0;
        gotoNoAvoidance = 0;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint kind;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public byte dockUseIndex;
    [global::System.Runtime.InteropServices.FieldOffset(12)] public float delayTime;
    [global::System.Runtime.InteropServices.FieldOffset(16)] public uint dockTarget;
    [global::System.Runtime.InteropServices.FieldOffset(20)] public uint dockDirectionRing;
    [global::System.Runtime.InteropServices.FieldOffset(24)] public int dockIndex;
    [global::System.Runtime.InteropServices.FieldOffset(28)] public uint paceObject;
    [global::System.Runtime.InteropServices.FieldOffset(32)] public float paceNearDistance;
    [global::System.Runtime.InteropServices.FieldOffset(36)] public float paceFarDistance;
    [global::System.Runtime.InteropServices.FieldOffset(40)] public uint followTarget;
    [global::System.Runtime.InteropServices.FieldOffset(44)] public float followDistance;
    [global::System.Runtime.InteropServices.FieldOffset(48)] public Vector followOffset;
    [global::System.Runtime.InteropServices.FieldOffset(60)] public float followMaxRange;
    [global::System.Runtime.InteropServices.FieldOffset(64)] public uint gotoType;
    [global::System.Runtime.InteropServices.FieldOffset(68)] public Vector gotoPosition;
    [global::System.Runtime.InteropServices.FieldOffset(80)] public uint gotoTarget;
    [global::System.Runtime.InteropServices.FieldOffset(84)] public Vector gotoSpline0;
    [global::System.Runtime.InteropServices.FieldOffset(96)] public Vector gotoSpline1;
    [global::System.Runtime.InteropServices.FieldOffset(108)] public Vector gotoSpline2;
    [global::System.Runtime.InteropServices.FieldOffset(120)] public Vector gotoSpline3;
    [global::System.Runtime.InteropServices.FieldOffset(132)] public float gotoRange;
    [global::System.Runtime.InteropServices.FieldOffset(136)] public float gotoThrust;
    [global::System.Runtime.InteropServices.FieldOffset(140)] public byte gotoKeepMoving;
    [global::System.Runtime.InteropServices.FieldOffset(142)] public byte gotoForceCruise;
    [global::System.Runtime.InteropServices.FieldOffset(143)] public byte gotoNoCruise;
    [global::System.Runtime.InteropServices.FieldOffset(144)] public byte gotoNoAvoidance;
}

public partial class FLPACKET_REQUESTSPACESCRIPT
{
    public uint @object;
    public string script { get; set => field = Text.Fit(value, 259); } = "";
    public Vector position;
    public int kind;
}

public partial class FLPACKET_SETMISSIONMESSAGE
{
    public FmtStr text = new();
    public uint type;
}

public partial class FLPACKET_MISSIONOBJECTIVE
{
    public FmtStr text = new();
    public uint state;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FLPACKET_SETMISSIONOBJECTIVES
{
    public uint missionId;
    public FLPACKET_MISSIONOBJECTIVE[]? objectives;
    public uint objectiveCount;
    public FmtStr title = new();
    public FmtStr text = new();
    public byte missionType;
}

public partial class CEqObjCreateInfo
{
    public CEqObjCreateInfo()
    {
        id = 0;
        archID = 0;
        @base = 0;
        vibe = -1;
        voiceID = 0;
        hitPts = -1;
        loadout = 0;
        flagged = false;
    }

    public virtual void Clear()
    {
        id = 0;
        archID = 0;
        @base = 0;
        vibe = -1;
        voiceID = 0;
        loadout = 0;
        flagged = false;
        equipment.equip.clear();
        collisionGroups.clear();
    }

    public uint id;
    public uint archID;
    public uint @base;
    public int vibe;
    public Costume costume = new();
    public uint voiceID;
    public Vector pos;
    public Quaternion orientation;
    public int hitPts;
    public uint loadout;
    public EquipDescVector equipment = new();
    public StdList<CollisionGroupDesc> collisionGroups = new();
    public bool flagged;
}

public partial class CShipCreateInfo : CEqObjCreateInfo, IClone<CShipCreateInfo>
{
    public CShipCreateInfo()
    {
        ownerPlayer = 0;
        rank = 0;
        playerVibe = -1;
        groupID = 0;
        usingTradelane = false;
    }

    public override void Clear()
    {
        base.Clear();
        ownerPlayer = 0;
        rank = 0;
        playerVibe = -1;
        groupID = 0;
        usingTradelane = false;
    }

    public uint ownerPlayer;
    public uint rank;
    public Vector velocity;
    public Vector angularVelocity;
    public int playerVibe;
    public uint groupID;
    public bool usingTradelane;

    public CShipCreateInfo Clone()
    {
        CShipCreateInfo copy = new CShipCreateInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CShipCreateInfo other)
    {
        id = other.id;
        archID = other.archID;
        @base = other.@base;
        vibe = other.vibe;
        costume = other.costume;
        voiceID = other.voiceID;
        pos = other.pos;
        orientation = other.orientation;
        hitPts = other.hitPts;
        loadout = other.loadout;
        equipment.CopyFrom(other.equipment);
        collisionGroups.CopyFrom(other.collisionGroups);
        flagged = other.flagged;
        ownerPlayer = other.ownerPlayer;
        rank = other.rank;
        velocity = other.velocity;
        angularVelocity = other.angularVelocity;
        playerVibe = other.playerVibe;
        groupID = other.groupID;
        usingTradelane = other.usingTradelane;
    }
}

public partial class CSolarCreateInfo : CEqObjCreateInfo
{
    public CSolarCreateInfo()
    {
        dynamic = false;
        observerReputation = -1;
    }

    public bool dynamic;
    public int observerReputation;
}

public partial struct CCharacterSet
{
}

public partial class FLPACKET_CHARACTERINFO
{
    public OwnerList<CCharacterSet.CharacterInfo> characters = new();
    public uint failedSaves;
}

public partial struct CCharacterSet
{
    public partial class CharacterInfo : IClone<CharacterInfo>
    {
        public CharacterInfo()
        {
            isRestart = false;
            isAutoSave = false;
            inUse = false;
            descriptionIds = 0;
            fileTimeLow = 0;
            fileTimeHigh = 0;
            shipArch = 0;
            money = 0;
            hullStatus = 0;
            system = 0;
            @base = 0;
            room = 0;
            voice = 0;
            rank = 0;
        }

        public CHARACTER_ID id = new();
        public bool isRestart;
        public bool isAutoSave;
        public bool inUse;
        public string name = "";
        public string description = "";
        public uint descriptionIds;
        public uint fileTimeLow;
        public uint fileTimeHigh;
        public uint shipArch;
        public uint money;
        public float hullStatus;
        public EquipDescList equipment = new();
        public StdList<CollisionGroupDesc> collisionGroups = new();
        public uint system;
        public uint @base;
        public uint room;
        public uint voice;
        public uint rank;
        public Costume costume = new();
        public Costume commCostume = new();

        public CharacterInfo Clone()
        {
            CharacterInfo copy = new CharacterInfo();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CharacterInfo other)
        {
            id = other.id;
            isRestart = other.isRestart;
            isAutoSave = other.isAutoSave;
            inUse = other.inUse;
            name = other.name;
            description = other.description;
            descriptionIds = other.descriptionIds;
            fileTimeLow = other.fileTimeLow;
            fileTimeHigh = other.fileTimeHigh;
            shipArch = other.shipArch;
            money = other.money;
            hullStatus = other.hullStatus;
            equipment.CopyFrom(other.equipment);
            collisionGroups.CopyFrom(other.collisionGroups);
            system = other.system;
            @base = other.@base;
            room = other.room;
            voice = other.voice;
            rank = other.rank;
            costume = other.costume;
            commCostume = other.commCostume;
        }
    }
}

public static partial class Globals
{
    public static readonly CHAT_ID CHATID_CONSOLE = new(0, false);
    public static readonly CHAT_ID CHATID_UNIVERSE = new(0, true);
    public static readonly CHAT_ID CHATID_SYSTEM = new(1, true);
    public static readonly CHAT_ID CHATID_LOCAL = new(2, true);
    public static readonly CHAT_ID CHATID_GROUP = new(3, true);
    public static readonly CHAT_ID CHATID_GROUP_CONTROL = new(4, true);
}
