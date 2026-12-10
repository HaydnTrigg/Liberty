global using static Liberty.Game.Content.EncounterStateMachine_h;

namespace Liberty.Game.Content;

public partial class SolarStateMessage : StateMachineMessage
{
    public SolarStateMessage(uint type, uint @object) : base(type)
    {
        this.@object = @object;
    }

    public uint @object;

    public new SolarStateMessage Clone()
    {
        SolarStateMessage copy = new(message_type, @object);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SolarStateMessage other)
    {
        base.CopyFrom(other);
        @object = other.@object;
    }
}

public partial class LootStateMessage : StateMachineMessage
{
    public LootStateMessage(uint type, uint @object, uint value) : base(type)
    {
        this.@object = @object;
        this.value = value;
    }

    public uint @object;
    public uint value;

    public new LootStateMessage Clone()
    {
        LootStateMessage copy = new(message_type, @object, value);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LootStateMessage other)
    {
        base.CopyFrom(other);
        @object = other.@object;
        value = other.value;
    }
}

public partial class LootPlayerMessage : LootStateMessage
{
    public LootPlayerMessage(uint type, uint @object, uint value, uint target) : base(type, @object, value)
    {
        this.target = target;
    }

    public uint target;

    public new LootPlayerMessage Clone()
    {
        LootPlayerMessage copy = new(message_type, @object, value, target);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(LootPlayerMessage other)
    {
        base.CopyFrom(other);
        target = other.target;
    }
}

public partial class ShipStateMessage : StateMachineMessage
{
    public ShipStateMessage(uint type, int group, uint @object) : base(type)
    {
        this.group = group;
        this.@object = @object;
    }

    public int group;
    public uint @object;

    public new ShipStateMessage Clone()
    {
        ShipStateMessage copy = new(message_type, group, @object);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipStateMessage other)
    {
        base.CopyFrom(other);
        group = other.group;
        @object = other.@object;
    }
}

public partial class EncounterValueMessage : StateMachineMessage
{
    public uint value;

    public new EncounterValueMessage Clone()
    {
        EncounterValueMessage copy = new(value);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterValueMessage other)
    {
        base.CopyFrom(other);
        value = other.value;
    }
}

public partial class EncounterRuleMessage : StateMachineMessage
{
    public EncounterRuleMessage(uint type, GcsCopyableSequence? sequence) : base(type)
    {
        rule = sequence!.clone();
    }

    protected override void Destruct()
    {
        rule!.Delete();
        base.Destruct();
    }

    public GcsCopyableSequence? rule;

    public new EncounterRuleMessage Clone()
    {
        EncounterRuleMessage copy = new(message_type, rule);
        copy.CopyFrom(this);
        return copy;
    }
}

public partial class EncounterObjectiveBase : EncounterText
{
    public EncounterObjectiveBase()
    {
        objective_state = 58;
        type = 0;
    }

    public virtual int get_kind()
    {
        return 1;
    }

    public virtual bool get_position(ref Vector position)
    {
        return false;
    }

    public virtual void set_position(Vector position)
    {
    }

    public virtual bool get_system(ref uint system)
    {
        return false;
    }

    public int get_type()
    {
        return type;
    }

    public int objective_state;
    public int type;

    public new EncounterObjectiveBase Clone()
    {
        EncounterObjectiveBase copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterObjectiveBase other)
    {
        base.CopyFrom(other);
        objective_state = other.objective_state;
        type = other.type;
    }
}

public partial class EncounterObjective : EncounterObjectiveBase
{
    public EncounterObjective()
    {
    }

    public override int get_kind()
    {
        return 2;
    }

    public FmtStr.NavMarker marker = new();

    public new EncounterObjective Clone()
    {
        EncounterObjective copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterObjective other)
    {
        base.CopyFrom(other);
        marker.CopyFrom(other.marker);
    }
}

public partial class EncounterObjectsObjective : EncounterObjective
{
    public override int get_kind()
    {
        return 3;
    }

    public StdVector<uint> ids = new();
    public StdVector<MPlayer?>? players;

    public new EncounterObjectsObjective Clone()
    {
        EncounterObjectsObjective copy = new(this);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterObjectsObjective other)
    {
        base.CopyFrom(other);
        ids.CopyFrom(other.ids);
        players = other.players;
    }
}

public partial class EncounterTimedObjective : EncounterObjective
{
    public EncounterTimedObjective()
    {
        time = 0;
        objective_state = 218;
    }

    public override EncounterObjectiveBase? clone()
    {
        return ((EncounterObjectiveBase)this).Clone();
    }

    public override int get_kind()
    {
        return 4;
    }

    public int time;
}

public partial class EncounterRuleTable : StdMap<int, EncounterObjective?>
{
    public EncounterRuleTable()
    {
    }
}

public partial class EncounterCommLine : GcsPlayerLine
{
    public uint get_voice()
    {
        if (voice == 0)
        {
            Pub.SpaceObj.GetVoiceID(sender, ref voice);
        }
        return voice;
    }

    public int speaker;
    public int audience;
    public string line { get; set => field = Text.Fit(value ?? "", 63); } = "";
    public bool ready;

    public new EncounterCommLine Clone()
    {
        EncounterCommLine copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterCommLine other)
    {
        base.CopyFrom(other);
        speaker = other.speaker;
        audience = other.audience;
        line = other.line;
        ready = other.ready;
    }
}

public partial class EncounterCondition : GcsCopyableSequence, IClone<EncounterCondition>
{
    public EncounterCondition()
    {
        started = false;
        delay = 0.0f;
        @event = 0;
    }

    public bool started;
    public float delay;
    public int @event;

    public EncounterCondition Clone()
    {
        EncounterCondition copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterCondition other)
    {
        lines.CopyFrom(other.lines);
        done = other.done;
        started = other.started;
        delay = other.delay;
        @event = other.@event;
    }
}

public partial class EncounterObjectPart : MissionLoot, IClone
{
    public EncounterObjectPart()
    {
        kind = 0;
        goal = 0;
        critical_loot = null;
    }

    public int kind;
    public int goal;
    public VignetteCriticalLoot? critical_loot;

    public new EncounterObjectPart Clone()
    {
        EncounterObjectPart copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterObjectPart other)
    {
        base.CopyFrom(other);
        kind = other.kind;
        goal = other.goal;
        critical_loot = other.critical_loot;
    }

    object IClone.CloneObject() => Clone();
}

public partial class EncounterShipSpawn : MissionShip
{
    public EncounterShipSpawn()
    {
        name = null;
        flags = OBJECT_TARGET;
        role = SHIP_ROLE_DEFENSIVE;
    }

    public SpaceNpc npc = new();
    public NpcRepInfo? name;
    public uint flags;
    public int role;
    public StdVector<EncounterObjectPart> parts = new(() => new EncounterObjectPart());

    public new EncounterShipSpawn Clone()
    {
        EncounterShipSpawn copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterShipSpawn other)
    {
        base.CopyFrom(other);
        npc.CopyFrom(other.npc);
        name = other.name;
        flags = other.flags;
        role = other.role;
        parts.clear();
        foreach (EncounterObjectPart part in other.parts)
        {
            parts.push_back(part.Clone());
        }
    }
}

public partial class EncounterShipGroup
{
    public int get_id()
    {
        return id;
    }

    public bool required;
    public bool spawned;
    public bool ends_ship_objectives;
    public int spawn_kind;
    public int spawn_value;
    public SystemInfo? system;
    public Transform transform = Transform.Identity;
    public float attitude;
    public string launch_solar { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public uint queue;
    public int dock_index;
    public ID_String formation = new();
    public StdVector<EncounterShipSpawn> ships = new(() => new EncounterShipSpawn());
    public int id;
}

public partial class EncounterShipGroups : StdVector<EncounterShipGroup>
{
    public bool has_waiting()
    {
        foreach (EncounterShipGroup group in this)
        {
            if (group.required && !group.spawned)
            {
                return true;
            }
        }
        return false;
    }
}

public partial class EncounterSolarGroup : MissionSolar
{
    public EncounterSolarGroup()
    {
        attitude = ENCOUNTER_NO_ATTITUDE;
        solar = null;
        kind = -1;
        system = 0;
        flags = OBJECT_INVINCIBLE;
        hit_points = -1;
    }

    public partial struct Invincibility
    {
        public Invincibility()
        {
            health = 0.0f;
            from_players = false;
        }

        public float health;
        public bool from_players;
    }

    public float attitude;
    public KillableSolar? solar;
    public int kind;
    public new uint system;
    public uint flags;
    public EncounterSolarGroup.Invincibility invincible = new();
    public int hit_points;
    public StdVector<EncounterObjectPart> parts = new(() => new EncounterObjectPart());
}

public partial class EncounterSpawner : MessageHandler
{
    public virtual void receive_message(StateMachineMessage? message)
    {
    }

    public bool active;
    public StdList<EncounterCondition> conditions = new(() => new EncounterCondition());
    public EncounterRuleTable table = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

    protected virtual void Destruct()
    {
        table.Delete();
        foreach (EncounterCondition condition in conditions)
        {
            condition.Delete();
        }
        MessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();

    public virtual void send_immediate_message(StateMachineMessage? message, uint receiver) =>
        MessageHandler.send_immediate_message(this, message, receiver);
    public virtual void send_delayed_message(StateMachineMessage? message, float delay, uint receiver) =>
        MessageHandler.send_delayed_message(this, message, delay, receiver);
    public virtual void send_delayed_message_to_me(StateMachineMessage? message, float delay, int state) =>
        MessageHandler.send_delayed_message_to_me(this, message, delay, state);
    public uint get_id() => MessageHandler.get_id(this);
}

public partial class BattleShipSpawner : EncounterSpawner
{
    public EncounterShipGroups groups = new();
    public Vector position;

    protected override void Destruct()
    {
        foreach (EncounterShipGroup group in groups)
        {
            foreach (EncounterShipSpawn ship in group.ships)
            {
                ship.Delete();
            }
        }
        base.Destruct();
    }
}

public partial class PreBattleSpawner : BattleShipSpawner
{
    public PreBattleSpawner()
    {
        end_kind = 0;
        end_value = -1;
    }

    public int end_kind;
    public int end_value;
}

public partial class MainBattleSolarSpawner : EncounterSpawner
{
    public Vector position;
    public StdList<EncounterSolarGroup> groups = new(() => new EncounterSolarGroup());

    protected override void Destruct()
    {
        foreach (EncounterSolarGroup group in groups)
        {
            group.Delete();
        }
        base.Destruct();
    }
}

public partial class BattleEncounterDesc : EncounterDesc
{
    public ref readonly Vector main_position()
    {
        return ref main_solars.active ? ref main_solars.position : ref main_battle.position;
    }

    public EncounterSpawner spawner = new();
    public PreBattleSpawner pre_battle = new();
    public MainBattleSolarSpawner main_solars = new();
    public BattleShipSpawner main_battle = new();
    public NpcRepInfo npc = new();
}

public partial class EncounterObject
{
    public EncounterObject()
    {
        hostile = true;
        state = OBJECT_ALIVE;
        flags = 0;
        attitude = ENCOUNTER_NO_ATTITUDE;
        @object = 0;
        npc = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public uint get_object()
    {
        return @object;
    }

    public bool hostile;
    public string name { get; set => field = Text.Fit(value ?? "", 47); } = "";
    public int state;
    public uint flags;
    public float attitude;
    public uint @object;
    public NpcShip? npc;
    public StdVector<EncounterObjectPart> parts = new(() => new EncounterObjectPart());

    public void CopyFrom(EncounterObject other)
    {
        hostile = other.hostile;
        name = other.name;
        state = other.state;
        flags = other.flags;
        attitude = other.attitude;
        @object = other.@object;
        npc = other.npc;
        parts.CopyFromDeep(other.parts);
    }
}

public partial class EncounterSolar : EncounterObject, IClone<EncounterSolar>
{
    public EncounterSolar()
    {
        kind = -1;
        rep = -1;
    }

    public int kind;
    public int rep;

    public EncounterSolar Clone()
    {
        EncounterSolar copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterSolar other)
    {
        base.CopyFrom(other);
        kind = other.kind;
        rep = other.rep;
    }
}

public partial class EncounterLoot : EncounterObject, IClone<EncounterLoot>
{
    public EncounterLoot()
    {
        owner = 0;
        count = 0;
        kind = 0;
        goal = 0;
        client = 0;
        cargo = SUBOBJ_ID_NONE;
        good = 0;
    }

    public uint owner;
    public int count;
    public int kind;
    public int goal;
    public uint client;
    public ushort cargo;
    public uint good;

    public EncounterLoot Clone()
    {
        EncounterLoot copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterLoot other)
    {
        base.CopyFrom(other);
        owner = other.owner;
        count = other.count;
        kind = other.kind;
        goal = other.goal;
        client = other.client;
        cargo = other.cargo;
        good = other.good;
    }
}

public partial class EncounterShip : EncounterObject, IClone<EncounterShip>
{
    public EncounterShip()
    {
        role = 0;
        group = 0;
    }

    public int role;
    public int group;

    public EncounterShip Clone()
    {
        EncounterShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterShip other)
    {
        base.CopyFrom(other);
        role = other.role;
        group = other.group;
    }
}

public partial class EncounterObjectList : StdList<EncounterObject?>
{
}

public abstract partial class EncounterObjectMachine : StateMachineMessageHandler
{
    public EncounterObjectMachine(uint owner)
    {
        StateMachineMessageHandler.Construct(this, g_message_router);
        this.owner = owner;
    }

    public uint owner;

    public StateMachine_State StateMachine_state { get; } = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

    public abstract bool handle_event(SMEventData? @event, int state);

    public virtual void process(SMEventData? @event) => StateMachine.process(this, @event);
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

    protected virtual void Destruct()
    {
        StateMachineMessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();
}

public partial class EncounterSolarMachine : EncounterObjectMachine
{
    public EncounterSolarMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? find(uint @object)
    {
        return solars.find(@object);
    }

    public void add(EncounterSolar record)
    {
        solars.push_back(record.Clone());
    }

    public EncounterObjectList solars = new();
}

public partial class EncounterLootMachine : EncounterObjectMachine
{
    public EncounterLootMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? find(uint @object)
    {
        return loot.find(@object);
    }

    public EncounterObjectList loot = new();
}

public partial class EncounterShipMachine : EncounterObjectMachine
{
    public EncounterShipMachine(uint owner) : base(owner)
    {
    }

    public EncounterObject? find(uint @object)
    {
        return ships.find(@object);
    }

    public void add(EncounterShip record)
    {
        ships.push_back(record.Clone());
    }

    public EncounterObjectList ships = new();
}

public partial class ShipCountTrigger : StateTrigger
{
    public ShipCountTrigger(uint id, uint receiver, EncounterObjectList? ships, int count) : base(id, receiver, true, 1.0f)
    {
        this.ships = ships;
        this.count = count;
    }

    public EncounterObjectList? ships;
    public int count;
}

public partial class ShipHealthTrigger : StateTrigger
{
    public ShipHealthTrigger(uint id, uint receiver, EncounterObjectList? ships, int percent, int role) : base(id, receiver, true, 1.0f)
    {
        this.ships = ships;
        this.percent = percent;
        this.role = role;
    }

    public EncounterObjectList? ships;
    public int percent;
    public int role;
}

public partial class BattleEncounter : EncounterGroup
{
    public BattleEncounter(EncounterDesc? desc) : base(desc)
    {
        left_time = -1.0f;
        this.desc = new EncounterDescRef(desc);
    }

    public float left_time;
    public EncounterDescRef desc;

    protected override void Destruct()
    {
        desc.Delete();
        base.Destruct();
    }
}

public static partial class Globals
{
    public const float ENCOUNTER_NO_ATTITUDE = -2.0f;
    public const int OBJECTIVE_MARKER_VALUE = 1101;
    public const float ENCOUNTER_HOSTILE_ATTITUDE = -0.9f;
    public const float BATTLE_RADIUS = 3500.0f;
    public const float BATTLE_OUTER_RADIUS = 9500.0f;
    public const float BATTLE_COMM_RANGE_SQUARED = 1.0e8f;
    public const float BATTLE_ALERT_RANGE = 10000.0f;
    public const float BATTLE_SOLAR_SPAWN_RANGE = 7500.0f;
    public const float BATTLE_SHIP_SPAWN_RANGE = 2500.0f;
    public const float BATTLE_STAY_RANGE = 2000.0f;
    public const float BATTLE_RETURN_TIME_MP = 45.0f;
    public const float BATTLE_END_DELAY = 5.0f;
    public const float BATTLE_END_FLAGS_TIME = 120.0f;
    public static float g_battle_return_time = 30.0f;
    public static uint MSG_SHIP_DESTROYED;
    public static uint MSG_SHIP_GROUP_DESTROYED;
    public static uint MSG_SHIP_LAST_DESTROYED;
    public static uint MSG_SOLAR_DESTROYED;
    public static uint MSG_LOOT_CREATED;
    public static uint MSG_LOOT_DESTROYED;
    public static uint MSG_LOOT_TRACTORED;
    public static uint MSG_LOOT_ALL_GONE;
    public static uint MSG_LOOT_DOCKED;
    public static uint MSG_LOOT_DROPPED;
    public static uint MSG_LOOT_VANISHED;
    public static uint MSG_DROP_LOOT;
    public static uint MSG_RETURN_TIME;
    public static uint MSG_SPAWN_GROUP;
    public static uint MSG_ENCOUNTER_RULE;
    public static uint MSG_ENCOUNTER_EVENT;
}

public static partial class EncounterStateMachine_h
{
    public const int OBJECTIVE_GUIDE_TO_PRE_BATTLE = 1;
    public const int OBJECTIVE_GUIDE_TO_MAIN_BATTLE = 2;
    public const int OBJECTIVE_GUIDE_TO_MAIN_FROM_PRE = 3;
    public const int OBJECTIVE_KILL_BIG_SOLAR = 4;
    public const int OBJECTIVE_KILL_OTHER_SOLARS = 5;
    public const int OBJECTIVE_KILL_SHIPS = 6;
    public const int OBJECTIVE_KILL_BIG_SHIPS = 7;
    public const int OBJECTIVE_DONT_KILL_SHIPS = 8;
    public const int OBJECTIVE_RETURN_TO_BATTLE = 9;
    public const int OBJECTIVE_DESTROY_LOOT = 10;
    public const int OBJECTIVE_TRACTOR_LOOT = 11;
    public const int OBJECTIVE_RETURN_LOOT = 12;
    public const int OBJECTIVE_JETTISON_LOOT = 13;
    public const int OBJECTIVE_PB_KILL_SHIPS = 19;
    public const int OBJECTIVE_PB_KILL_BIG_SHIPS = 20;
    public const int OBJECTIVE_PB_DONT_KILL_SHIPS = 21;
    public const int OBJECTIVE_MB_KILL_SHIPS = 22;
    public const int OBJECTIVE_MB_KILL_BIG_SHIPS = 23;
    public const int OBJECTIVE_MB_DONT_KILL_SHIPS = 24;
    public const int COMM_IN_SPACE_IN_SYSTEM = 1;
    public const int COMM_IN_SPACE_NOT_IN_SYSTEM = 2;
    public const int COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE = 3;
    public const int COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN = 4;
    public const int COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN = 5;
    public const int COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE = 6;
    public const int COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE = 7;
    public const int COMM_FIRST_FRIENDLY_SPAWN = 8;
    public const int COMM_FIRST_DEFENSIVE_SHIP_SPAWN = 9;
    public const int COMM_FIRST_BIG_SHIP_SPAWN = 10;
    public const int COMM_LEFT_COMBAT_AREA = 11;
    public const int COMM_REENTERED_COMBAT_AREA = 12;
    public const int COMM_GLOBAL_SUCCESS = 13;
    public const int COMM_GLOBAL_FAIL_COMBAT_RANGE = 14;
    public const int COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT = 15;
    public const int COMM_GLOBAL_FAIL_OTHER = 16;
    public const int COMM_BASE = 1;
    public const int COMM_BIG_SOLAR = 2;
    public const int COMM_BIG_SHIP = 3;
    public const int COMM_DEFENSIVE_SHIP = 4;
    public const int COMM_FRIENDLY_SHIP = 5;
    public const int COMM_PLAYER = 6;
    public const int COMM_ALL_PLAYERS = 7;
    public const int COMM_PLAYERS_IN_RANGE = 8;
    public const int COMM_PLAYERS_OUT_OF_RANGE = 9;
    public const int COMM_PLAYERS_IN_SYSTEM = 10;
    public const int COMM_PLAYERS_OUT_OF_SYSTEM = 11;
    public const int ENCOUNTER_START = 0;
    public const int ENCOUNTER_WAIT = 1;
    public const int ENCOUNTER_READY = 2;
    public const int ENCOUNTER_BEGIN = 3;
    public const int ENCOUNTER_SUCCESS = 5;
    public const int ENCOUNTER_FAILED = 6;
    public const int ENCOUNTER_DONE = 7;
    public const int ENCOUNTER_TO_PRE_BATTLE = 8;
    public const int ENCOUNTER_PRE_BATTLE = 9;
    public const int ENCOUNTER_TO_MAIN_BATTLE = 10;
    public const int ENCOUNTER_MAIN_BATTLE = 11;
    public const int ENCOUNTER_LOOT = 12;
    public const int SHIP_ROLE_DEFENSIVE = 1;
    public const int SHIP_ROLE_BIG = 2;
    public const int LOOT_GOAL_DESTROY = 1;
    public const int LOOT_GOAL_TRACTOR = 2;
    public const int LOOT_GOAL_RETURN = 3;
    public const int PART_BONUS_LOOT = 1;
    public const int PART_CRITICAL_LOOT = 2;
    public const int OBJECT_ALIVE = 2;
    public const int OBJECT_DESTROYED = 3;
    public const int OBJECT_CARRIED = 4;
    public const int OBJECT_INVINCIBLE = 1;
    public const int OBJECT_TARGET = 2;
    public const int SPAWN_WITH_PREVIOUS = 0;
    public const int SPAWN_AFTER_START = 1;
    public const int SPAWN_AFTER_PREVIOUS = 2;
    public const int SPAWN_SHIPS_LEFT = 3;
}
