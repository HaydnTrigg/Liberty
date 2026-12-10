
namespace Liberty.Game.Content;

public partial class TriggerMessage : StateMachineMessage
{
    public TriggerMessage(uint trigger, bool last, uint @object) : base(SMM_TRIGGER)
    {
        this.trigger = trigger;
        this.last = last;
        this.@object = @object;
    }

    public uint trigger;
    public bool last;
    public uint @object;

    public new TriggerMessage Clone()
    {
        TriggerMessage copy = new TriggerMessage(0, false, 0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(TriggerMessage other)
    {
        base.CopyFrom(other);
        trigger = other.trigger;
        last = other.last;
        @object = other.@object;
    }
}

public abstract partial class StateTrigger : StateMachineMessageHandler
{
    public abstract bool on_wait(SMEventData? @event, int state);

    public uint receiver;
    public uint @object;
    public bool once;
    public float delay;
    public double fire_time;
    public uint id;

    public StateMachine_State StateMachine_state { get; } = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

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

public partial class PlayerNearTrigger : StateTrigger
{
    public Vector position;
    public float radius_sq;
    public uint system;
    public StdVector<MPlayer?>? players;
}

public partial class TimerTrigger : StateTrigger
{
    public float time;
}

public partial class PlayerFarTrigger : StateTrigger
{
    public Vector position;
    public float radius_sq;
    public uint system;
    public StdVector<MPlayer?>? players;
}

public abstract partial class TriggerGroup : StateMachineGroup
{
    protected void remove_all(StdVector<uint> ids)
    {
        StdVector<uint>.Iterator it = ids.begin();
        while (it != ids.end())
        {
            remove_state_machine(it.Value);
            it = ids.erase(it);
        }
    }

    protected StdVector<uint> triggers = new();
    protected StdVector<uint> state_triggers = new();

    public StateMachineGroup_State StateMachineGroup_state { get; } = new();

    public StateMachine_State StateMachine_state { get; } = new();

    public MessageHandler_State MessageHandler_state { get; } = new();

    public abstract bool handle_event(SMEventData? @event, int state);

    public virtual void process(SMEventData? @event) => StateMachineGroup.process(this, @event);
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

public partial class EncounterTimerMessage : StateMachineMessage
{
    public uint value;

    public new EncounterTimerMessage Clone()
    {
        EncounterTimerMessage copy = new EncounterTimerMessage(0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterTimerMessage other)
    {
        base.CopyFrom(other);
        value = other.value;
    }
}

public partial class EncounterEventMessage : StateMachineMessage
{
    public uint value;

    public new EncounterEventMessage Clone()
    {
        EncounterEventMessage copy = new EncounterEventMessage(0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterEventMessage other)
    {
        base.CopyFrom(other);
        value = other.value;
    }
}

public partial interface IEncounterTextParams
{
    bool append_param(int param, FmtStr? text);
}

public partial class EncounterText : IClone<EncounterText>
{
    public EncounterText()
    {
        strid = 0;
    }

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();

    public FmtStr text = new();
    public uint strid;
    public StdVector<int> @params = new();

    public EncounterText Clone()
    {
        EncounterText copy = new EncounterText();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EncounterText other)
    {
        text.CopyFrom(other.text);
        strid = other.strid;
        @params.CopyFrom(other.@params);
    }
}

public partial class EncounterDesc : IEncounterTextParams, RefCounted
{
    public RandomMission? mission;
    public int kind;
    public SystemInfo? system;
    public int mc_costume;
    public uint voice;
    public uint offer_base;
    public uint offer_group;
    public uint enemy_group;
    public float level;
    public int reward;
    public float rep_hit;
    public float rep_reward;
    public FmtStr title = new();
    public byte mission_type;
    public EncounterText reward_text = new();
    public EncounterText failure_text = new();

    public RefCounted_State RefCounted_state { get; } = new();
}

public partial class EncounterDescRef
{
    public EncounterDescRef(EncounterDesc? desc)
    {
        this.desc = desc;
        ((IRefCounted)desc!).AddRef();
    }

    protected virtual void Destruct()
    {
        if (desc != null)
        {
            ((IRefCounted)desc).Release();
            desc = null;
        }
    }

    public void Delete() => Destruct();

    public EncounterDesc? desc;
}

public abstract partial class EncounterGroup : TriggerGroup, IEncounterTextParams
{
    protected override void Destruct()
    {
        description.Delete();
        tasks.Delete();
        base.Destruct();
    }

    public abstract void on_timeout();

    public EncounterSolarMachine? solars;
    public EncounterShipMachine? ships;
    public EncounterLootMachine? loot;
    public ObjectiveList tasks = new();
    public bool objectives_changed;
    public StdVector<EncounterObjective?> objectives = new();
    public RandomMission? mission;
    public EncounterDescRef description;
    public Vector position;
    public float radius;
    public bool defensive_spawned;
    public bool big_ship_spawned;
    public bool friendly_spawned;
    public bool engaged;
    public int result;

    public abstract bool append_param(int param, FmtStr? text);
}

public partial class VignetteParams : IClone<VignetteParams>
{
    public uint offer_group;
    public uint enemy_group;
    public int reward;
    public float rep_reward;
    public float rep_hit;
    public uint offer_base;
    public float difficulty;
    public uint zone;
    public Vector position;
    public uint player;
    public uint system;

    public VignetteParams Clone()
    {
        VignetteParams copy = new VignetteParams();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteParams other)
    {
        offer_group = other.offer_group;
        enemy_group = other.enemy_group;
        reward = other.reward;
        rep_reward = other.rep_reward;
        rep_hit = other.rep_hit;
        offer_base = other.offer_base;
        difficulty = other.difficulty;
        zone = other.zone;
        position = other.position;
        player = other.player;
        system = other.system;
    }
}

public partial class VignetteTreePath : StdVector<bool>
{
    public new VignetteTreePath Clone()
    {
        VignetteTreePath copy = new VignetteTreePath();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteTreePath other)
    {
        base.CopyFrom(other);
    }
}

public abstract partial class VignetteGenerator
{
    public VignetteGenerator()
    {
        g_vignette_generator = this;
    }

    protected virtual void Destruct()
    {
        g_vignette_generator = null;
    }

    public void Delete() => Destruct();

    public abstract void load(INI_Reader ini);

    public abstract void reset();

    public abstract bool create(VignetteParams @params, RefPtr<EncounterDesc> desc, VignetteTreePath path);

    public static StdMap<float, int> money = new();
    public static StdMap<int, StdVector<float>> rank_difficulty = new(() => new StdVector<float>());
}

public partial class BonusLoot
{
    public BonusLoot()
    {
        archetype = 0;
        min_count = 0;
        max_count = 0;
        min_difficulty = 0.0f;
        max_difficulty = 0.0f;
    }

    public uint archetype;
    public int min_count;
    public int max_count;
    public float min_difficulty;
    public float max_difficulty;
}

public partial class SolarFormationEntry
{
    public SolarFormationEntry(bool required, in Transform xform, uint kind)
    {
        this.required = required;
        this.xform = xform;
        this.kind = kind;
    }

    public bool required;
    public Transform xform = Transform.Identity;
    public uint kind;
}

public partial class SolarFormation
{
    public SolarFormation()
    {
        type = -1;
    }

    public ID_String nickname = new();
    public int type;
    public StdVector<SolarFormationEntry> entries = new();
}

public static partial class Globals
{
    public static uint SMM_TRIGGER;
    public static uint MSG_ENCOUNTER_START;
    public static uint MSG_ENCOUNTER_STARTED;
    public static uint MSG_ENCOUNTER_DONE;
    public static uint MSG_ENCOUNTER_TIMER;
    public static uint MSG_UNKNOWN_1128;
    public static NamedValue[] g_comm_events =
    [
        new NamedValue { name = "NONE", value = 0 },
        new NamedValue { name = "IN_SPACE_IN_SYSTEM", value = COMM_IN_SPACE_IN_SYSTEM },
        new NamedValue { name = "IN_SPACE_NOT_IN_SYSTEM", value = COMM_IN_SPACE_NOT_IN_SYSTEM },
        new NamedValue { name = "LEFT_COMBAT_AREA", value = COMM_LEFT_COMBAT_AREA },
        new NamedValue { name = "REENTERED_COMBAT_AREA", value = COMM_REENTERED_COMBAT_AREA },
        new NamedValue { name = "GLOBAL_SUCCESS", value = COMM_GLOBAL_SUCCESS },
        new NamedValue { name = "GLOBAL_FAIL_COMBAT_RANGE", value = COMM_GLOBAL_FAIL_COMBAT_RANGE },
        new NamedValue { name = "GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT", value = COMM_GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT },
        new NamedValue { name = "GLOBAL_FAIL_OTHER", value = COMM_GLOBAL_FAIL_OTHER },
        new NamedValue { name = "PLAYER_IN_PRE_BATTLE_SPAWN_RANGE", value = COMM_PLAYER_IN_PRE_BATTLE_SPAWN_RANGE },
        new NamedValue { name = "SUCCESS_KILLED_ALL_GOING_TO_MAIN", value = COMM_SUCCESS_KILLED_ALL_GOING_TO_MAIN },
        new NamedValue { name = "SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN", value = COMM_SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN },
        new NamedValue { name = "PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE", value = COMM_PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE },
        new NamedValue { name = "PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE", value = COMM_PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE },
        new NamedValue { name = "FIRST_FRIENDLY_SPAWN", value = COMM_FIRST_FRIENDLY_SPAWN },
        new NamedValue { name = "FIRST_BIG_SHIP_SPAWN", value = COMM_FIRST_BIG_SHIP_SPAWN },
        new NamedValue { name = "FIRST_DEFENSIVE_SHIP_SPAWN", value = COMM_FIRST_DEFENSIVE_SHIP_SPAWN },
    ];
    public static NamedValue[] g_comm_receivers =
    [
        new NamedValue { name = "NONE", value = 0 },
        new NamedValue { name = "BASE", value = COMM_BASE },
        new NamedValue { name = "BIG_SOLAR", value = COMM_BIG_SOLAR },
        new NamedValue { name = "BIG_SHIP", value = COMM_BIG_SHIP },
        new NamedValue { name = "DEFENSIVE_SHIP", value = COMM_DEFENSIVE_SHIP },
        new NamedValue { name = "FRIENDLY_SHIP", value = COMM_FRIENDLY_SHIP },
        new NamedValue { name = "PLAYER", value = COMM_PLAYER },
        new NamedValue { name = "ALL_PLAYERS", value = COMM_ALL_PLAYERS },
        new NamedValue { name = "PLAYERS_IN_RANGE", value = COMM_PLAYERS_IN_RANGE },
        new NamedValue { name = "PLAYERS_OUT_OF_RANGE", value = COMM_PLAYERS_OUT_OF_RANGE },
        new NamedValue { name = "PLAYERS_IN_SYSTEM", value = COMM_PLAYERS_IN_SYSTEM },
        new NamedValue { name = "PLAYERS_OUT_OF_SYSTEM", value = COMM_PLAYERS_OUT_OF_SYSTEM },
    ];
    public static NamedValue[] g_text_params =
    [
        new NamedValue { name = "FSTRING_PARAM_NONE", value = 0 },
        new NamedValue { name = "OFFER_GROUP", value = 1 },
        new NamedValue { name = "HOSTILE_GROUP", value = 2 },
        new NamedValue { name = "BIG_SOLAR", value = 3 },
        new NamedValue { name = "OTHER_SOLAR", value = 4 },
        new NamedValue { name = "CRITICAL_LOOT", value = 5 },
        new NamedValue { name = "TARGET_FULL_NAME", value = 6 },
        new NamedValue { name = "REWARD_MONEY", value = 7 },
        new NamedValue { name = "FACTION_REWARD", value = 8 },
        new NamedValue { name = "FACTION_HIT", value = 9 },
        new NamedValue { name = "TIME_TO_RETURN_TO_BATTLE", value = 10 },
        new NamedValue { name = "MISSION_DIFFICULTY", value = 11 },
        new NamedValue { name = "OFFER_BASE", value = 12 },
        new NamedValue { name = "TARGET_ZONE", value = 13 },
        new NamedValue { name = "TARGET_SYSTEM", value = 14 },
    ];
    public static VignetteGenerator? g_vignette_generator;
}
