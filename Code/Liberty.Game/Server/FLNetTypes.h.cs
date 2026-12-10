
namespace Liberty.Game.Server;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 4)]
public partial struct CHAT_ID
{
    public CHAT_ID()
    {
        id = 0;
        channel = false;
        unknown03 = 0;
    }

    public CHAT_ID(uint client)
    {
        id = (ushort)client;
        channel = false;
        unknown03 = 0;
    }

    public CHAT_ID(ushort number, bool is_channel)
    {
        id = number;
        channel = is_channel;
        unknown03 = 0;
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
        return id | ((uint)(channel ? 1 : 0) << 16) | ((uint)unknown03 << 24);
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public ushort id;
    [global::System.Runtime.InteropServices.FieldOffset(2)] public bool channel;
    [global::System.Runtime.InteropServices.FieldOffset(3)] public byte unknown03;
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
    public ushort unknown04;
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
    public bool unknown05;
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
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
}

public partial struct SGFGoodBuyInfo
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
    public uint unknown0C;
}

public partial struct SGFGoodSellInfo
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
}

public partial struct SGFGoodVaporizedInfo
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
}

public partial class SSPMunitionCollisionInfo
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
    public ushort unknown0C;
    public Vector pos;
}

public partial struct SSPBadLandsObjCollisionInfo
{
    public uint unknown00;
    public uint unknown04;
    public ushort unknown08;
}

public partial struct SSPObjCollisionInfo
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
    public ushort unknown0C;
    public float unknown10;
}

public partial struct SSPUseItem
{
    public uint unknown00;
    public ushort unknown04;
    public ushort unknown06;
}

public partial class SLoginInfo
{
    public ushort[] account = new ushort[80];
    public ushort[] unknownA0 = new ushort[16];
    public bool unknownC0;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 1026)]
public partial struct SLoginData
{
    [global::System.Runtime.InteropServices.FieldOffset(0)] public Array256<ushort> account;
    [global::System.Runtime.InteropServices.FieldOffset(512)] public Array256<ushort> unknown200;
    [global::System.Runtime.InteropServices.FieldOffset(1024)] public bool unknown400;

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

public partial class SCreateCharacterData
{
    public ushort[] name = new ushort[64];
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
    public byte unknown00;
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
    public uint unknown00;
    public ushort unknown04;
    public ushort unknown06;
}

public partial class FLPACKET_ADJUSTATTITUDE
{
    public uint unknown00;
    public float unknown04;
}

public partial class FLPACKET_DESTROYOBJECT
{
    public FLPACKET_DESTROYOBJECT()
    {
        unknown00 = 0;
        unknown04 = 0;
    }

    public uint unknown00;
    public uint unknown04;
}

public partial class FLPACKET_ACTIVATEOBJECT
{
    public uint id;
    public bool active;
    public uint index;
}

public partial class FLPACKET_CHARSELECTVERIFIED
{
    public uint unknown00;
    public double unknown08;
    public bool accepted;
}

public partial class FLPACKET_EXPLODEASTEROIDMINE
{
    public uint id;
    public Vector position;
}

public partial class FLPACKET_SYSTEM_SWITCH_OUT
{
    public uint unknown00;
    public uint unknown04;
}

public partial class FLPACKET_SYSTEM_SWITCH_IN
{
    public uint unknown00;
    public uint unknown04;
    public Vector unknown08;
    public Quaternion unknown14;
}

public partial class FLPACKET_LAND
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
}

public partial class FLPACKET_LAUNCH
{
    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
    public Quaternion unknown0C;
    public Vector unknown1C;
}

public partial class FLPACKET_SETMISSIONOBJECTIVESTATE
{
    public uint unknown00;
    public byte unknown04;
    public uint unknown08;
}

public partial class FLPACKET_CFGINTERFACENOTIFICATION
{
    public uint unknown00;
    public uint unknown04;
    public byte unknown08;
}

public partial class FLPACKET_REPAIROBJECT
{
    public uint unknown00;
    public ushort unknown04;
    public uint unknown08;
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
        unknown44 = 0;
    }

    public uint id;
    public uint archID;
    public uint ownerID;
    public ushort launcherID;
    public Vector position;
    public Quaternion orientation;
    public Vector velocity;
    public Vector angularVelocity;
    public uint unknown44;
}

public partial class FLPACKET_CREATEGUIDED
{
    public uint id;
    public Vector position;
    public Quaternion orientation;
    public uint targetID;
    public ushort targetSubObj;
    public uint archID;
    public uint unknown2C;
    public uint ownerID;
    public ushort launcherID;
}

public partial class FLPACKET_SETCAMERA
{
    public Vector unknown00;
    public Quaternion unknown0C;
    public float unknown1C;
    public float unknown20;
}

public partial class FLPACKET_BURNFUSE
{
    public FLPACKET_BURNFUSE()
    {
        unknown00 = 0;
        unknown04 = 0;
        unknown08 = 0;
        unknown0C = SUBOBJ_ID_NONE;
        unknown10 = 0.0f;
        unknown14 = -1.0f;
        unknown18 = 1;
    }

    public uint unknown00;
    public uint unknown04;
    public uint unknown08;
    public ushort unknown0C;
    public float unknown10;
    public float unknown14;
    public byte unknown18;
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
        unknown44 = true;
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
    public bool unknown44;
    public bool temporary;
    public bool flagged;
}

public partial class FLPACKET_CREATELOOT
{
    public FLPACKET_CREATELOOT()
    {
        flagged = false;
        temporary = false;
        items = null;
        count = 0;
    }

    public uint ownerID;
    public uint unknown04;
    public bool flagged;
    public bool temporary;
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
    public int missionsAborted = 0;
    public int missionsFailed = 0;
    public float cashEarned = 0.0f;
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
        missionsAborted = other.missionsAborted;
        missionsFailed = other.missionsFailed;
        cashEarned = other.cashEarned;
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

    protected virtual void Destruct()
    {
        secondName.Delete();
        firstName.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FLPACKET_SETGROUPFEELINGS
{
    public string name { get; set => field = Text.Fit(value, 15); } = "";
    public FLPACKET_REPRELATION[]? relations;
    public byte relationCount;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 148)]
public partial struct FLPACKET_SETDIRECTIVE
{
    public FLPACKET_SETDIRECTIVE()
    {
        unknown04 = 0;
        unknown08 = 0;
        unknown0C = 0;
        unknown10 = 0;
        unknown14 = 0;
        unknown18 = -1;
        unknown1C = 0;
        unknown20 = 0;
        unknown24 = 0;
        unknown28 = 0;
        unknown2C = 0;
        unknown30 = new Vector(0, 0, 0);
        unknown3C = 0;
        unknown40 = 3;
        unknown44 = new Vector(0, 0, 0);
        unknown50 = 0;
        unknown54 = new Vector(0, 0, 0);
        unknown60 = new Vector(0, 0, 0);
        unknown6C = new Vector(0, 0, 0);
        unknown78 = new Vector(0, 0, 0);
        unknown84 = 0;
        unknown88 = 0;
        unknown8C = 0;
        unknown8D = 0;
        unknown8E = 0;
        unknown8F = 0;
        unknown90 = 0;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public uint kind;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public uint unknown04;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public byte unknown08;
    [global::System.Runtime.InteropServices.FieldOffset(12)] public float unknown0C;
    [global::System.Runtime.InteropServices.FieldOffset(16)] public uint unknown10;
    [global::System.Runtime.InteropServices.FieldOffset(20)] public uint unknown14;
    [global::System.Runtime.InteropServices.FieldOffset(24)] public int unknown18;
    [global::System.Runtime.InteropServices.FieldOffset(28)] public uint unknown1C;
    [global::System.Runtime.InteropServices.FieldOffset(32)] public float unknown20;
    [global::System.Runtime.InteropServices.FieldOffset(36)] public float unknown24;
    [global::System.Runtime.InteropServices.FieldOffset(40)] public uint unknown28;
    [global::System.Runtime.InteropServices.FieldOffset(44)] public float unknown2C;
    [global::System.Runtime.InteropServices.FieldOffset(48)] public Vector unknown30;
    [global::System.Runtime.InteropServices.FieldOffset(60)] public float unknown3C;
    [global::System.Runtime.InteropServices.FieldOffset(64)] public uint unknown40;
    [global::System.Runtime.InteropServices.FieldOffset(68)] public Vector unknown44;
    [global::System.Runtime.InteropServices.FieldOffset(80)] public uint unknown50;
    [global::System.Runtime.InteropServices.FieldOffset(84)] public Vector unknown54;
    [global::System.Runtime.InteropServices.FieldOffset(96)] public Vector unknown60;
    [global::System.Runtime.InteropServices.FieldOffset(108)] public Vector unknown6C;
    [global::System.Runtime.InteropServices.FieldOffset(120)] public Vector unknown78;
    [global::System.Runtime.InteropServices.FieldOffset(132)] public float unknown84;
    [global::System.Runtime.InteropServices.FieldOffset(136)] public float unknown88;
    [global::System.Runtime.InteropServices.FieldOffset(140)] public byte unknown8C;
    [global::System.Runtime.InteropServices.FieldOffset(141)] public byte unknown8D;
    [global::System.Runtime.InteropServices.FieldOffset(142)] public byte unknown8E;
    [global::System.Runtime.InteropServices.FieldOffset(143)] public byte unknown8F;
    [global::System.Runtime.InteropServices.FieldOffset(144)] public byte unknown90;
}

public partial class FLPACKET_REQUESTSPACESCRIPT
{
    public uint unknown000;
    public string script { get; set => field = Text.Fit(value, 259); } = "";
    public Vector unknown108;
    public int unknown114;
}

public partial class FLPACKET_REPLACEMISSIONOBJECTIVE
{
    public uint unknown00;
    public FmtStr text = new();
    public uint unknown1C;
    public byte unknown20;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FLPACKET_SETMISSIONMESSAGE
{
    public FmtStr text = new();
    public uint unknown18;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FLPACKET_MISSIONOBJECTIVE
{
    public FmtStr text = new();
    public uint unknown18;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class FLPACKET_SETMISSIONOBJECTIVES
{
    public uint unknown00;
    public FLPACKET_MISSIONOBJECTIVE[]? objectives;
    public uint objectiveCount;
    public FmtStr unknown0C = new();
    public FmtStr unknown24 = new();
    public byte unknown3C;

    protected virtual void Destruct()
    {
        unknown24.Delete();
        unknown0C.Delete();
    }

    public void Delete() => Destruct();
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
        unknown6C = 0;
        flagged = false;
    }

    protected virtual void Destruct()
    {
        damage.Delete();
        equipment.Delete();
    }

    public void Delete() => Destruct();

    public virtual void Clear()
    {
        id = 0;
        archID = 0;
        @base = 0;
        vibe = -1;
        voiceID = 0;
        unknown6C = 0;
        flagged = false;
        equipment.equip.clear();
        collisionGroups.clear();
        damage.damageEntries.clear();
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
    public uint unknown6C;
    public EquipDescVector equipment = new();
    public StdList<CollisionGroupDesc> collisionGroups = new();
    public DamageList damage = new();
    public bool flagged;
}

public partial class CShipCreateInfo : CEqObjCreateInfo, IClone<CShipCreateInfo>
{
    public CShipCreateInfo()
    {
        ownerPlayer = 0;
        groupName = 0;
        rank = 0;
        throttle = 0;
        playerVibe = -1;
        groupID = 0;
        usingTradelane = false;
    }

    public override void Clear()
    {
        base.Clear();
        ownerPlayer = 0;
        groupName = 0;
        rank = 0;
        throttle = 0;
        playerVibe = -1;
        groupID = 0;
        usingTradelane = false;
    }

    public uint ownerPlayer;
    public uint groupName;
    public uint rank;
    public Vector velocity;
    public Vector angularVelocity;
    public float throttle;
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
        unknown6C = other.unknown6C;
        equipment.CopyFrom(other.equipment);
        collisionGroups.CopyFrom(other.collisionGroups);
        damage.CopyFrom(other.damage);
        flagged = other.flagged;
        ownerPlayer = other.ownerPlayer;
        groupName = other.groupName;
        rank = other.rank;
        velocity = other.velocity;
        angularVelocity = other.angularVelocity;
        throttle = other.throttle;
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
        destructible = false;
        unknownB0 = -1;
    }

    public bool dynamic;
    public bool destructible;
    public int unknownB0;
}

public partial struct CCharacterSet
{
}

public partial class FLPACKET_CHARACTERINFO
{
    public OwnerList<CCharacterSet.CharacterInfo> characters = new();
    public uint unknown14;

    protected virtual void Destruct()
    {
        characters.Delete();
    }

    public void Delete() => Destruct();
}

public partial struct CCharacterSet
{
    public partial class CharacterInfo : IClone<CharacterInfo>
    {
        public CharacterInfo()
        {
            unknown200 = false;
            unknown201 = false;
            inUse = false;
            unknown224 = 0;
            unknown228 = 0;
            unknown22C = 0;
            unknown230 = 0;
            unknown234 = 0;
            unknown238 = 0;
            unknown23C = 0;
            unknown240 = 0;
            unknown244 = 0;
            unknown260 = 0;
            unknown264 = 0;
            unknown268 = 0;
            unknown26C = 0;
            unknown270 = 0;
        }

        public CHARACTER_ID id = new();
        public bool unknown200;
        public bool unknown201;
        public bool inUse;
        public string name = "";
        public string description = "";
        public uint unknown224;
        public uint unknown228;
        public uint unknown22C;
        public uint unknown230;
        public uint unknown234;
        public uint unknown238;
        public uint unknown23C;
        public uint unknown240;
        public float unknown244;
        public EquipDescList equipment = new();
        public StdList<CollisionGroupDesc> collisionGroups = new();
        public uint unknown260;
        public uint unknown264;
        public uint unknown268;
        public uint unknown26C;
        public uint unknown270;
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
            unknown200 = other.unknown200;
            unknown201 = other.unknown201;
            inUse = other.inUse;
            name = other.name;
            description = other.description;
            unknown224 = other.unknown224;
            unknown228 = other.unknown228;
            unknown22C = other.unknown22C;
            unknown230 = other.unknown230;
            unknown234 = other.unknown234;
            unknown238 = other.unknown238;
            unknown23C = other.unknown23C;
            unknown240 = other.unknown240;
            unknown244 = other.unknown244;
            equipment.CopyFrom(other.equipment);
            collisionGroups.CopyFrom(other.collisionGroups);
            unknown260 = other.unknown260;
            unknown264 = other.unknown264;
            unknown268 = other.unknown268;
            unknown26C = other.unknown26C;
            unknown270 = other.unknown270;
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
