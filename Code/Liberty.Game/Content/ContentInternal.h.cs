global using static Liberty.Game.Content.ContentInternal_h;

namespace Liberty.Game.Content;

public partial class ShipSystemMessage
{
    public uint ship;
    public uint system;
}

public partial class ShipObjectMessage
{
    public uint ship;
    public uint @object;
    public uint system;
}

public partial class AngerMessage
{
    public int hostile;
    public uint playerShip;
    public uint @object;
    public uint system;
}

public partial class ShipTargetMessage
{
    public uint ship;
    public uint unknown04;
    public uint target;
}

public partial class ShipLeadMessage
{
    public uint ship;
    public uint @object;
    public int status;
    public float distance;
    public Vector position;
}

public partial class ShipTetherMessage
{
    public uint ship;
    public uint @object;
    public uint unknown08;
    public bool broken;
}

public partial class RumorHeardMessage
{
    public uint client;
    public string fixture { get; set => field = Text.Fit(value, 31); } = "";
}

public partial class TimerMessageRouter : IMessageRouter
{
    public StdList<StateMachineMessage?> messages = new();
    public uint timer_id;
    public uint last_handler;
    public StdList<MessageHandler?> handlers = new();
}

public partial class RandomMissionInfo : Pub.Controller.CreateParms, RefCounted
{
    public uint player;
    public uint system;
    public uint offer_group;
    public uint enemy_group;
    public uint offer_base;
    public int offer_ids;
    public FmtStr text = new();
    public int reward;
    public float rep_reward;
    public float rep_hit;
    public float time_limit;
    public float difficulty;
    public int jump_pref;

    public RefCounted_State RefCounted_state { get; } = new();

    protected override void Destruct()
    {
        base.Destruct();
    }
}

public partial class BribeRecord : IClone<BribeRecord>
{
    public uint cost;
    public uint faction;
    public int text;

    public BribeRecord Clone()
    {
        BribeRecord copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BribeRecord other)
    {
        cost = other.cost;
        faction = other.faction;
        text = other.text;
    }
}

public partial class KnowRecord : IClone<KnowRecord>
{
    public bool Equal(KnowRecord other)
    {
        return cost == other.cost && knowledge == other.knowledge && text == other.text && level == other.level;
    }

    public uint cost;
    public uint knowledge;
    public int text;
    public uint level;

    public KnowRecord Clone()
    {
        KnowRecord copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(KnowRecord other)
    {
        cost = other.cost;
        knowledge = other.knowledge;
        text = other.text;
        level = other.level;
    }
}

public partial class RumorRecord
{
    public RumorRecord()
    {
        Zero();
    }

    public int min_rank;
    public int max_rank;
    public int level;
    public uint[] texts = new uint[8];

    public void Zero()
    {
        min_rank = 0;
        max_rank = 0;
        level = 0;
        global::System.Array.Clear(texts);
    }
}

public partial class SceneActor
{
    public SceneActor()
    {
        npc = null;
        placement = -1;
    }

    public string fixture { get; set => field = Text.Fit(value, 31); } = "";
    public NpcCharacter? npc;
    public int placement;
    public string name = "";
}

public partial class SceneString
{
    public SceneString()
    {
    }

    public SceneString(int id)
    {
        this.id = id;
    }

    public int id;
    public string text { get; set => field = Text.Fit(value, 63); } = "";
}

public partial class SceneInfo
{
    public uint location;
    public uint @base;
    public bool autoplay;
    public StdVector<SceneActor> actors = new(() => new SceneActor());
    public StdVector<int> users = new();
    public uint text;
    public uint nooffer_text;
    public uint mission_text;
    public uint relocate_location;
    public uint start_room;
    public uint rtc;
    public StdVector<SceneString> strings = new(() => new SceneString());
}

public partial class DialogLine
{
    public DialogLine()
    {
        unknown69 = false;
        first = false;
        comm.unknown0C = 0.0f;
    }

    public string speaker { get; set => field = Text.Fit(value, 47); } = "";
    public string listener { get; set => field = Text.Fit(value, 47); } = "";
    public bool first;
    public bool unknown69;
    public ObjDistance.Comm comm = new();
}

public partial class Dialog
{
    public Dialog(uint client)
    {
        this.client = client;
        system = null;
    }

    public uint client;
    public StdMap<string, StdVector<DialogLine>> lines = new(() => new StdVector<DialogLine>(() => new DialogLine()));
    public SystemInfo? system;
}

public partial class FormationPos
{
    public FormationPos(in Vector p, in Matrix3 o, bool pl)
    {
        pos = p;
        orient = o;
        player = pl;
    }

    public Vector pos;
    public Matrix3 orient;
    public bool player;
}

public partial class Formation
{
    public Formation()
    {
        pos = new Vector(0.0f, 0.0f, 0.0f);
        orient = Matrix3.Identity;
    }

    public ID_String id = new();
    public Vector pos;
    public Matrix3 orient;
    public StdVector<FormationPos> positions = new();
}

public abstract partial class RandomEncounterParams : RefCounted
{
    public partial class ShipGroup
    {
        public ShipGroup()
        {
            formation = null;
            weight = 0.0f;
            min_ships = 0;
            max_ships = 0;
            num_ships = 0;
        }

        public Formation? formation;
        public ID_String name = new();
        public float weight;
        public int min_ships;
        public int max_ships;
        public int num_ships;
        public weighted_list<VectorSet<uint>> choices = new();
    }

    public abstract int get_type();

    public abstract void dump(CFile? file);

    public void get_ship_name(ref string name, StdList<string>? names)
    {
        if (names == null)
        {
            string buffer = CFormat.Sprintf("rand_enc_ship_%d", ship_counter);
            ship_counter++;
            name = Text.Fit(buffer, 47);
        }
        else
        {
            name = Text.Fit(names.front(), 47);
            names.erase(names.begin());
        }
    }

    public SystemInfo? system;
    public uint client;
    public MPlayer? player;
    public int faction;
    public ID_String pilot = new();
    public StdList<uint> ids = new();
    public weighted_list<Vector> spawns = new();
    public int ships_created;
    public int encounters;
    public int min_forms;
    public int max_forms;
    public weighted_list<RandomEncounterParams.ShipGroup> groups = new();
    public string target_name { get; set => field = Text.Fit(value, 47); } = "";
    public uint target;
    public uint target_ship;
    public uint flags;
    public float spawn_angle;
    public float spawn_distance;
    public int empty_radius;
    public int ship_counter;

    public RefCounted_State RefCounted_state { get; } = new();
}

public abstract partial class RandomEncounterPzr : RefCounted
{
    public abstract bool handle_event(RandomEncounterParams? @params, int @event, object? data);

    public abstract void read(RandomEncounterParams? @params, INI_Reader ini);

    public abstract RandomEncounterParams? reset(RandomEncounterParams? @params);

    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class SPParams : RandomEncounterParams
{
    public override int get_type()
    {
        return 2;
    }

    public const string NAME = "SPParams";
    public int activation;
    public Vector location;
    public int location_radius;
    public float time_max;
    public float time_min;
    public float time;
    public SystemZone? zone;
}

public partial class SPPzr : RandomEncounterPzr
{
    public SPPzr()
    {
        elapsed = 0.0f;
    }

    public const string NAME = "SPPzr";
    public float elapsed;
}

public partial class TLParams : RandomEncounterParams
{
    public override int get_type()
    {
        return 3;
    }

    public const string NAME = "TLParams";
    public int attack_chance;
    public int attack_chance_read_in;
    public int direction;
    public uint ring;
    public uint next_ring;
    public uint target_lane;
    public SystemZone? zone;
}

public partial class TLPzr : RandomEncounterPzr
{
    public TLPzr()
    {
        spawned = false;
    }

    public const string NAME = "TLPzr";
    public bool spawned;
}

public partial class IdPair
{
    public uint first;
    public uint second;
}

public partial class LootProps
{
    public LootProps()
    {
        drop_chance = 0;
        min_worth = 0;
        worth_mult = 0;
        min_drop = 0;
        max_drop = 0;
        max_drop_large = 0;
    }

    public ID_String nickname = new();
    public float drop_chance;
    public int min_worth;
    public int worth_mult;
    public int min_drop;
    public int max_drop;
    public int max_drop_large;
}

public partial class PhantomLoot
{
    public PhantomLoot()
    {
        min_toughness = 0;
        max_toughness = 0;
        chance = 0;
        min_drop = 0;
        max_drop = 0;
    }

    public ID_String nickname = new();
    public int min_toughness;
    public int max_toughness;
    public float chance;
    public int min_drop;
    public int max_drop;
}

public partial class NameRange
{
    public NameRange()
    {
        count = 0;
    }

    public void add(uint first, int last)
    {
        ranges.push_back(new StdPair<uint, int>(first, last));
        count += (int)((uint)last - first + 1);
    }

    public int count;
    public StdVector<StdPair<uint, int>> ranges = new();
}

public partial class ScanCargo : IEqual<ScanCargo>
{
    public ScanCargo()
    {
        archetype = 0;
        level = 0;
    }

    public bool Equal(ScanCargo other)
    {
        return archetype == other.archetype && level == other.level;
    }

    public uint archetype;
    public int level;
}

public partial class ScanParams
{
    public ScanParams()
    {
        chance = 1.0f;
        announce = true;
    }

    public VectorSet<ScanCargo> cargo = new();
    public float chance;
    public bool announce;
}

public partial class FactionProps : CommReferrable
{
    public StdVector<uint> npc_ships = new();
    public int jump_preference;
    public ScanParams scan = new();
    public StdVector<uint> goods = new();
    public StdVector<uint> assassinate_targets = new();
    public int legality;
    public bool singular;
    public StdMap<uint, uint> formations = new();
    public StdVector<Costume> costumes = new();
    public StdVector<uint> voices = new();
    public int mc_costume;

    public CommReferrable_State CommReferrable_state { get; } = new();
}

public partial class FactionNames
{
    public uint group;
    public NameRange female_names = new();
    public NameRange male_names = new();
    public NameRange last_names = new();
    public NameRange formation_desigs = new();
    public NameRange large_ship_names = new();
    public uint large_ship_desig;
    public uint short_name;
    public uint[] rank_desigs = new uint[3];
    public uint[] texts = new uint[8];
    public int middle_rank;
    public int high_rank;
    public CountedSet<uint> large_ships_used = new();
    public CountedSet<StdPair<uint, uint>> names_used = new();
    public CountedSet<StdPair<uint, uint>> formations_used = new();
    public StdList<StdPair<int, int>> names_released = new();
    public StdList<uint> large_ships_released = new();
    public StdList<StdPair<int, int>> formations_released = new();
}

public partial class KillableSolar
{
    public KillableSolar()
    {
        kind = -1;
        string_id = 0;
        all_factions = false;
        archetype = 0;
        loadout = 0;
        min_hit_points = 0.0f;
        max_hit_points = 0.0f;
        min_difficulty = -1.0f;
        max_difficulty = -1.0f;
        zone_types = 0;
        pilot_choices = 1;
    }

    public ID_String nickname = new();
    public int kind;
    public int string_id;
    public bool all_factions;
    public VectorSet<uint> factions = new();
    public uint archetype;
    public uint loadout;
    public float min_hit_points;
    public float max_hit_points;
    public float min_difficulty;
    public float max_difficulty;
    public uint zone_types;
    public int pilot_choices;
}

public partial class VignetteCriticalLoot
{
    public VignetteCriticalLoot()
    {
        name = 0;
        all_factions = false;
    }

    public int why_desired;
    public int why_desired2;
    public int name;
    public uint archetype;
    public VectorSet<uint> types = new();
    public bool all_factions;
    public VectorSet<uint> factions = new();
}

public partial class VoiceInfo
{
    public VoiceInfo()
    {
        voice = 0;
        flags = 0;
    }

    public uint voice;
    public uint flags;
    public StdMap<uint, uint> lines = new();
}

public static partial class Globals
{
    public static object? g_content_module;
    public static IMessageRouter? g_message_router;

    public static bool IsEnterEvent(SMEventData? @event)
    {
        return @event!.is_sm_event() && @event.get_event_type() == SM_EVENT_ENTER;
    }

    public static bool IsExitEvent(SMEventData? @event)
    {
        return @event!.is_sm_event() && @event.get_event_type() == SM_EVENT_EXIT;
    }

    public static StateMachineMessage? GetStateMessage(SMEventData? @event, int state)
    {
        if (@event!.get_event_type() != SM_EVENT_MESSAGE)
        {
            return null;
        }
        StateMachineMessage? message = ((SMMessage)@event).message;
        int delivery = message!.get_delivery_state();
        return delivery == SM_ANY_STATE || delivery == state ? message : null;
    }

    public static StateMachineMessage? GetStateMessage(SMEventData? @event, int state, uint type)
    {
        StateMachineMessage? message = GetStateMessage(@event, state);
        return message != null && message.get_message_type() == type ? message : null;
    }

    public static object? GetControllerData(SMEventData? @event, int message)
    {
        if (@event!.get_event_type() != SM_EVENT_USER)
        {
            return null;
        }
        SMControllerEvent controller = (SMControllerEvent)@event;
        return controller.@event == message ? controller.data : null;
    }

    public static uint g_space_support_id = 0;
    public static uint g_space_pop_controller;
    public const float NO_TIME = -1.0f;
    public const int STORY_STATE_END = 42;
    public static NamedValue[] g_story_state_names =
    [
        new NamedValue { name = "base_0_rank", value = 0 },
        new NamedValue { name = "mission_01a_loaded", value = 1 },
        new NamedValue { name = "mission_01a_accepted", value = 2 },
        new NamedValue { name = "mission_01b_loaded", value = 3 },
        new NamedValue { name = "mission_01b_accepted", value = 4 },
        new NamedValue { name = "freetime_01_02", value = 5 },
        new NamedValue { name = "mission_02_loaded", value = 7 },
        new NamedValue { name = "mission_02_accepted", value = 8 },
        new NamedValue { name = "freetime_02_03", value = 9 },
        new NamedValue { name = "mission_03_loaded", value = 10 },
        new NamedValue { name = "mission_03_accepted", value = 11 },
        new NamedValue { name = "freetime_03_04", value = 12 },
        new NamedValue { name = "mission_04_loaded", value = 13 },
        new NamedValue { name = "mission_04_accepted", value = 14 },
        new NamedValue { name = "freetime_04_05", value = 15 },
        new NamedValue { name = "mission_05_loaded", value = 16 },
        new NamedValue { name = "mission_05_accepted", value = 17 },
        new NamedValue { name = "freetime_05_06", value = 18 },
        new NamedValue { name = "mission_06_loaded", value = 19 },
        new NamedValue { name = "mission_06_accepted", value = 20 },
        new NamedValue { name = "freetime_06_07", value = 21 },
        new NamedValue { name = "mission_07_loaded", value = 22 },
        new NamedValue { name = "mission_07_accepted", value = 23 },
        new NamedValue { name = "freetime_07_08", value = 24 },
        new NamedValue { name = "mission_08_loaded", value = 25 },
        new NamedValue { name = "mission_08_accepted", value = 26 },
        new NamedValue { name = "freetime_08_09", value = 27 },
        new NamedValue { name = "mission_09_loaded", value = 28 },
        new NamedValue { name = "mission_09_accepted", value = 29 },
        new NamedValue { name = "freetime_09_10", value = 30 },
        new NamedValue { name = "mission_10_loaded", value = 31 },
        new NamedValue { name = "mission_10_accepted", value = 32 },
        new NamedValue { name = "freetime_10_11", value = 33 },
        new NamedValue { name = "mission_11_loaded", value = 34 },
        new NamedValue { name = "mission_11_accepted", value = 35 },
        new NamedValue { name = "freetime_11_12", value = 36 },
        new NamedValue { name = "mission_12_loaded", value = 37 },
        new NamedValue { name = "mission_12_accepted", value = 38 },
        new NamedValue { name = "freetime_12_13", value = 39 },
        new NamedValue { name = "mission_13_loaded", value = 40 },
        new NamedValue { name = "mission_13_accepted", value = 41 },
        new NamedValue { name = "mission_end", value = STORY_STATE_END },
        new NamedValue { name = null, value = 0 },
    ];
    public static float g_density_range_mp = (float)(850.0f + 850.0f + 7500.0f);
    public static float g_dock_arrival_range = 2700.0f;
    public static float g_spawn_chance = 0.0f;
    public static bool g_att_clamp = false;
    public static bool g_scan_clamp = false;
    public static bool g_story_debug = false;
    public const float NPC_UNSET = -1.0f;
    public const float NPC_IN_WING = 24.0f;
    public static StdMap<uint, Dialog> g_dialogs = new();

    public static void FindHostileFactions(StdList<StdPair<uint, float>> factions, int rep, StdList<StdPair<uint, float>> hostile)
    {
        hostile.clear();
        for (StdList<StdPair<uint, float>>.Iterator it = factions.begin(); it != factions.end(); ++it)
        {
            if ((GetAttitude(it.Value.first, rep) & ATTITUDE_FLAG_HOSTILE) != 0)
            {
                hostile.push_back(it.Value);
            }
        }
    }

    public static void FindZoneFactions(weighted_vector<uint> population, VectorSet<uint> factions, StdList<StdPair<uint, float>> candidates)
    {
        foreach (ref StdPair<uint, float> entry in population)
        {
            if (factions.contains(entry.first))
            {
                candidates.push_back(entry);
            }
        }
    }

    public static StdMap<uint, MPlayer?> g_players = new();
    public const string PLAYER_NICKNAME = "Player";
    public static StdVector<LootProps> g_loot_props = new(() => new LootProps());
    public static StdVector<PhantomLoot> g_phantom_loot = new(() => new PhantomLoot());
    public static NamedValue[] g_solar_kinds =
    [
        new NamedValue { name = "big_solar", value = 0 },
        new NamedValue { name = "defensive_solar", value = 1 },
        new NamedValue { name = "killable_neutral", value = 2 },
        new NamedValue { name = "background_solar", value = 3 },
    ];
}

public static partial class ContentInternal_h
{
    public const int CONTENT_MSG_MISSION_START = 0x1000;
    public const int CONTENT_MSG_COMBAT_STATE = 0x1001;
    public const int CONTENT_MSG_COMBAT_DRIFT = 0x1002;
    public const int CONTENT_MSG_HELP = 0x1003;
    public const int CONTENT_MSG_FLEE = 0x1004;
    public const int CONTENT_MSG_FRIENDLY_FIRE = 0x1005;
    public const int CONTENT_MSG_SHIP_TARGET = 0x1006;
    public const int CONTENT_MSG_JUMPGATE_ACTIVATED = 0x1007;
    public const int CONTENT_MSG_SHIP_LEAD = 0x1008;
    public const int CONTENT_MSG_NEW_LEADER = 0x1009;
    public const int CONTENT_MSG_NPC_SYSTEM_EXIT = 0x100A;
    public const int CONTENT_MSG_MISSION_STARTED = 0x100B;
    public const int CONTENT_MSG_ENCOUNTER_LAUNCHED = 0x100C;
    public const int CONTENT_MSG_RUMOR_HEARD = 0x100D;
    public const int CONTENT_MSG_INSIGHTS = 0x100E;
    public const int CONTENT_MSG_SHIP_SYSTEM_ENTER = 0x100F;
    public const int CONTENT_MSG_NPC_CREATED = 0x1010;
    public const int CONTENT_MSG_SHIP_TETHER = 0x1011;
    public const int ATTITUDE_FLAG_FRIENDLY = 1;
    public const int ATTITUDE_FLAG_NEUTRAL = 2;
    public const int ATTITUDE_FLAG_HOSTILE = 4;
    public const int EMPATHY_OBJECT_DESTRUCTION = 0;
    public const int EMPATHY_SUCCESS = 1;
    public const int EMPATHY_FAILURE = 2;
    public const int EMPATHY_ABORTION = 3;
    public const uint VOICE_MALE = 0x1;
    public const uint VOICE_FEMALE = 0x2;
    public const uint VOICE_COMBAT_LEV_2 = 0x4;
    public const uint VOICE_SCAN = 0x8;
    public const uint VOICE_HAIL_HAILEE = 0x10;
    public const uint VOICE_HAIL_DOCK = 0x20;
    public const uint VOICE_DOCKREQUEST_DOCK = 0x40;
    public const uint VOICE_DOCKREQUEST_DOCKER = 0x80;
    public const uint VOICE_BEHAVIOR = 0x100;
    public const uint VOICE_MISC_CHATTER = 0x200;
    public const uint VOICE_FIDGET = 0x400;
    public const uint VOICE_COMBAT_DOCK = 0x800;
    public const uint VOICE_RANDOM_MISSION_SHIP = 0x1000;
    public const uint VOICE_MISSION_COMMISSION = 0x2000;
    public const uint VOICE_COMBAT_LEV_1 = 0x4000;
    public const uint VOICE_COMBAT_LEV_3 = 0xC004;
}
