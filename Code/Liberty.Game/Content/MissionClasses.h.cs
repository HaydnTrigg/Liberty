
namespace Liberty.Game.Content;

public partial class ContentSaveData
{
    public uint client;
    public CFile? file;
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

    public abstract void write(CFile? file);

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
        objective.unknown00 = (uint)type;
    }

    public bool hidden;
    public ID_String id = new();
    public uint ids;
    public int index;
    public Mission? mission;
    public MPlayer? player;
    public Pub.Player.MissionObjective objective = new();
}

public partial class BaseObjective : MissionObjective, IClone<BaseObjective>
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

public partial class NavMarkerObjective : MissionObjective, IClone<NavMarkerObjective>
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

public partial class IdsObjective : MissionObjective, IClone<IdsObjective>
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

public partial class RepInstObjective : MissionObjective, IClone<RepInstObjective>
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

    public string @object { get; set => field = Text.Fit(value ?? "", 47); } = "";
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

public partial class ObjectObjective : MissionObjective, IClone<ObjectObjective>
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

public partial class TextObjective : MissionObjective, IClone<TextObjective>
{
    public TextObjective(Mission? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }

    public override void write(CFile? file)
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

public partial class NumberObjective : MissionObjective, IClone<NumberObjective>
{
    public NumberObjective(Mission? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }

    public override void write(CFile? file)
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

public partial class ObjectiveList : StdList<MissionObjective?>
{
    protected virtual void Destruct()
    {
        delete_all();
    }

    public void Delete() => Destruct();

    public virtual void vf04()
    {
    }

    public new virtual StdList<MissionObjective?>.Iterator erase(StdList<MissionObjective?>.Iterator first, StdList<MissionObjective?>.Iterator last)
    {
        return base.erase(first, last);
    }

    public new virtual StdList<MissionObjective?>.Iterator erase(StdList<MissionObjective?>.Iterator it)
    {
        return base.erase(it);
    }

    public new void insert(StdList<MissionObjective?>.Iterator where, MissionObjective? objective)
    {
        base.insert(where, objective);
    }

    public new bool contains(MissionObjective objective)
    {
        for (StdList<MissionObjective?>.Iterator it = begin(); it != end(); ++it)
        {
            if (it.Value!.equals(objective))
            {
                return true;
            }
        }
        return false;
    }

    public new ObjectiveList Clone()
    {
        ObjectiveList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectiveList other)
    {
        delete_all();
        foreach (MissionObjective? objective in other)
        {
            push_back(objective!.clone());
        }
    }
}

public partial class ObjectiveListEx : ObjectiveList
{
    public ObjectiveListEx()
    {
    }

    public object? owner;

    public new ObjectiveListEx Clone()
    {
        ObjectiveListEx copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ObjectiveListEx other)
    {
        base.CopyFrom(other);
        owner = other.owner;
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
        objectives.owner = this;
    }

    public uint id;
    public ObjectiveListEx objectives = new();
    public Mission? mission;
    public MPlayer? record;
    public bool in_trade_lane;
    public bool resending;
    public ObjectiveListEx objectives28 = new();
}

public partial class MissionShip : IClone<MissionShip>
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
        behavior.Delete();
        objectives.Delete();
    }

    public void Delete() => Destruct();

    public string nickname { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public ID_String npc_nickname = new();
    public StdList<uint> labels = new();
    public bool jumper;
    public bool original_jump_flag;
    public int ol_priority;
    public bool random_name;
    public ID_String init_objectives = new();
    public RefList objectives = new();
    public ID_String init_metabehavior = new();
    public RefPtr<RefCounted> behavior = new();
    public StdVector<StdPair<uint, uint>> cargo = new();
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
        labels.CopyFrom(other.labels);
        jumper = other.jumper;
        original_jump_flag = other.original_jump_flag;
        ol_priority = other.ol_priority;
        random_name = other.random_name;
        init_objectives = other.init_objectives;
        objectives.CopyFrom(other.objectives);
        init_metabehavior = other.init_metabehavior;
        behavior.release();
        behavior.@object = other.behavior.@object;
        if (behavior.@object != null)
        {
            behavior.@object.AddRef();
        }
        cargo.CopyFrom(other.cargo);
        hit_points = other.hit_points;
        initial_hit_points = other.initial_hit_points;
        radius = other.radius;
    }
}

public partial class MissionOwnedObject : IClone<MissionOwnedObject>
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

    public MissionOwnedObject Clone()
    {
        MissionOwnedObject copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionOwnedObject other)
    {
        @object = other.@object;
        owned = other.owned;
    }
}

public partial class MissionStoredEncounter
{
    public MissionStoredEncounter()
    {
        leader = -1;
        num_ships = 0;
        behavior = null;
        hit_pts = -1;
    }

    public ID_String owner = new();
    public int leader;
    public Transform transform = Transform.Identity;
    public int num_ships;
    public StdList<StdPair<VectorSet<uint>, float>> ship_types = new();
    public StdList<string> names = new();
    public RefList objectives = new();
    public MetaBehavior? behavior;
    public int ol_priority;
    public int hit_pts;

    protected virtual void Destruct()
    {
        objectives.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionWingGroup : IClone<MissionWingGroup>
{
    public ID_String label = new();
    public int leader;
    public ID_String member_label = new();
    public StdList<int> ships = new();

    public MissionWingGroup Clone()
    {
        MissionWingGroup copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionWingGroup other)
    {
        label = other.label;
        leader = other.leader;
        member_label = other.member_label;
        ships.CopyFrom(other.ships);
    }
}

public partial class MissionRandomEncounter
{
    public MissionRandomEncounter()
    {
        next_group = 0;
        ships_joined = 0;
    }

    public string name { get; set => field = Text.Fit(value ?? "", 31); } = "";
    public bool enabled;
    public ID_String id = new();
    public int next_group;
    public StdList<MissionWingGroup> groups = new(() => new MissionWingGroup());
    public global::Liberty.Game.Runtime.ComPtr<RandomEncounterParams> @params = new();
    public global::Liberty.Game.Runtime.ComPtr<RandomEncounterPzr> pzr = new();
    public int ships_joined;

    protected virtual void Destruct()
    {
        pzr.Dispose();
        @params.Dispose();
    }

    public void Delete() => Destruct();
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
        vibe = -1;
        faction = unchecked((uint)-1);
        @base = 0;
        voice = 0;
        costume_id = 0;
        visit = 0;
    }

    public uint id;
    public int state;
    public Pub.AI.Personality personality = new();
    public bool has_pilot;
    public float radius;
    public string name { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public Transform transform = Transform.Identity;
    public uint archetype;
    public uint system;
    public uint loadout;
    public int vibe;
    public uint faction;
    public uint @base;
    public uint voice;
    public uint costume_id;
    public StdList<uint> labels = new();
    public Costume costume = new();
    public FmtStr text = new();
    public byte visit;

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();
}

public partial class MissionLoot : IClone<MissionLoot>
{
    public MissionLoot()
    {
        id = 0;
        state = 0;
        rel_offset = new Vector(0.0f, 0.0f, 0.0f);
        rel_pos = false;
        unknownE8 = 0;
        cargo_id = SUBOBJ_ID_NONE;
        mission_loot = false;
    }

    public string name { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public uint id;
    public int state;
    public Pub.SpaceObj.LootInfo loot = new();
    public string rel_object { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public Vector rel_offset;
    public bool rel_pos;
    public uint unknownE8;
    public StdList<uint> labels = new();
    public ushort cargo_id;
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
        state = other.state;
        loot.CopyFrom(other.loot);
        rel_object = other.rel_object;
        rel_offset = other.rel_offset;
        rel_pos = other.rel_pos;
        unknownE8 = other.unknownE8;
        labels.CopyFrom(other.labels);
        cargo_id = other.cargo_id;
        mission_loot = other.mission_loot;
    }
}

public partial class MissionInvulnerable : IClone<MissionInvulnerable>
{
    public MissionInvulnerable(string name, float value, bool flag)
    {
        this.name = name;
        max_hp_loss = value;
        allow_player_damage = flag;
    }

    public string name { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public float max_hp_loss;
    public bool allow_player_damage;

    public MissionInvulnerable Clone()
    {
        return new MissionInvulnerable(name, max_hp_loss, allow_player_damage);
    }

    public void CopyFrom(MissionInvulnerable other)
    {
        name = other.name;
        max_hp_loss = other.max_hp_loss;
        allow_player_damage = other.allow_player_damage;
    }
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

    public string from { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public string to { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public int from_rep;
    public int to_rep;
    public float attitude;
}

public partial class MissionTrigger : IClone<MissionTrigger>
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
    public StdList<TriggerAction?> actions = new();
    public MissionBase? mission;
    public StdVector<int> events = new();
    public bool repeatable;
    public ID_String id = new();

    public MissionTrigger Clone()
    {
        MissionTrigger copy = new(mission, id);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionTrigger other)
    {
        state = other.state;
        condition = other.condition;
        actions.CopyFrom(other.actions);
        mission = other.mission;
        events.CopyFrom(other.events);
        repeatable = other.repeatable;
        id = other.id;
    }
}

public partial class MissionAmbiScene : IClone<MissionAmbiScene>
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

    public string script { get; set => field = Text.Fit(value ?? "", 127); } = "";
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

public partial class MissionRtc : IClone<MissionRtc>
{
    public MissionRtc()
    {
        scene = -1;
        info = null;
        played = false;
        repeatable = false;
    }

    public string file { get; set => field = Text.Fit(value ?? "", 127); } = "";
    public int scene;
    public SceneInfo? info;
    public bool played;
    public bool repeatable;

    public MissionRtc Clone()
    {
        MissionRtc copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionRtc other)
    {
        file = other.file;
        scene = other.scene;
        info = other.info;
        played = other.played;
        repeatable = other.repeatable;
    }
}

public partial class MissionTimer : IClone<MissionTimer>
{
    public float time;
    public TriggerAction? action;

    public MissionTimer Clone()
    {
        MissionTimer copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionTimer other)
    {
        time = other.time;
        action = other.action;
    }
}

public partial class MissionFormation : IClone<MissionFormation>
{
    public string nickname { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public SystemInfo? system;
    public Transform transform = Transform.Identity;
    public float rel_angle;
    public string rel_object { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public float rel_distance;
    public bool rel_pos;
    public bool has_orientation;
    public string arrival_object { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public uint arrival_obj;
    public int arrival_index;
    public ID_String formation = new();
    public StdVector<MissionShip> ships = new(() => new MissionShip());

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
            ships.CopyFromDeep(other.ships);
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

    public abstract bool handle_event(int @event, object? data);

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
    public StdVector<uint> events = new();
}

public partial class MissionBaseObjects
{
    public MissionBaseObjects()
    {
        quiet = false;
    }

    public void delete_objects()
    {
        for (StdMap<uint, MissionBaseObject?>.Iterator it = objects.begin(); it != objects.end(); it = objects.erase(it))
        {
            it.Value.second?.Delete();
        }
    }

    public StdMap<uint, MissionBaseObject?> objects = new();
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
    public virtual int vf1C()
    {
        return 0;
    }

    public virtual int get_mission_system()
    {
        return 0;
    }

    public virtual int get_jump_pref()
    {
        return 0;
    }

    public virtual int vf28()
    {
        return 0;
    }

    public virtual bool fail_on_ship_lost()
    {
        return true;
    }

    public virtual bool fail_on_member_ship_lost(int arg0)
    {
        return false;
    }

    public virtual bool fail_on_solo_ship_lost()
    {
        return true;
    }

    public virtual bool fail_on_owner_left()
    {
        return false;
    }

    public virtual bool fail_on_member_left(int arg0)
    {
        return false;
    }

    public virtual bool vf44()
    {
        return true;
    }

    public virtual void vf50(int arg0, int arg1)
    {
    }

    public virtual int parse_state(string? arg0)
    {
        return -1;
    }

    public virtual string? vf6C(int arg0)
    {
        return "NOT_IMPLEMENTED";
    }

    public virtual void on_ship_system_enter(object? arg0)
    {
    }

    public uint id;
    public MPlayer? owner_player;
    public uint owner_client;
    public int reward;
    public float heartbeat;
    public bool at_save_point;
    public bool ended;
    public StdList<MissionOwnedObject> jumpers = new(() => new MissionOwnedObject());
    public uint jump_system;
    public uint jump_gate;
    public bool jumpers_waiting;
    public float jump_in_timer;
    public ID_String unknown38 = new();
    public StdMap<uint, MissionPlayer?> players = new();
    public FmtStr mission_title = new();
    public FmtStr mission_offer = new();
    public byte mission_type;
    public bool destroyed;
    public float resend_timer;
    public int unknown88;
    public StdList<MissionStoredEncounter> stored_encounters = new(() => new MissionStoredEncounter());
    public StdList<MissionRandomEncounter> random_encounters = new(() => new MissionRandomEncounter());
    public StdMap<uint, NpcShip?> npc_ships = new();
    public StdList<MissionFormation> formations = new(() => new MissionFormation());
    public StdList<MissionSolar> solars = new(() => new MissionSolar());
    public StdList<MissionLoot> loots = new(() => new MissionLoot());
    public StdVector<uint> docked_clients = new();
    public StdMultiMap<uint, uint> label_objects = new();
    public StdMap<uint, RefList> obj_lists = new(() => new RefList());
    public StdMap<uint, RefList> meta_behaviors = new(() => new RefList());
    public StdList<MissionFormation> stored_formations = new(() => new MissionFormation());
    public StdList<string> stored_solars = new();
    public StdList<string> marked_objects = new();
    public StdList<MissionInvulnerable> invulnerables = new();
    public StdList<string> decloaked_objects = new();
    public StdVector<MissionVibe> vibes = new(() => new MissionVibe());
    public VectorSet<int> vibe_groups = new();
    public StdMap<uint, SpaceNpc> npcs = new(() => new SpaceNpc());
    public StdMap<uint, NpcShipArch> npc_ship_archs = new(() => new NpcShipArch());
    public int jump_in_delay;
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
        legs.clear();
    }

    public ObjectiveListEx objectives = new();
    public Vector target_position;
    public uint target_id;
    public float target_radius;
    public string target_name { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public StdList<GuideWaypoint> legs = new(() => new GuideWaypoint());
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

public partial class MissionRepChangeRequest : IClone<MissionRepChangeRequest>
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

    public MissionRepChangeRequest Clone()
    {
        MissionRepChangeRequest copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionRepChangeRequest other)
    {
        offered = other.offered;
        pending = other.pending;
        system = other.system;
        groups.CopyFrom(other.groups);
    }
}

public partial class MissionBase : Mission
{
    public void activate_start_triggers()
    {
        for (StdMap<uint, uint>.Iterator trigger = start_triggers.begin(); trigger != start_triggers.end(); ++trigger)
        {
            activate_trigger(trigger.Value.first);
        }
    }

    public void activate_pending_trigger(StdMap<uint, uint>.Iterator pending)
    {
        uint id = pending.Value.first;
        pending_triggers.erase(pending);
        activate_trigger(id);
    }

    public void reset_triggers()
    {
        active_triggers.clear();
        for (StdMap<uint, MissionTrigger>.Iterator it = triggers.begin(); it != triggers.end(); ++it)
        {
            it.Value.second.delete_parts();
        }
        triggers.clear();
    }

    public StdMap<uint, MissionTrigger> triggers = new();
    public StdList<StdMap<uint, MissionTrigger>.Iterator> active_triggers = new();
    public StdMap<uint, uint> pending_triggers = new();
    public StdMap<uint, uint> start_triggers = new();
    public StdList<MissionTimer> timers = new(() => new MissionTimer());
    public MissionBaseObjects nags = new();
    public MissionNavPath nav_path = new();
    public MissionOwner? story;
    public int state_num;
    public int new_state_num;
    public bool unknown2B0;
    public int unknown2B4;
    public int story_state;
    public int story_cue;
    public int unknown2C0;
    public int save_strid;
    public bool player_held;
    public MissionRepChangeRequest rep_request = new();
    public ID_String save_trigger = new();
    public int result_text;
    public bool state_loaded;
    public StdList<MissionRtc> rtcs = new(() => new MissionRtc());
    public StdList<string> friendly_fire_excused = new();
    public uint location;
    public float script_time;
    public StdList<MissionAmbiScene> ambi_scenes = new(() => new MissionAmbiScene());
    public VectorSet<Costume> player_costumes = new();
}

public abstract partial class RandomMission : Mission, StateMachineGroup
{
    public static StdList<uint> loaded_systems = new();
    public StdMultiMap<string, int> rep_changes = new();
    public RefPtr<RandomMissionInfo> info = new();
    public StdVector<MPlayer?> player_list = new();
    public StdMap<uint, MPlayer?> player_map = new();
    public int players_left;
    public VectorSet<string> player_names = new();
    public float elapsed;
    public int unknown238;
    public int failure_reason;

    public StateMachineGroup_State StateMachineGroup_state { get; } = new();

    public StateMachine_State StateMachine_state { get; } = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

    public virtual void process(SMEventData? @event) => StateMachineGroup.process(this, @event);
    public virtual void handle_state_change() => StateMachine.handle_state_change(this);
    public int get_state() => StateMachine.get_state(this);
    public int get_next_state() => StateMachine.get_next_state(this);
    public void reset() => StateMachine.reset(this);
    public void start() => StateMachine.start(this);
    public void set_state(int state) => StateMachine.set_state(this, state);
    public bool is_state_change_pending() => StateMachine.is_state_change_pending(this);
    public void complete_state_change() => StateMachine.complete_state_change(this);
    public virtual void send_immediate_message(StateMachineMessage? message, uint receiver) =>
        MessageHandler.send_immediate_message(this, message, receiver);
    public virtual void send_delayed_message(StateMachineMessage? message, float delay, uint receiver) =>
        MessageHandler.send_delayed_message(this, message, delay, receiver);
    public virtual void send_delayed_message_to_me(StateMachineMessage? message, float delay, int state) =>
        MessageHandler.send_delayed_message_to_me(this, message, delay, state);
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
