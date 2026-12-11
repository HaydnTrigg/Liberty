using System.Collections.Generic;

namespace Liberty.Game.Server;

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

    public ushort id;
    public bool channel;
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
    public global::System.Collections.Generic.List<ushort> hpIds = new();
}

public partial struct GroupPosition
{
    public GroupPosition()
    {
    }

    public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    public uint @base = 0;
    public uint system = 0;
    public int reputation = 0;
}

public enum TradeResult : uint
{
    STOPPED = 0,
    DONE = 1,
    REFUSED = 2,
    MISSING = 3,
    ENDED = 4,
    NO_ROOM = 5,
    BUSY = 6,
}

public partial struct VisitEntry
{
    public VisitEntry()
    {
    }

    public uint id = 0;
    public VisitFlags flags = VisitFlags.NONE;
}

public partial struct BestPathWaypoint
{
    public BestPathWaypoint()
    {
    }

    public Vector position = new Vector(0.0f, 0.0f, 0.0f);
    public uint @object = 0;
    public uint system = 0;
}

public partial class BestPath
{
    public uint id = 0;
    public bool failed = false;
    public global::System.Collections.Generic.List<BestPathWaypoint> waypoints = new();

    public void CopyFrom(BestPath other)
    {
        id = other.id;
        failed = other.failed;
        waypoints.Clear();
        waypoints.AddRange(other.waypoints);
    }
}

public partial class MissionLogData
{
    public int type = 0;
    public global::System.Collections.Generic.List<FmtStr> entries = new();

    public void CopyFrom(MissionLogData other)
    {
        type = other.type;
        if (!ReferenceEquals(entries, other.entries))
        {
            entries.Clear();
            foreach (FmtStr entry in other.entries)
            {
                entries.Add(entry.Clone());
            }
        }
    }
}

public partial class XTractorObjects
{
    public uint ship;
    public ushort tractor;
    public global::System.Collections.Generic.List<uint> objects = new();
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
    public const int ACCOUNT_CHARS = 39;

    public string account = "";
    public bool newAccount;
}

public partial class SCreateCharacterInfo
{
    public const int NAME_CHARS = 23;

    public string name = "";
    public uint nickName;
    public uint @base;
    public uint package;
    public uint pilot;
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
    public ObjectType gateType;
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
        ignite = true;
    }

    public uint inflictor;
    public uint @object;
    public uint fuseId;
    public ushort subObj;
    public float time;
    public float lifetime;
    public bool ignite;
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

public partial struct FLPACKET_REPRELATION
{
    public uint group;
    public float feeling;
}

public partial struct ShipTypeKills
{
    public ShipTypeKills()
    {
    }

    public uint type = 0;
    public int count = 0;
}

public partial class PlayerStats
{
    public int missionsCompleted = 0;
    public float timePlayed = 0.0f;
    public int systemsVisited = 0;
    public int basesVisited = 0;
    public int holesVisited = 0;
    public int rank = 0;
    public int worth = 0;
    public int moneyToNextRank = 0;
    public global::System.Collections.Generic.List<ShipTypeKills> kills = new();
    public global::System.Collections.Generic.List<FLPACKET_REPRELATION> feelings = new();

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
        kills.Clear();
        kills.AddRange(other.kills);
        feelings.Clear();
        feelings.AddRange(other.feelings);
    }
}

public partial class FLPACKET_SETREPUTATION
{
    public const int NAME_CHARS = 23;

    public FLPACKET_SETREPUTATION()
    {
        relations = null;
        relationCount = 0;
    }

    public int vibe;
    public float attitude;
    public uint affiliation;
    public uint rank;
    public FLPACKET_REPRELATION[]? relations;
    public byte relationCount;
    public FmtStr firstName = new();
    public FmtStr secondName = new();
    public string name = "";
}

public partial struct FLPACKET_SETDIRECTIVE
{
    public FLPACKET_SETDIRECTIVE()
    {
        dockUseIndex = false;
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
        gotoKeepMoving = false;
        gotoForceCruise = false;
        gotoNoCruise = false;
        gotoNoAvoidance = false;
    }

    public uint kind;
    public bool dockUseIndex;
    public float delayTime;
    public uint dockTarget;
    public uint dockDirectionRing;
    public int dockIndex;
    public uint paceObject;
    public float paceNearDistance;
    public float paceFarDistance;
    public uint followTarget;
    public float followDistance;
    public Vector followOffset;
    public float followMaxRange;
    public uint gotoType;
    public Vector gotoPosition;
    public uint gotoTarget;
    public Vector gotoSpline0;
    public Vector gotoSpline1;
    public Vector gotoSpline2;
    public Vector gotoSpline3;
    public float gotoRange;
    public float gotoThrust;
    public bool gotoKeepMoving;
    public bool gotoForceCruise;
    public bool gotoNoCruise;
    public bool gotoNoAvoidance;
}

public partial class FLPACKET_REQUESTSPACESCRIPT
{
    public uint @object;
    public string script = "";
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
        equipment.equip.Clear();
        collisionGroups.Clear();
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
    public List<CollisionGroupDesc> collisionGroups = new();
    public bool flagged;
}

public partial class CShipCreateInfo : CEqObjCreateInfo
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
        collisionGroups.Clear();
        collisionGroups.AddRange(other.collisionGroups);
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
    public partial class CharacterInfo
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
        public List<CollisionGroupDesc> collisionGroups = new();
        public uint system;
        public uint @base;
        public uint room;
        public uint voice;
        public uint rank;
        public Costume costume = new();
        public Costume commCostume = new();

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
            collisionGroups.Clear();
            collisionGroups.AddRange(other.collisionGroups);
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
    public static string FieldText(string text, int limit)
    {
        int end = text.IndexOf('\0');
        return text.Substring(0, global::System.Math.Min(end < 0 ? text.Length : end, limit));
    }

    public static readonly CHAT_ID CHATID_CONSOLE = new(0, false);
    public static readonly CHAT_ID CHATID_UNIVERSE = new(0, true);
    public static readonly CHAT_ID CHATID_SYSTEM = new(1, true);
    public static readonly CHAT_ID CHATID_LOCAL = new(2, true);
    public static readonly CHAT_ID CHATID_GROUP = new(3, true);
    public static readonly CHAT_ID CHATID_GROUP_CONTROL = new(4, true);
}
