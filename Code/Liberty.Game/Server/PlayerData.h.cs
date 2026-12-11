using System.Collections.Generic;

namespace Liberty.Game.Server;

public partial class CharacterData
{
    public string fileName = "";
    public string name = "";
    public string description = "";
    public uint descripStrID;
    public ulong timeStamp;
    public uint shipArchetype;
    public int money;
    public float hullStatus;
    public EquipDescList equipment = new();
    public List<CollisionGroupDesc> collisionGroups = new();
    public float baseHullStatus;
    public EquipDescList baseEquipment = new();
    public List<CollisionGroupDesc> baseCollisionGroups = new();
    public uint @base;
    public uint lastBase;
    public uint room;
    public uint system;
    public Vector position;
    public Matrix3 orientation;
    public ID_String startingRing = new();
    public int rank;
    public List<Reputation.Relation> relations = new();
    public uint affiliation;
    public Costume commCostume = new();
    public string voice = "";
    public Costume baseCostume = new();
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public string weaponGroups = "";
    public List<FmtStr> missionLog = new();
    public int interfaceState;
    public SortedDictionary<uint, VisitFlags> visits = new();

    public void CopyFrom(CharacterData other)
    {
        fileName = other.fileName;
        name = other.name;
        description = other.description;
        descripStrID = other.descripStrID;
        timeStamp = other.timeStamp;
        shipArchetype = other.shipArchetype;
        money = other.money;
        hullStatus = other.hullStatus;
        equipment.CopyFrom(other.equipment);
        collisionGroups.Clear();
        collisionGroups.AddRange(other.collisionGroups);
        baseHullStatus = other.baseHullStatus;
        baseEquipment.CopyFrom(other.baseEquipment);
        baseCollisionGroups.Clear();
        baseCollisionGroups.AddRange(other.baseCollisionGroups);
        @base = other.@base;
        lastBase = other.lastBase;
        room = other.room;
        system = other.system;
        position = other.position;
        orientation = other.orientation;
        startingRing = other.startingRing;
        rank = other.rank;
        relations.Clear();
        relations.AddRange(other.relations);
        affiliation = other.affiliation;
        commCostume = other.commCostume;
        voice = other.voice;
        baseCostume = other.baseCostume;
        equipIdMaker.CopyFrom(other.equipIdMaker);
        weaponGroups = other.weaponGroups;
        PlayerData_cpp.CopyFmtStrList(missionLog, other.missionLog);
        interfaceState = other.interfaceState;
        PlayerData_cpp.CopyVisits(visits, other.visits);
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

    public string accountName = "";
    public SortedDictionary<CHARACTER_ID, CharacterData> characters = new();
    public CHARACTER_ID charFile = new();
    public uint shipArchetype;
    public float relativeHealth;
    public List<CollisionGroupDesc> collisionGroups = new();
    public EquipDescList equipDescList = new();
    public int rank;
    public int moneyNeededToNextRank;
    public Costume commCostume = new();
    public string voice = "";
    public Costume baseCostume = new();
    public int reputation;
    public int money;
    public int worth;
    public uint shipArchetypeWhenLanding;
    public EquipDescList shadowEquipDescList = new();
    public bool skipAutosave;
    public uint saveCount;
    public uint client;
    public bool cheatLatch;
    public Vector position;
    public Matrix3 orientation;
    public string weaponGroups = "";
    public List<FmtStr> missionLog = new();
    public int interfaceState;
    public SortedDictionary<uint, VisitFlags> visits = new();
    public List<VisitEntry> newVisits = new();
    public float damageScale;
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public CPlayerTradeOffer? tradeOffer;
    public uint tradePartner;
    public List<uint> tradeRequests = new();
    public uint system;
    public uint ship;
    public uint createdShip;
    public uint @base;
    public uint lastBase;
    public uint enteredBase;
    public uint location;
    public CAccount? account;
    public CPlayerGroup? group;
    public uint missionID;
    public uint missionSetBy;
    public uint launchBase;
    public ID_String startingRing = new();
}
