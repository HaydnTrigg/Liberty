
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class NpcMission
{
    public void set_type(string? name)
    {
        type = CutText(name ?? "", MaxMissionTypeLength);
    }

    public NpcMission Clone()
    {
        NpcMission copy = new();
        copy.min_difficulty = min_difficulty;
        copy.max_difficulty = max_difficulty;
        copy.type = type;
        return copy;
    }

    public float min_difficulty;
    public float max_difficulty;
    public string type = "";
}

public partial class NpcRecord : NpcCharacter
{
    public List<NpcMission> missions = new();
    public List<BribeRecord> bribes = new();
    public List<KnowRecord> knows = new();
    public List<RumorRecord> rumors = new();
    public List<uint> rooms = new();
}

public partial struct MissionParams
{
    public uint client;
    public uint @base;
    public uint faction;
    public float difficulty;
}

public abstract partial class IMissionCreator : RefCounted
{
    public abstract int create(in MissionParams @params, ref Pub.Controller.CreateParms? parms);

    public abstract bool load(INI_Reader ini, ref Pub.Controller.CreateParms? parms, uint player);

    public abstract void destroy_parms();

    public abstract void describe(Pub.Controller.CreateParms? parms, MissionVendorOfferDescription description);

    public abstract bool accept(FmtStr text, ref int reason);

    public int refCount { get; set; } = 1;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public partial class MissionCreateInfo
{
    public MissionCreateInfo()
    {
        mission = null;
        parms = null;
    }

    public void release()
    {
        if (mission != null)
        {
            mission.destroy_parms();
            ((RefCounted)mission).Release();
            mission = null;
        }
    }

    public IMissionCreator? mission;
    public Pub.Controller.CreateParms? parms;
    public string name { get; set => field = CutText(value ?? "", MaxMissionTypeLength); } = "";

    public void CopyFrom(MissionCreateInfo other)
    {
        mission = other.mission;
        parms = other.parms;
        name = other.name;
    }
}

public partial class MissionOffer : MissionCreateInfo, RefCounted
{
    public int refCount { get; set; } = 1;
}

public partial class BribeOffer : RefCounted
{
    public uint cost;
    public uint faction;
    public uint[] faction_names = new uint[3];
    public float reputation;
    public int text;

    public int refCount { get; set; } = 1;
}

public partial class Offer
{
    public const int NONE = 0;
    public const int BRIBE = 1;
    public const int MISSION = 2;
    public const int RUMOR = 3;
    public const int KNOWLEDGE = 4;

    public Offer()
    {
        type = NONE;
        @object = null;
    }

    protected virtual void Destruct()
    {
        clear();
    }

    public void Delete() => Destruct();

    public int type;
    public object? @object;
    public BribeOffer? bribe { get => (BribeOffer?)@object; set => @object = value; }
    public MissionOffer? mission { get => (MissionOffer?)@object; set => @object = value; }
    public RumorRecord? rumor { get => (RumorRecord?)@object; set => @object = value; }
    public KnowRecord? know { get => (KnowRecord?)@object; set => @object = value; }

    public void CopyFrom(Offer other)
    {
        clear();
        type = other.type;
        @object = other.@object;
        if ((type == MISSION || type == BRIBE) && @object != null)
        {
            ((RefCounted)@object).AddRef();
        }
    }
}

public partial class CharacterInfo
{
    public uint client;
    public uint affiliation;
    public int individual_name;
    public Costume costume = new();
    public uint voice;
    public uint location;
    public int placement;
    public string fixture { get; set => field = CutText(value ?? "", MaxShortNameLength); } = "";
    public string posture { get; set => field = CutText(value ?? "", MaxLongNameLength); } = "";
    public ID_String nickname = new();
}

public partial class Character
{
    public Character()
    {
        refs = 1;
        behavior = unchecked((uint)-1);
        handle = 0;
        location = 0;
        affiliation = -1;
        placement = -1;
        client = 0;
        gender = -1;
        voice = 0;
        talk_count = 0;
    }

    public int refs;
    public uint behavior;
    public uint handle;
    public uint location;
    public int affiliation;
    public int placement;
    public string fixture { get; set => field = CutText(value ?? "", MaxShortNameLength); } = "";
    public uint client;
    public int gender;
    public uint voice;
    public ID_String nickname = new();
    public int talk_count;
    public Offer offer = new();

    public Character Clone()
    {
        Character copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Character other)
    {
        refs = other.refs;
        behavior = other.behavior;
        handle = other.handle;
        location = other.location;
        affiliation = other.affiliation;
        placement = other.placement;
        fixture = other.fixture;
        client = other.client;
        gender = other.gender;
        voice = other.voice;
        nickname = other.nickname;
        talk_count = other.talk_count;
        offer.CopyFrom(other.offer);
    }
}

public partial class Scene
{
    public BaseInfo? @base;
    public int id;
    public uint client;
    public uint location;
    public List<int> users = new();
    public List<Character> characters = new();
}

public partial class Fixture
{
    public NpcRecord? npc;
    public int placement;
    public string name { get; set => field = CutText(value ?? "", MaxLongNameLength); } = "";
    public string type { get; set => field = CutText(value ?? "", MaxShortNameLength); } = "";
}

public partial class MRoom
{
    public MRoom()
    {
        room = 0;
        density = 0;
    }

    public uint room;
    public int density;
    public List<Fixture> fixtures = new();
}

public partial class RoomUser
{
    public uint client;
    public uint user;
    public int count;
}

public partial class RoomInfo
{
    public List<RoomUser> users = new();
    public List<Character> characters = new();
    public List<Character> client_characters = new();
}

public partial class BaseFaction
{
    public BaseFaction()
    {
        faction = unchecked((uint)-1);
    }

    public uint faction;
    public VectorSet<uint> npcs = new();
    public weighted_vector<NpcMission> missions = new();

    public BaseFaction Clone()
    {
        BaseFaction copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseFaction other)
    {
        faction = other.faction;
        npcs.Clear();
        npcs.AddRange(other.npcs);
        missions.Clear();
        foreach ((NpcMission mission, float weight) in other.missions)
        {
            missions.Add((mission.Clone(), weight));
        }
    }
}

public partial struct OfferCount
{
    public OfferCount()
    {
        min_offers = 0;
        max_offers = 0;
    }

    public int min_offers;
    public int max_offers;
}

public partial class BaseInfo : CommReferrable
{
    public void read_vendor(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("num_offers"))
            {
                offers.min_offers = ini.get_value_int(0);
                offers.max_offers = ini.get_value_int(1);
            }
        }
    }

    public RoomInfo room_at(uint location)
    {
        if (!rooms.TryGetValue(location, out RoomInfo? room))
        {
            room = new RoomInfo();
            rooms.Add(location, room);
        }
        return room;
    }

    public Character? place_character(Character character, uint location)
    {
        Character placed = character.Clone();
        room_at(location).characters.Insert(0, placed);
        return placed;
    }

    public uint @base;
    public int users;
    public uint local_faction;
    public weighted_vector<BaseFaction> factions = new();
    public OfferCount offers = new();
    public SortedDictionary<uint, RoomInfo> rooms = new();
    public Dictionary<uint, NpcRecord> npcs = new();
    public List<Scene> running_scenes = new();
    public List<MRoom> mrooms = new();

    public CommReferrable_State CommReferrable_state { get; } = new();

    protected virtual void Destruct()
    {
        foreach (MRoom mroom in mrooms)
        {
            mroom.fixtures.Clear();
        }
        foreach (RoomInfo room in rooms.Values)
        {
            foreach (Character character in room.characters)
            {
                character.Delete();
            }
        }
    }

    public void Delete() => Destruct();
}

public sealed partial class ContentModule
{
    internal int next_scene_id = 1;
}
