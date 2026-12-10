
namespace Liberty.Game.Server;

public partial class CharacterData : IClone<CharacterData>
{
    public string fileName { get; set => field = Text.Fit(value, 511); } = "";
    public string name = "";
    public string description = "";
    public uint descripStrID;
    public FILETIME timeStamp;
    public uint shipArchetype;
    public int money;
    public int numKills;
    public int numMissionSuccesses;
    public int numMissionFailures;
    public float hullStatus;
    public EquipDescList equipment = new();
    public StdList<CollisionGroupDesc> collisionGroups = new();
    public float baseHullStatus;
    public EquipDescList baseEquipment = new();
    public StdList<CollisionGroupDesc> baseCollisionGroups = new();
    public uint @base;
    public uint lastBase;
    public uint room;
    public uint system;
    public Vector position;
    public Matrix3 orientation;
    public ID_String startingRing = new();
    public int rank;
    public StdVector<Reputation.Relation> relations = new(() => new Reputation.Relation());
    public uint affiliation;
    public Costume commCostume = new();
    public string voice { get; set => field = Text.Fit(value, 32 - 1); } = "";
    public Costume baseCostume = new();
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public string weaponGroups = "";
    public StdList<FmtStr> missionLog = new(() => new FmtStr());
    public int interfaceState;
    public StdMap<uint, sbyte> visits = new();

    public CharacterData Clone()
    {
        CharacterData copy = new CharacterData();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CharacterData other)
    {
        fileName = other.fileName;
        name = other.name;
        description = other.description;
        descripStrID = other.descripStrID;
        timeStamp = other.timeStamp;
        shipArchetype = other.shipArchetype;
        money = other.money;
        numKills = other.numKills;
        numMissionSuccesses = other.numMissionSuccesses;
        numMissionFailures = other.numMissionFailures;
        hullStatus = other.hullStatus;
        equipment.CopyFrom(other.equipment);
        collisionGroups.CopyFrom(other.collisionGroups);
        baseHullStatus = other.baseHullStatus;
        baseEquipment.CopyFrom(other.baseEquipment);
        baseCollisionGroups.CopyFrom(other.baseCollisionGroups);
        @base = other.@base;
        lastBase = other.lastBase;
        room = other.room;
        system = other.system;
        position = other.position;
        orientation = other.orientation;
        startingRing = other.startingRing;
        rank = other.rank;
        relations.CopyFrom(other.relations);
        affiliation = other.affiliation;
        commCostume = other.commCostume;
        voice = other.voice;
        baseCostume = other.baseCostume;
        equipIdMaker.CopyFrom(other.equipIdMaker);
        weaponGroups = other.weaponGroups;
        PlayerData_cpp.CopyFmtStrList(missionLog, other.missionLog);
        interfaceState = other.interfaceState;
        visits.CopyFrom(other.visits);
    }
}

public partial class PlayerData
{
    protected virtual void Destruct()
    {
        clear();
        shadowEquipDescList.Delete();
        equipDescList.Delete();
    }

    public void Delete() => Destruct();

    public uint get_client_id()
    {
        return client;
    }

    public int get_reputation()
    {
        return reputation;
    }

    public Costume get_costume()
    {
        return baseCostume;
    }

    public float get_damage_scale()
    {
        return damageScale;
    }

    public string accountName { get; set => field = Text.Fit(value, 40 - 1); } = "";
    public StdMap<CHARACTER_ID, CharacterData> characters = new(() => new CharacterData());
    public CHARACTER_ID charFile = new();
    public uint shipArchetype;
    public float relativeHealth;
    public StdList<CollisionGroupDesc> collisionGroups = new();
    public EquipDescList equipDescList = new();
    public int rank;
    public int moneyNeededToNextRank;
    public Costume commCostume = new();
    public string voice { get; set => field = Text.Fit(value, 32 - 1); } = "";
    public Costume baseCostume = new();
    public int reputation;
    public int money;
    public int worth;
    public uint shipArchetypeWhenLanding;
    public EquipDescList shadowEquipDescList = new();
    public int numKills;
    public int numMissionSuccesses;
    public int numMissionFailures;
    public bool skipAutosave;
    public uint saveCount;
    public uint client;
    public bool cheatLatch;
    public Vector position;
    public Matrix3 orientation;
    public string weaponGroups = "";
    public StdList<FmtStr> missionLog = new(() => new FmtStr());
    public int interfaceState;
    public StdMap<uint, sbyte> visits = new();
    public StdVector<VisitEntry> newVisits = new();
    public float damageScale;
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public CPlayerTradeOffer? tradeOffer;
    public uint tradePartner;
    public StdList<uint> tradeRequests = new();
    public uint system;
    public uint ship;
    public uint createdShip;
    public uint @base;
    public uint unknown3F0;
    public uint enteredBase;
    public uint location;
    public uint unknown3FC;
    public CAccount? account;
    public CPlayerGroup? group;
    public uint missionID;
    public uint missionSetBy;
    public uint unknown410;
    public ID_String unknown414 = new();
}
