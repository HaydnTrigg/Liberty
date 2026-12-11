
namespace Liberty.Game.Content;
using System.Collections.Immutable;
using static Liberty.Game.Content.NpcCreate_cpp;

public partial class NpcShipInfo
{
    public NpcShipInfo()
    {
        loadout = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
        state_graph = -1;
        voice = 0;
        despawn_time = NO_TIME;
        despawn_timer = NPC_IN_WING;
        dock_index = -1;
        spawn_object = 0;
        creation_type = 2;
        level = 0;

        orientation = Matrix3.Identity;
    }
}

public partial class NpcShip
{
    public NpcShip(NpcShipInfo? info) : base(info)
    {
        hailed_by = null;
        hail_time = -1.0;
        quiet = false;
        creation_type = info.creation_type;
        report_countdown = 5;
        despawn_time = info.despawn_time;
        despawn_timer = info.despawn_timer;

        ((RefCounted)info.rep.@object).AddRef();

        Pub.SpaceObj.ShipInfo ship = new();
        ship.loadout = info.loadout;
        ship.archID = ship_arch;
        ship.hitPts = info.hit_points;
        ship.system = info.system.get_id();
        ship.position = info.position;
        ship.orientation = info.orientation;
        ship.angularVelocity = ship.velocity = new Vector(0.0f, 0.0f, 0.0f);
        ship.controller = controller;
        ship.@base = info.@base != null ? info.@base.@base : 0;

        foreach (GoodCount good in info.cargo)
        {
            Pub.SpaceObj.CargoDesc cargo = new();
            cargo.count = good.count;
            cargo.good = good.id;
            ship.cargo.append(cargo);
        }

        ship.costume = info.costume;
        ship.vibe = info.rep.@object.get_rep();
        ship.voiceID = info.voice;
        ship.rank = (uint)info.level;
        labels.Clear();
        labels.AddRange(info.labels);
        creation_type = info.creation_type;
        Pub.SpaceObj.Create(ref id, ship);

        personality.CopyFrom(info.personality);
        personality.job.wanted_good_count = get_faction_list_Own(personality.job.wanted_goods, 16);

        Pub.AI.SetPersonalityParams @params = new();
        @params.personalityValid = true;
        @params.personality.CopyFrom(personality);

        int state_graph = info.state_graph;
        if (state_graph == -1)
        {
            state_graph = Pub.StateGraph.get_state_graph("NOTHING", (Pub.StateGraph.Type)0);
        }
        @params.stateGraph = state_graph;
        @params.contentCallback = this;
        @params.directiveCallback = this;
        Pub.AI.SubmitState(id, @params);

        set_priority((Pub.AI.DirectivePriority)0);
        set_directives(info.directives, (Pub.AI.DirectivePriority)0);

        if (info.behavior != null)
        {
            if (info.behavior.type == MB_NONE)
            {
                behavior.release();
            }
            else
            {
                info.behavior.owner = this;

                bool start = true;
                if (info.spawn_object != 0)
                {
                    ObjectType type = OBJ_NONE;
                    Pub.SpaceObj.GetType(info.spawn_object, ref type);
                    if ((type & OBJ_GATES) == 0)
                    {
                        start = false;
                    }
                }
                set_behavior(info.behavior, start);
            }
        }

        clear_flee();
    }

    protected override void Destruct()
    {
        ((RefCounted)rep).Release();
        behavior.Dispose();
        base.Destruct();
    }

    public int get_rank()
    {
        float rank = 0.0f;
        Pub.Reputation.GetRank(rep.get_rep(), ref rank);
        return FloatToInt(rank);
    }

    public virtual Pub.AI.Personality? get_personality()
    {
        return personality;
    }

    public void set_flee_position(in Vector position, float distance)
    {
        flee_mode = 1;
        flee_position = position;
        flee_distance = distance;
    }

    public void set_flee_object(uint @object, float distance, bool dock)
    {
        flee_object = @object;
        flee_distance = distance;
        flee_mode = dock ? 3 : 2;
    }

    public void set_hailed_by(MPlayer? player)
    {
        hail_time = Globals.GetGameTime();
        hailed_by = player;
    }

    public void clear_flee()
    {
        flee_mode = 0;
        flee_position = new Vector(0.0f, 0.0f, 0.0f);
        flee_object = 0;
        flee_distance = 0.0f;
    }

    public NpcRep? get_ship_rep()
    {
        return (NpcRep?)rep;
    }

    public override void directive_event()
    {
        base.directive_event();
        if (directives_done() && behavior.@object != null)
        {
            behavior.@object.directive_event();
        }
    }

    public void set_quiet(bool quiet)
    {
        this.quiet = quiet;
        if (quiet)
        {
            ContentModule.Current.npc_ship_events.cancel(this);
        }
    }

    public bool is_quiet()
    {
        return quiet;
    }

    public virtual void ship_in_sights_event(uint @object)
    {
        ShipObjectMessage message = new();
        message.ship = id;
        message.@object = @object;
        message.system = get_system().get_id();
        SendContentMessage(ContentModule.Current.g_space_support_id, CONTENT_MSG_INSIGHTS, message);
    }

    public virtual void combat_drift_event()
    {
        ShipSystemMessage message = new();
        message.ship = id;
        message.system = get_system().get_id();
        SendContentMessage(ContentModule.Current.g_space_support_id, CONTENT_MSG_COMBAT_DRIFT, message);
    }

    public virtual void combat_state_notification(Pub.AI.ContentCallback.CSNType type, uint sender, uint receiver)
    {
        CombatStateMessage message = new();
        message.type = type;
        message.sender = sender;
        message.receiver = receiver;
        message.system = get_system().get_id();

        in_combat = type == (Pub.AI.ContentCallback.CSNType)0;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_COMBAT_STATE, message);
    }

    public void report_target()
    {
        if (--report_countdown > 0)
        {
            return;
        }

        ShipTargetMessage message = new();
        message.target = 1;
        if (directives.Count != 0)
        {
            NpcDirective? directive = directives[0];
            switch (directive.get_type())
            {
                case NPC_DIRECTIVE_GOTO_SHIP:
                case NPC_DIRECTIVE_GOTO_SPLINE:
                case NPC_DIRECTIVE_GOTO_VEC:
                    message.target = (uint)((NpcGotoDirective)directive).target;
                    break;

                case NPC_DIRECTIVE_FOLLOW:
                    message.target = (uint)((NpcFollowObjectDirective)directive).report;
                    break;

                case NPC_DIRECTIVE_GUIDE:
                    message.target = (uint)((NpcGuideDirective)directive).report;
                    break;

                case NPC_DIRECTIVE_GUIDE_SHIP:
                    message.target = (uint)((NpcGuideShipDirective)directive).report;
                    break;
            }
        }
        SendContentMessage(get_controller(), CONTENT_MSG_SHIP_TARGET, message);
    }

    private int get_faction_list_Own(global::System.Span<uint> list, int max)
    {
        FactionProps? props = FindFactionProps(rep.get_affiliation());
        if (props == null)
        {
            return 0;
        }
        int count = 0;
        foreach (ScanCargo entry in props.scan.cargo)
        {
            if (count >= max)
            {
                break;
            }
            list[count++] = entry.archetype;
        }
        return count;
    }

    public virtual void tether_object_event(uint ship, uint @object, Pub.AI.ContentCallback.TetherStatusType status, in Vector position)
    {
        if (quiet || ContentModule.Current.npc_ship_events.last_tether == status)
        {
            return;
        }
        SystemInfo? sys = get_system();
        if (sys == null)
        {
            return;
        }

        uint line = 0;
        uint voice = 0;
        Pub.SpaceObj.GetVoiceID(id, ref voice);
        switch ((int)status)
        {
            case 1:
                line = GetBehaviorLine(2, voice);
                ContentModule.Current.npc_ship_events.delay(this, 1.0f);
                break;

            case 2:
                line = GetBehaviorLine(3, voice);
                ContentModule.Current.npc_ship_events.delay(this, 1.0f);
                break;

            case 3:
                line = GetBehaviorLine(4, voice);
                ContentModule.Current.npc_ship_events.set_report_line(this, (int)line);
                ContentModule.Current.npc_ship_events.delay_tether(this, @object, status, in position);
                break;
        }

        if (!IsNullID(line))
        {
            sys.send_comm(id, @object, line, 0, 0, null, 0.5f);
        }

        ShipTetherMessage message = new();
        message.ship = ship;
        message.@object = @object;
        SendContentMessage(get_controller(), CONTENT_MSG_SHIP_TETHER, message);
    }

    public virtual void lead_object_event(uint @object, Pub.AI.ContentCallback.LeadProgressType status, float distance, in Vector position)
    {
        SystemInfo? sys = get_system();
        if (!quiet && ContentModule.Current.npc_ship_events.last_lead != status && sys != null)
        {
            uint line = 0;
            uint voice = 0;
            Pub.SpaceObj.GetVoiceID(id, ref voice);

            int queued = -1;
            switch ((int)status)
            {
                case 1:
                    line = GetBehaviorLine(5, voice);
                    ContentModule.Current.npc_ship_events.delay(this, 1.0f);
                    break;

                case 2:
                    if ((int)ContentModule.Current.npc_ship_events.last_lead != 7)
                    {
                        line = GetBehaviorLine(6, voice);
                        ContentModule.Current.npc_ship_events.delay(this, 1.0f);
                    }
                    break;

                case 3:
                    queued = 7;
                    break;

                case 4:
                case 5:
                    ContentModule.Current.npc_ship_events.delay(this, 1.0f);
                    break;

                case 6:
                    queued = 8;
                    break;

                case 7:
                    if ((int)ContentModule.Current.npc_ship_events.last_lead != 2)
                    {
                        queued = 9;
                    }
                    break;

                case 8:
                    queued = 10;
                    break;
            }

            if (queued != -1)
            {
                line = GetBehaviorLine(queued, voice);
                ContentModule.Current.npc_ship_events.set_report_line(this, (int)line);
                ContentModule.Current.npc_ship_events.delay_lead(this, @object, status, distance, in position);
            }

            if (!IsNullID(line))
            {
                sys.send_comm(id, @object, line, 0, 0, null, 0.5f);
            }
        }
    }

    public void destroy()
    {
        Pub.SpaceObj.Destroy(id, VANISH);
    }

    public void relocate(SystemInfo? sys, Vector? position, Matrix3? orientation)
    {
        if (system != null)
        {
            system.remove_ship(id, false);
        }

        uint system_id = 0;
        if (sys != null)
        {
            system_id = sys.get_id();
        }
        else if (system != null)
        {
            ShipSystemMessage message = new();
            message.ship = id;
            message.system = system.get_id();
            SendContentMessage(get_controller(), CONTENT_MSG_NPC_SYSTEM_EXIT, message);
        }

        Vector pos = position ?? new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orient = orientation ?? default;

        RelocateShip(id, system_id, in pos, in orient);
        if (sys != null)
        {
            sys.add_ship(this);
        }
        else
        {
            system = null;
        }
    }

    public virtual void scan_state_change(bool scanning)
    {
        if (behavior.@object != null)
        {
            behavior.@object.scan_state_change(scanning);
        }
    }

    public void set_behavior(MetaBehaviorInfo info, bool start)
    {
        if (behavior.@object != null)
        {
            Pub.AI.DirectiveCancelOp cancel = new();
            submit_directive(cancel);
            behavior.release();
        }

        if (info.type != MB_NONE)
        {
            CreateMetaBehavior(info, behavior);
            if (start && directives.Count == 0)
            {
                behavior.@object.apply();
            }
        }
    }

    public void set_behavior(MetaBehavior? new_behavior, bool start, bool reset)
    {
        if (new_behavior != null)
        {
            behavior.CopyFrom(new_behavior);
            behavior.@object.set_owner(this);
            if (reset)
            {
                behavior.@object.reset();
            }
            if (start && directives.Count == 0)
            {
                behavior.@object.apply();
            }
        }
        else
        {
            if (behavior.@object != null)
            {
                Pub.AI.DirectiveCancelOp cancel = new();
                submit_directive(cancel);
            }
            behavior.release();
        }
    }

    public void update_behavior(uint @event, object? data)
    {
        if (behavior.@object != null)
        {
            behavior.@object.handle_event((int)@event, data);
            if (behavior.@object.is_done())
            {
                behavior.release();
            }
        }
    }

    public int get_behavior_type()
    {
        if (behavior.@object != null)
        {
            return behavior.@object.get_type();
        }
        return MB_NONE;
    }

    public MetaBehavior? get_behavior()
    {
        return behavior.@object;
    }

    public virtual Pub.AI.ContentCallback.CreationType get_creation_type()
    {
        switch (creation_type)
        {
            case 0:
                return (Pub.AI.ContentCallback.CreationType)2;
            case 1:
                return (Pub.AI.ContentCallback.CreationType)1;
            case 2:
                return (Pub.AI.ContentCallback.CreationType)0;
            default:
                return (Pub.AI.ContentCallback.CreationType)3;
        }
    }

    public virtual bool request_flee_destination(Pub.AI.ContentCallback.FleeReason reason, ref int type, ref Vector position, ref uint @object, ref float distance)
    {
        bool result = false;

        if (flee_mode != 0)
        {
            switch (flee_mode)
            {
                case 1:
                    type = 3;
                    position = flee_position;
                    distance = flee_distance;
                    result = true;
                    break;

                case 2:
                    type = 1;
                    @object = flee_object;
                    distance = flee_distance;
                    result = true;
                    break;

                case 3:
                    type = 2;
                    @object = flee_object;
                    distance = flee_distance;
                    result = true;
                    break;
            }
        }
        else if (behavior.@object != null)
        {
            int kind = type;
            result = behavior.@object.get_destination(ref kind, ref position, ref @object, ref distance);
            type = kind;
            if (result)
            {
                Vector target = new Vector(0.0f, 0.0f, 0.0f);
                switch (kind)
                {
                    case 1:
                    case 2:
                    {
                        Matrix3 orientation = default;
                        Pub.SpaceObj.GetLocation(@object, ref target, ref orientation);
                        break;
                    }

                    case 3:
                        target = position;
                        break;
                }

                NpcGotoDirective? directive = (NpcGotoDirective?)CreateDirective(NPC_DIRECTIVE_GOTO_VEC);
                directive.set_target(in target, distance, -1.0f, 0, false, false);
                current = directive;
            }
        }

        ShipObjectMessage message = new();
        message.ship = id;
        message.@object = (uint)reason;
        message.system = get_system().get_id();
        SendContentMessage(ContentModule.Current.g_space_support_id, CONTENT_MSG_FLEE, message);
        return result;
    }
}

public partial class NpcDirectives
{
    public bool is_space_pop()
    {
        return controller == ContentModule.Current.g_space_pop_controller;
    }
}

public static partial class Globals
{
    public static void ApplyNpcShipArch(NpcShipInfo info, NpcShipArch? arch, ID_String? pilot, ID_String? job_block)
    {
        if (arch == null)
        {
            return;
        }

        info.loadout = arch.loadout;
        info.ship_arch = arch.ship_arch;
        GetShipClasses(info.ship_arch, info.members);
        if (info.nickname.Length == 0)
        {
            info.nickname = arch.nickname.get_string();
        }
        info.state_graph = arch.state_graph;
        info.members.AddUnique(arch.npc_class);

        ID_String job = job_block ?? new();

        if (!arch.pilot.IsEmpty())
        {
            info.pilot = arch.pilot;
            LoadPilot(in info.pilot, in job, info.personality);
        }

        info.level = arch.level;
        if (pilot is ID_String given && !given.IsEmpty())
        {
            info.pilot = given;
            LoadPilot(in given, in job, info.personality);
        }
    }

    public static bool SetNpcShipArch(NpcShipInfo info, uint arch)
    {
        NpcShipArch? record = FindNpcShipArch(arch, ContentModule.Current.g_npc_ship_archs);
        ApplyNpcShipArch(info, record, null, null);
        return record != null;
    }

    public static void PickNpcLooks(uint faction, int gender, NpcShipInfo info)
    {
        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return;
        }
        props.pick_costume(gender, ref info.costume);
        props.pick_voice(gender != 1 ? VoiceFlags.Female : VoiceFlags.Male, ref info.voice);
    }
}

internal static partial class NpcCreate_cpp
{
    internal static readonly ImmutableArray<string> BEHAVIOR_LINES =
    [
        "bc_enter_dist_follow",
        "bc_exit_dist_follow",
        "bc_enter_near_teth",
        "bc_enter_far_teth",
        "bc_exit_far_teth",
        "bc_goto_pos",
        "bc_goto_flat",
        "bc_goto_neg",
        "bc_follow_pos_app_off",
        "bc_follow_flat",
        "bc_follow_neg",
        "bc_giving_up",
    ];

    internal static uint GetBehaviorLine(int line, uint voice)
    {
        if (GetLineVariant(BEHAVIOR_LINES[line], "", voice, out string text))
        {
            return Pub.GetNicknameId(text);
        }
        return 0;
    }
}
