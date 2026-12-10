
namespace Liberty.Game.Content;

public partial class NpcMission
{
    public void set_type(string? name)
    {
        type = Text.Fit(name ?? "", 23);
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
    public StdVector<NpcMission> missions = new(() => new NpcMission());
    public StdVector<BribeRecord> bribes = new(() => new BribeRecord());
    public StdVector<KnowRecord> knows = new(() => new KnowRecord());
    public StdVector<RumorRecord> rumors = new(() => new RumorRecord());
    public StdVector<uint> rooms = new();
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

    public abstract void destroy_parms(Pub.Controller.CreateParms? parms);

    public abstract void describe(Pub.Controller.CreateParms? parms, MissionVendorOfferDescription description);

    public abstract bool accept(Pub.Controller.CreateParms? parms, FmtStr text, ref int reason);

    public RefCounted_State RefCounted_state { get; } = new();

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public partial class MissionCreateInfo : IClone<MissionCreateInfo>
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
            mission.destroy_parms(parms);
            ((IRefCounted)mission).Release();
            mission = null;
        }
    }

    public IMissionCreator? mission;
    public Pub.Controller.CreateParms? parms;
    public string name { get; set => field = Text.Fit(value ?? "", 23); } = "";

    public MissionCreateInfo Clone()
    {
        MissionCreateInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionCreateInfo other)
    {
        mission = other.mission;
        parms = other.parms;
        name = other.name;
    }
}

public partial class MissionOffer : MissionCreateInfo, RefCounted
{
    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class BribeOffer : RefCounted
{
    public uint cost;
    public uint faction;
    public uint[] faction_names = new uint[3];
    public float reputation;
    public int text;

    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class Offer : IClone<Offer>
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

    public Offer Clone()
    {
        Offer copy = new();
        copy.type = type;
        copy.@object = @object;
        return copy;
    }

    public void CopyFrom(Offer other)
    {
        clear();
        type = other.type;
        @object = other.@object;
        if ((type == MISSION || type == BRIBE) && @object != null)
        {
            ((IRefCounted)@object).AddRef();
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
    public string fixture { get; set => field = Text.Fit(value ?? "", 31); } = "";
    public string posture { get; set => field = Text.Fit(value ?? "", 63); } = "";
    public ID_String nickname = new();
}

public partial class Character : IClone<Character>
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
        ++count;
    }

    public static int count = 0;
    public int refs;
    public uint behavior;
    public int unknown08;
    public uint handle;
    public uint location;
    public int affiliation;
    public int placement;
    public string fixture { get; set => field = Text.Fit(value ?? "", 31); } = "";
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
        unknown08 = other.unknown08;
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

public partial class Scene : IClone<Scene>
{
    public BaseInfo? @base;
    public int id;
    public uint client;
    public uint location;
    public StdVector<int> users = new();
    public StdVector<StdList<Character>.Iterator> characters = new();

    public Scene Clone()
    {
        Scene copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Scene other)
    {
        @base = other.@base;
        id = other.id;
        client = other.client;
        location = other.location;
        users.CopyFrom(other.users);
        characters.CopyFrom(other.characters);
    }
}

public partial class Fixture : RefCounted
{
    public NpcRecord? npc;
    public int placement;
    public string name { get; set => field = Text.Fit(value ?? "", 63); } = "";
    public string type { get; set => field = Text.Fit(value ?? "", 31); } = "";

    public RefCounted_State RefCounted_state { get; } = new();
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
    public RefList fixtures = new();

    protected virtual void Destruct()
    {
        fixtures.Delete();
    }

    public void Delete() => Destruct();
}

public partial class RoomUser : IClone<RoomUser>
{
    public uint client;
    public uint user;
    public int count;

    public RoomUser Clone()
    {
        RoomUser copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RoomUser other)
    {
        client = other.client;
        user = other.user;
        count = other.count;
    }
}

public partial class RoomInfo
{
    public StdList<RoomUser> users = new(() => new RoomUser());
    public StdList<Character> characters = new(() => new Character());
    public StdList<StdList<Character>.Iterator> client_characters = new();
}

public partial class BaseFaction : IClone<BaseFaction>
{
    public BaseFaction()
    {
        faction = unchecked((uint)-1);
    }

    public uint faction;
    public VectorSet<uint> npcs = new();
    public weighted_vector<NpcMission> missions = new();

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public BaseFaction Clone()
    {
        BaseFaction copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseFaction other)
    {
        faction = other.faction;
        npcs.CopyFrom(other.npcs);
        missions.clear();
        foreach (StdPair<NpcMission, float> mission in other.missions)
        {
            missions.push_back(new StdPair<NpcMission, float>(mission.first.Clone(), mission.second));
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

    public StdMap<uint, RoomInfo>.Iterator find_room_entry(uint location)
    {
        return rooms.find(location);
    }

    public StdList<Character>.Iterator place_character(Character character, uint location)
    {
        RoomInfo room = rooms[location];
        room.characters.push_front(character.Clone());
        return room.characters.begin();
    }

    public void load_dyn(INI_Reader ini)
    {
    }

    public static StdMap<int, BaseInfo?> scenes = new();
    public static int next_scene_id = 1;
    public uint @base;
    public int difficulty;
    public int users;
    public uint local_faction;
    public weighted_vector<BaseFaction> factions = new();
    public OfferCount offers = new();
    public StdMap<uint, RoomInfo> rooms = new(() => new RoomInfo());
    public StdMap<uint, NpcRecord> npcs = new(() => new NpcRecord());
    public StdList<Scene> running_scenes = new(() => new Scene());
    public StdVector<MRoom> mrooms = new(() => new MRoom());

    public CommReferrable_State CommReferrable_state { get; } = new();

    protected virtual void Destruct()
    {
        foreach (MRoom mroom in mrooms)
        {
            mroom.Delete();
        }
        foreach (ref StdPair<uint, RoomInfo> room in rooms)
        {
            foreach (Character character in room.second.characters)
            {
                character.Delete();
            }
        }
    }

    public void Delete() => Destruct();
}

public static partial class Globals
{
    public static bool g_mission_offers_mp = true;
    public static bool g_mission_offers_sp = true;
}
