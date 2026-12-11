
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;

public partial class ContentSaveData
{
    public uint client;
    public TextWriter? file;
}

public partial class ContentLoadData
{
    public uint client;
    public INI_Reader? ini;
}

public abstract partial class MissionObjective
{
    protected virtual void Destruct()
    {
        objective.Delete();
    }

    public void Delete() => Destruct();

    public abstract void read(INI_Reader ini);

    public abstract void write(TextWriter? file);

    public abstract bool update_text();

    public abstract int get_type();

    public abstract MissionObjective? clone();

    protected void CopyFrom(MissionObjective other)
    {
        hidden = other.hidden;
        id = other.id;
        ids = other.ids;
        index = other.index;
        mission = other.mission;
        player = other.player;
        objective.CopyFrom(other.objective);
    }

    public void set_type(int type)
    {
        objective.State = (uint)type;
    }

    public bool hidden;
    public ID_String id = new();
    public uint ids;
    public int index;
    public Mission? mission;
    public MPlayer? player;
    public Pub.Player.MissionObjective objective = new();
}

public partial class BaseObjective : MissionObjective
{
    public BaseObjective(Mission? mission) : base(mission)
    {
    }

    public override int get_type()
    {
        return 1;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public uint @base;

    public BaseObjective Clone()
    {
        BaseObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseObjective other)
    {
        base.CopyFrom(other);
        @base = other.@base;
    }
}

public partial class NavMarkerObjective : MissionObjective
{
    public NavMarkerObjective(Mission? mission) : base(mission)
    {
    }

    public override int get_type()
    {
        return 2;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public FmtStr.NavMarker marker = new();

    public NavMarkerObjective Clone()
    {
        NavMarkerObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NavMarkerObjective other)
    {
        base.CopyFrom(other);
        marker.CopyFrom(other.marker);
    }
}

public partial class IdsObjective : MissionObjective
{
    public IdsObjective(Mission? mission) : base(mission)
    {
    }

    public override int get_type()
    {
        return 3;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public IdsObjective Clone()
    {
        IdsObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(IdsObjective other)
    {
        base.CopyFrom(other);
    }
}

public partial class RepInstObjective : MissionObjective
{
    public RepInstObjective(Mission? mission) : base(mission)
    {
    }

    public override int get_type()
    {
        return 4;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public string @object { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public FmtStr.NavMarker marker = new();

    public RepInstObjective Clone()
    {
        RepInstObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RepInstObjective other)
    {
        base.CopyFrom(other);
        @object = other.@object;
        marker.CopyFrom(other.marker);
    }
}

public partial class ObjectObjective : MissionObjective
{
    public ObjectObjective(Mission? mission) : base(mission)
    {
        rep = -1;
        system = 0;
    }

    public override int get_type()
    {
        return 5;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public int rep;
    public uint system;
    public FmtStr.NavMarker marker = new();

    public ObjectObjective Clone()
    {
        ObjectObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectObjective other)
    {
        base.CopyFrom(other);
        rep = other.rep;
        system = other.system;
        marker.CopyFrom(other.marker);
    }
}

public partial class ObjectObjective6 : ObjectObjective
{
    public ObjectObjective6(Mission? mission) : base(mission)
    {
    }

    public override int get_type()
    {
        return 6;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public new ObjectObjective6 Clone()
    {
        ObjectObjective6 copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectObjective6 other)
    {
        base.CopyFrom(other);
    }
}

public partial class TextObjective : MissionObjective
{
    public TextObjective(Mission? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }

    public override void write(TextWriter? file)
    {
    }

    public override int get_type()
    {
        return 7;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public FmtStr text = new();

    protected override void Destruct()
    {
        text.Delete();
        base.Destruct();
    }

    public TextObjective Clone()
    {
        TextObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(TextObjective other)
    {
        base.CopyFrom(other);
        text.CopyFrom(other.text);
    }
}

public partial class NumberObjective : MissionObjective
{
    public NumberObjective(Mission? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }

    public override void write(TextWriter? file)
    {
    }

    public override int get_type()
    {
        return 8;
    }

    public override MissionObjective? clone()
    {
        return Clone();
    }

    public uint number;

    public NumberObjective Clone()
    {
        NumberObjective copy = new(mission);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NumberObjective other)
    {
        base.CopyFrom(other);
        number = other.number;
    }
}

public partial class ObjectiveList : List<MissionObjective?>
{
    protected virtual void Destruct()
    {
        delete_all();
    }

    public void Delete() => Destruct();

    public void CopyFrom(ObjectiveList other)
    {
        delete_all();
        foreach (MissionObjective? objective in other)
        {
            Add(objective!.clone());
        }
    }
}

public partial class ObjectiveListEx : ObjectiveList
{
    public new ObjectiveListEx Clone()
    {
        ObjectiveListEx copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectiveListEx other)
    {
        base.CopyFrom(other);
    }
}

public partial class MissionPlayer
{
    public MissionPlayer(uint id, Mission? mission)
    {
        this.id = id;
        this.mission = mission;
        record = FindPlayer(id);
        in_trade_lane = false;
        resending = false;
    }

    public uint id;
    public ObjectiveListEx objectives = new();
    public Mission? mission;
    public MPlayer? record;
    public bool in_trade_lane;
    public bool resending;
    public ObjectiveListEx sent_objectives = new();
}

public partial class MissionShip
{
    public MissionShip()
    {
        jumper = false;
        original_jump_flag = false;
        ol_priority = 0;
        random_name = false;
        hit_points = -1;
        initial_hit_points = -1;
        radius = 7.0f;
    }

    protected virtual void Destruct()
    {
        behavior.release();
        objectives.Clear();
    }

    public void Delete() => Destruct();

    public string nickname { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public ID_String npc_nickname = new();
    public List<uint> labels = new();
    public bool jumper;
    public bool original_jump_flag;
    public int ol_priority;
    public bool random_name;
    public ID_String init_objectives = new();
    public DirectiveList objectives = new();
    public ID_String init_metabehavior = new();
    public RefPtr<MetaBehavior> behavior = new();
    public List<GoodCount> cargo = new();
    public int hit_points;
    public int initial_hit_points;
    public float radius;

    public MissionShip Clone()
    {
        MissionShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionShip other)
    {
        nickname = other.nickname;
        npc_nickname = other.npc_nickname;
        labels.Clear();
        labels.AddRange(other.labels);
        jumper = other.jumper;
        original_jump_flag = other.original_jump_flag;
        ol_priority = other.ol_priority;
        random_name = other.random_name;
        init_objectives = other.init_objectives;
        objectives.CopyFrom(other.objectives);
        init_metabehavior = other.init_metabehavior;
        behavior.Assign(other.behavior);
        cargo.Clear();
        cargo.AddRange(other.cargo);
        hit_points = other.hit_points;
        initial_hit_points = other.initial_hit_points;
        radius = other.radius;
    }
}

public partial class MissionOwnedObject
{
    public MissionOwnedObject()
    {
        @object = null;
        owned = 0;
    }

    public MissionOwnedObject(ObjDistance? @object)
    {
        this.@object = @object;
        owned = 0;
    }

    public ObjDistance? @object;
    public uint owned;
}

public partial class MissionStoredEncounter
{
    public MissionStoredEncounter()
    {
        leader = -1;
        num_ships = 0;
        behavior = null;
    }

    public ID_String owner = new();
    public int leader;
    public Transform transform = Transform.Identity;
    public int num_ships;
    public List<(VectorSet<uint> Value, float Weight)> ship_types = new();
    public List<string> names = new();
    public DirectiveList objectives = new();
    public MetaBehavior? behavior;
    public int ol_priority;

    protected virtual void Destruct()
    {
        objectives.Clear();
    }

    public void Delete() => Destruct();
}

public partial class MissionWingGroup
{
    public ID_String label = new();
    public int leader;
    public ID_String member_label = new();
    public List<int> ships = new();
}

public partial class MissionRandomEncounter
{
    public MissionRandomEncounter()
    {
        next_group = 0;
        ships_joined = 0;
    }

    public string name { get; set => field = CutText(value ?? "", MaxShortNameLength); } = "";
    public bool enabled;
    public ID_String id = new();
    public int next_group;
    public List<MissionWingGroup> groups = new();
    public RandomEncounterParams? @params;
    public RandomEncounterPzr? pzr;
    public int ships_joined;
}

public partial class MissionSolar
{
    public MissionSolar()
    {
        id = 0;
        state = 0;
        has_pilot = false;
        radius = 150.0f;
        archetype = 0;
        system = 0;
        loadout = 0;
        faction = unchecked((uint)-1);
        @base = 0;
        voice = 0;
        visit = 0;
    }

    public uint id;
    public int state;
    public Pub.AI.Personality personality = new();
    public bool has_pilot;
    public float radius;
    public string name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public Transform transform = Transform.Identity;
    public uint archetype;
    public uint system;
    public uint loadout;
    public uint faction;
    public uint @base;
    public uint voice;
    public List<uint> labels = new();
    public Costume costume = new();
    public FmtStr text = new();
    public VisitFlags visit;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionLoot
{
    public MissionLoot()
    {
        id = 0;
        rel_offset = new Vector(0.0f, 0.0f, 0.0f);
        rel_pos = false;
        mission_loot = false;
    }

    public string name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public uint id;
    public Pub.SpaceObj.LootInfo loot = new();
    public string rel_object { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public Vector rel_offset;
    public bool rel_pos;
    public List<uint> labels = new();
    public bool mission_loot;

    public MissionLoot Clone()
    {
        MissionLoot copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionLoot other)
    {
        name = other.name;
        id = other.id;
        loot.CopyFrom(other.loot);
        rel_object = other.rel_object;
        rel_offset = other.rel_offset;
        rel_pos = other.rel_pos;
        labels.Clear();
        labels.AddRange(other.labels);
        mission_loot = other.mission_loot;
    }
}

public partial class MissionInvulnerable
{
    public MissionInvulnerable(string name, float value, bool allow_player_damage)
    {
        this.name = name;
        max_hp_loss = value;
        this.allow_player_damage = allow_player_damage;
    }

    public string name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public float max_hp_loss;
    public bool allow_player_damage;
}

public partial class MissionVibe
{
    public MissionVibe()
    {
        from_rep = -1;
        to_rep = -1;
        attitude = 0.0f;
    }

    public MissionVibe(string from, string to, float attitude)
    {
        this.from = from;
        this.to = to;
        from_rep = -1;
        to_rep = -1;
        this.attitude = attitude;
    }

    public string from { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public string to { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public int from_rep;
    public int to_rep;
    public float attitude;
}

public partial class MissionTrigger
{
    public const int ACTIVE = 0;
    public const int INACTIVE = 1;
    public const int COMPLETE = 2;

    public MissionTrigger(MissionBase? mission, in ID_String id)
    {
        state = INACTIVE;
        condition = null;
        this.mission = mission;
        repeatable = false;
        this.id = id;
    }

    public int state;
    public TriggerCondition? condition;
    public List<TriggerAction?> actions = new();
    public MissionBase? mission;
    public List<int> events = new();
    public bool repeatable;
    public ID_String id = new();
}

public partial class MissionAmbiScene
{
    public MissionAmbiScene()
    {
        ambient = unchecked((uint)-1);
        room = 0;
        @base = 0;
    }

    public void end_ambient_script()
    {
        if (ambient != unchecked((uint)-1))
        {
            Pub.GF.AmbientScriptDestroy(ref ambient);
            ambient = unchecked((uint)-1);
        }
    }

    public string script { get; set => field = CutText(value ?? "", MaxFileNameLength); } = "";
    public uint ambient;
    public uint room;
    public uint @base;

    public MissionAmbiScene Clone()
    {
        MissionAmbiScene copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionAmbiScene other)
    {
        script = other.script;
        ambient = other.ambient;
        room = other.room;
        @base = other.@base;
    }
}

public partial class MissionRtc
{
    public MissionRtc()
    {
        scene = -1;
        info = null;
        played = false;
        repeatable = false;
    }

    public string file { get; set => field = CutText(value ?? "", MaxFileNameLength); } = "";
    public int scene;
    public SceneInfo? info;
    public bool played;
    public bool repeatable;
}

public partial class MissionTimer
{
    public float time;
    public TriggerAction? action;
}

public partial class MissionFormation
{
    public string nickname { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public SystemInfo? system;
    public Transform transform = Transform.Identity;
    public float rel_angle;
    public string rel_object { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public float rel_distance;
    public bool rel_pos;
    public bool has_orientation;
    public string arrival_object { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public uint arrival_obj;
    public int arrival_index;
    public ID_String formation = new();
    public List<MissionShip> ships = new();

    protected virtual void Destruct()
    {
        foreach (MissionShip ship in ships)
        {
            ship.Delete();
        }
    }

    public void Delete() => Destruct();

    public MissionFormation Clone()
    {
        MissionFormation copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionFormation other)
    {
        nickname = other.nickname;
        system = other.system;
        transform = other.transform;
        rel_angle = other.rel_angle;
        rel_object = other.rel_object;
        rel_distance = other.rel_distance;
        rel_pos = other.rel_pos;
        has_orientation = other.has_orientation;
        arrival_object = other.arrival_object;
        arrival_obj = other.arrival_obj;
        arrival_index = other.arrival_index;
        formation = other.formation;
        if (ships != other.ships)
        {
            foreach (MissionShip ship in ships)
            {
                ship.Delete();
            }
            ships.Clear();
            foreach (MissionShip ship in other.ships)
            {
                ships.Add(ship.Clone());
            }
        }
    }
}

public abstract partial class MissionBaseObject
{
    public MissionBaseObject()
    {
        @object = 0;
        client = 0;
        system = 0;
        voice = 0;
        line = 0;
        name = 0;
        done = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void handle_event(int @event, object? data);

    public bool wants(int @event)
    {
        foreach (uint wanted in events)
        {
            if (wanted == (uint)@event)
            {
                return true;
            }
        }
        return false;
    }

    public uint @object;
    public uint client;
    public uint system;
    public Costume? costume;
    public uint voice;
    public uint line;
    public int name;
    public bool done;
    public List<uint> events = new();
}

public partial class MissionBaseObjects
{
    public MissionBaseObjects()
    {
        quiet = false;
    }

    public void delete_objects()
    {
        foreach (MissionBaseObject? @object in objects.Values)
        {
            @object?.Delete();
        }
        objects.Clear();
    }

    public SortedDictionary<uint, MissionBaseObject?> objects = new();
    public bool quiet;
}

public partial class ShipSystemEnterEvent
{
    public uint ship;
    public uint system;
    public uint gate;
}

public partial class Mission : IDLL
{
    public virtual int get_mission_system()
    {
        return 0;
    }

    public virtual int get_jump_pref()
    {
        return 0;
    }

    public virtual bool fail_on_ship_lost()
    {
        return true;
    }

    public virtual void on_ship_system_enter(object? data)
    {
    }

    public uint id;
    public MPlayer? owner_player;
    public uint owner_client;
    public int reward;
    public float heartbeat;
    public bool at_save_point;
    public bool ended;
    public List<MissionOwnedObject> jumpers = new();
    public uint jump_system;
    public uint jump_gate;
    public bool jumpers_waiting;
    public float jump_in_timer;
    public SortedDictionary<uint, MissionPlayer?> players = new();
    public FmtStr mission_title = new();
    public FmtStr mission_offer = new();
    public byte mission_type;
    public bool destroyed;
    public float resend_timer;
    public List<MissionStoredEncounter> stored_encounters = new();
    public List<MissionRandomEncounter> random_encounters = new();
    public SortedDictionary<uint, NpcShip?> npc_ships = new();
    public List<MissionFormation> formations = new();
    public List<MissionSolar> solars = new();
    public List<MissionLoot> loots = new();
    public List<uint> docked_clients = new();
    public LabelObjects label_objects = new();
    public SortedDictionary<uint, DirectiveList> obj_lists = new();
    public SortedDictionary<uint, List<MetaBehaviorDef>> meta_behaviors = new();
    public List<MissionFormation> stored_formations = new();
    public List<string> stored_solars = new();
    public List<string> marked_objects = new();
    public List<MissionInvulnerable> invulnerables = new();
    public List<string> decloaked_objects = new();
    public List<MissionVibe> vibes = new();
    public VectorSet<int> vibe_groups = new();
    public SortedDictionary<uint, SpaceNpc> npcs = new();
    public SortedDictionary<uint, NpcShipArch> npc_ship_archs = new();
    public const int jump_in_delay = 3;
}

public partial class MissionNavPath
{
    public MissionNavPath()
    {
        target_position = new Vector(0.0f, 0.0f, 0.0f);
        target_id = 0;
        target_radius = 0;
        path_ids = 1;
        arrival_ids = 1;
        target_system = 0;
        active = false;
        path_state = 0;
        timer_id = 0;
        owner = null;
        has_arrived = false;
    }

    public void clear_path()
    {
        objectives.delete_all();
        legs.Clear();
    }

    public ObjectiveListEx objectives = new();
    public Vector target_position;
    public uint target_id;
    public float target_radius;
    public string target_name { get; set => field = CutText(value ?? "", MaxNicknameLength); } = "";
    public List<GuideWaypoint> legs = new();
    public int path_ids;
    public int arrival_ids;
    public uint target_system;
    public bool active;
    public int path_state;
    public uint timer_id;
    public Mission? owner;
    public bool has_arrived;

    protected virtual void Destruct()
    {
        objectives.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionRepChangeRequest
{
    public MissionRepChangeRequest()
    {
        offered = false;
        pending = false;
        system = 0;
    }

    public bool offered;
    public bool pending;
    public uint system;
    public VectorSet<uint> groups = new();

    public void CopyFrom(MissionRepChangeRequest other)
    {
        offered = other.offered;
        pending = other.pending;
        system = other.system;
        groups.Clear();
        groups.AddRange(other.groups);
    }
}

public sealed class LabelObjects
{
    private readonly Dictionary<uint, LinkedList<uint>> labels = new();

    public void Add(uint label, uint @object)
    {
        if (!labels.TryGetValue(label, out LinkedList<uint>? objects))
        {
            objects = new LinkedList<uint>();
            labels.Add(label, objects);
        }
        objects.AddLast(@object);
    }

    public LinkedListNode<uint>? First(uint label)
    {
        return labels.TryGetValue(label, out LinkedList<uint>? objects) ? objects.First : null;
    }

    public int Count(uint label)
    {
        return labels.TryGetValue(label, out LinkedList<uint>? objects) ? objects.Count : 0;
    }

    public void Remove(uint @object)
    {
        foreach (LinkedList<uint> objects in labels.Values)
        {
            LinkedListNode<uint>? node = objects.First;
            while (node != null)
            {
                LinkedListNode<uint>? next = node.Next;
                if (node.Value == @object)
                {
                    objects.Remove(node);
                }
                node = next;
            }
        }
    }
}

public partial class MissionBase : Mission
{
    public void activate_start_triggers()
    {
        foreach (uint trigger in start_triggers.Keys)
        {
            activate_trigger(trigger);
        }
    }

    public void activate_pending_trigger(uint id)
    {
        pending_triggers.Remove(id);
        activate_trigger(id);
    }

    public void reset_triggers()
    {
        active_triggers.Clear();
        foreach (MissionTrigger trigger in triggers.Values)
        {
            trigger.delete_parts();
        }
        triggers.Clear();
    }

    public SortedDictionary<uint, MissionTrigger> triggers = new();
    public LinkedList<KeyValuePair<uint, MissionTrigger>> active_triggers = new();
    public SortedDictionary<uint, uint> pending_triggers = new();
    public SortedDictionary<uint, uint> start_triggers = new();
    public List<MissionTimer> timers = new();
    public MissionBaseObjects nags = new();
    public MissionNavPath nav_path = new();
    public MissionOwner? story;
    public int state_num;
    public int new_state_num;
    public int story_state;
    public int save_strid;
    public MissionRepChangeRequest rep_request = new();
    public ID_String save_trigger = new();
    public int result_text;
    public bool state_loaded;
    public List<MissionRtc> rtcs = new();
    public List<string> friendly_fire_excused = new();
    public uint location;
    public float script_time;
    public List<MissionAmbiScene> ambi_scenes = new();
    public VectorSet<Costume> player_costumes = new();
}

public abstract partial class RandomMission : Mission, StateMachineGroup
{
    public HashSet<(string Player, int Faction)> rep_changes = new();
    public RefPtr<RandomMissionInfo> info = new();
    public List<MPlayer?> player_list = new();
    public SortedDictionary<uint, MPlayer?> player_map = new();
    public int players_left;
    public VectorSet<string> player_names = new();
    public float elapsed;
    public int failure_reason;

    public StateMachineGroup_State StateMachineGroup_state { get; } = new();

    public StateMachine_State StateMachine_state { get; } = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

    public virtual void process(SMEventData? @event) => StateMachineGroup.process(this, @event);
    public virtual void handle_state_change() => StateMachine.handle_state_change(this);
    public int get_state() => StateMachine.get_state(this);
    public void start() => StateMachine.start(this);
    public void set_state(int state) => StateMachine.set_state(this, state);
    public virtual void send_immediate_message(StateMachineMessage? message, uint receiver) =>
        MessageHandler.send_immediate_message(this, message, receiver);
    public virtual void send_delayed_message(StateMachineMessage? message, float delay, uint receiver) =>
        MessageHandler.send_delayed_message(this, message, delay, receiver);
    public uint get_id() => MessageHandler.get_id(this);
    public virtual void receive_message(StateMachineMessage? message) =>
        StateMachineMessageHandler.receive_message(this, message);
    public void send_delayed_message_to_me(StateMachineMessage? message, float delay, SM_MESSAGE_SCOPE scope, int state) =>
        StateMachineMessageHandler.send_delayed_message_to_me(this, message, delay, scope, state);
    public virtual void add_state_machine(StateMachineMessageHandler? machine) =>
        StateMachineGroup.add_state_machine(this, machine);
    public virtual void remove_state_machine(StateMachineMessageHandler? machine) =>
        StateMachineGroup.remove_state_machine(this, machine);
    public virtual void remove_state_machine(uint id) => StateMachineGroup.remove_state_machine(this, id);
    public void remove_dying_machines() => StateMachineGroup.remove_dying_machines(this);
}

public sealed partial class ContentModule
{
    internal readonly List<uint> loaded_systems = new();
}
