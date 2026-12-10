
namespace Liberty.Game.Content;
using static Liberty.Game.Content.NpcCreate_cpp;

public partial class NpcShipInfo
{
    public NpcShipInfo()
    {
        unknown78 = false;
        loadout = 0;
        position = new Vector(0.0f, 0.0f, 0.0f);
        state_graph = -1;
        voice = 0;
        despawn_time = NO_TIME;
        despawn_timer = NPC_IN_WING;
        unknown10C = 500.0f;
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
        unknown1C0 = info.unknown10C;
        loadout = info.loadout;
        despawn_timer = info.despawn_timer;
        unknown5A8 = info.unknown78;

        ((IRefCounted)info.rep.ptr).AddRef();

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

        foreach (StdPair<uint, uint> good in info.cargo)
        {
            Pub.SpaceObj.CargoDesc cargo = new();
            cargo.count = good.second;
            cargo.good = good.first;
            ship.cargo.append(cargo);
        }

        ship.costume = info.costume;
        ship.vibe = info.rep.ptr.get_rep();
        ship.voiceID = info.voice;
        ship.rank = (uint)info.level;
        labels.CopyFrom(info.labels);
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

        if (info.behavior.ptr != null)
        {
            if (info.behavior.ptr.type == MB_NONE)
            {
                behavior.free();
            }
            else
            {
                info.behavior.ptr.owner = this;

                bool start = true;
                if (info.spawn_object != 0)
                {
                    uint type = 0;
                    Pub.SpaceObj.GetType(info.spawn_object, ref type);
                    if ((type & OBJ_GATES) == 0)
                    {
                        start = false;
                    }
                }
                set_behavior(info.behavior.ptr, start);
            }
        }

        clear_flee();
    }

    protected override void Destruct()
    {
        ((IRefCounted)rep).Release();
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

    public void set_flee_object(uint @object, float distance, bool unknown)
    {
        flee_object = @object;
        flee_distance = distance;
        flee_mode = unknown ? 3 : 2;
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

    public override void directive_event(uint a, uint b)
    {
        base.directive_event(a, b);
        if (directives_done() && behavior.ptr != null)
        {
            behavior.ptr.directive_event(a, b);
        }
    }

    public void set_quiet(bool quiet)
    {
        this.quiet = quiet;
        if (quiet)
        {
            NpcShipEvents.instance.cancel(this);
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
        SendContentMessage(g_space_support_id, CONTENT_MSG_INSIGHTS, message);
    }

    public virtual void combat_drift_event()
    {
        ShipSystemMessage message = new();
        message.ship = id;
        message.system = get_system().get_id();
        SendContentMessage(g_space_support_id, CONTENT_MSG_COMBAT_DRIFT, message);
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
        message.ship = id;
        message.unknown04 = 0;
        message.target = 1;
        if (!directives.empty())
        {
            NpcDirective? directive = directives.front();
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

    public virtual int get_faction_list(global::System.Span<uint> list, int max)
    {
        return get_faction_list_Own(list, max);
    }

    private int get_faction_list_Own(global::System.Span<uint> list, int max)
    {
        FactionProps? props = FindFactionProps(rep.get_affiliation());
        if (props == null)
        {
            return 0;
        }
        int count = 0;
        for (VectorSet<ScanCargo>.Iterator entry = props.scan.cargo.begin(); entry != props.scan.cargo.end(); ++entry)
        {
            if (count >= max)
            {
                break;
            }
            list[count++] = entry.Value.archetype;
        }
        return count;
    }

    public virtual void follow_event(uint arg0, uint arg1, Pub.AI.ContentCallback.FollowStatusType arg2, float arg3)
    {
    }

    public virtual void tether_object_event(uint ship, uint @object, Pub.AI.ContentCallback.TetherStatusType status, in Vector position)
    {
        if (quiet || NpcShipEvents.instance.last_tether == status)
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
                NpcShipEvents.instance.delay(this, 1.0f);
                break;

            case 2:
                line = GetBehaviorLine(3, voice);
                NpcShipEvents.instance.delay(this, 1.0f);
                break;

            case 3:
                line = GetBehaviorLine(4, voice);
                NpcShipEvents.instance.set_report_line(this, (int)line);
                NpcShipEvents.instance.delay_tether(this, @object, status, in position);
                break;
        }

        if (!IsNullID(line))
        {
            sys.send_comm(id, @object, line, 0, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), 0.5f);
        }

        ShipTetherMessage message = new();
        message.ship = ship;
        message.@object = @object;
        message.unknown08 = 0;
        message.broken = false;
        SendContentMessage(get_controller(), CONTENT_MSG_SHIP_TETHER, message);
    }

    public virtual void lead_object_event(uint ship, uint @object, Pub.AI.ContentCallback.LeadProgressType status, float value, in Vector position)
    {
        SystemInfo? sys = get_system();
        if (!quiet && NpcShipEvents.instance.last_lead != status && sys != null)
        {
            uint line = 0;
            uint voice = 0;
            Pub.SpaceObj.GetVoiceID(id, ref voice);

            int queued = -1;
            switch ((int)status)
            {
                case 1:
                    line = GetBehaviorLine(5, voice);
                    NpcShipEvents.instance.delay(this, 1.0f);
                    break;

                case 2:
                    if ((int)NpcShipEvents.instance.last_lead != 7)
                    {
                        line = GetBehaviorLine(6, voice);
                        NpcShipEvents.instance.delay(this, 1.0f);
                    }
                    break;

                case 3:
                    queued = 7;
                    break;

                case 4:
                case 5:
                    NpcShipEvents.instance.delay(this, 1.0f);
                    break;

                case 6:
                    queued = 8;
                    break;

                case 7:
                    if ((int)NpcShipEvents.instance.last_lead != 2)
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
                NpcShipEvents.instance.set_report_line(this, (int)line);
                NpcShipEvents.instance.delay_lead(this, @object, status, value, in position);
            }

            if (!IsNullID(line))
            {
                sys.send_comm(id, @object, line, 0, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), 0.5f);
            }
        }

        ShipLeadMessage message = new();
        message.ship = ship;
        message.@object = @object;
        message.status = (int)status;
        message.distance = value;
        message.position = position;
        SendContentMessage(get_controller(), CONTENT_MSG_SHIP_LEAD, message);
    }

    public void destroy()
    {
        Pub.SpaceObj.Destroy(id, VANISH);
    }

    public void relocate(SystemInfo? sys, in Vector position, in Matrix3 orientation)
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

        Vector pos = new Vector(0.0f, 0.0f, 0.0f);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position))
        {
            pos = position;
        }
        Matrix3 orient = default;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in orientation))
        {
            orient = orientation;
        }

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
        if (behavior.ptr != null)
        {
            behavior.ptr.scan_state_change(scanning);
        }
    }

    public void set_behavior(MetaBehaviorInfo info, bool start)
    {
        if (behavior.ptr != null)
        {
            Pub.AI.DirectiveCancelOp cancel = new();
            submit_directive(cancel);
            behavior.free();
        }

        if (info.type != MB_NONE)
        {
            CreateMetaBehavior(info, behavior);
            if (start && directives.empty())
            {
                behavior.ptr.apply();
            }
        }
    }

    public void set_behavior(MetaBehavior? new_behavior, bool start, bool reset)
    {
        if (new_behavior != null)
        {
            behavior.Assign(new_behavior);
            behavior.ptr.set_owner(this);
            if (reset)
            {
                behavior.ptr.reset();
            }
            if (start && directives.empty())
            {
                behavior.ptr.apply();
            }
        }
        else
        {
            if (behavior.ptr != null)
            {
                Pub.AI.DirectiveCancelOp cancel = new();
                submit_directive(cancel);
            }
            behavior.free();
        }
    }

    public void update_behavior(uint @event, object? data)
    {
        if (behavior.ptr != null)
        {
            behavior.ptr.handle_event((int)@event, data);
            if (behavior.ptr.is_done())
            {
                behavior.free();
            }
        }
    }

    public int get_behavior_type()
    {
        if (behavior.ptr != null)
        {
            return behavior.ptr.get_type();
        }
        return MB_NONE;
    }

    public MetaBehavior? get_behavior()
    {
        return behavior.ptr;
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

    public virtual bool request_flee_destination(uint arg0, Pub.AI.ContentCallback.FleeReason reason, ref int type, ref Vector position, ref uint @object, ref float distance)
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
        else if (behavior.ptr != null)
        {
            int kind = type;
            result = behavior.ptr.get_destination(ref kind, ref position, ref @object, ref distance);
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

                using ComPtr<NpcGotoDirective> directive = new();
                ref NpcGotoDirective? slot = ref directive.Out();
                object? created = slot;
                CreateDirective(NPC_DIRECTIVE_GOTO_VEC, ref created);
                slot = (NpcGotoDirective?)created;
                directive.ptr.set_target(in target, distance, -1.0f, 0, false, false);
                current.Assign(directive.ptr);
            }
        }

        ShipObjectMessage message = new();
        message.ship = id;
        message.@object = (uint)reason;
        message.system = get_system().get_id();
        SendContentMessage(g_space_support_id, CONTENT_MSG_FLEE, message);
        return result;
    }
}

public partial class NpcDirectives
{
    public bool is_space_pop()
    {
        return controller == g_space_pop_controller;
    }
}

public static partial class Globals
{
    public static void ApplyNpcShipArch(NpcShipInfo info, NpcShipArch? arch, in ID_String pilot, in ID_String extra)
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
        info.members.insert(arch.npc_class.begin(), arch.npc_class.end());

        ID_String job = new();
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in extra))
        {
            job = extra;
        }

        if (!arch.pilot.IsEmpty())
        {
            info.pilot = arch.pilot;
            LoadPilot(in info.pilot, in job, info.personality);
        }

        info.level = arch.level;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in pilot) && !pilot.IsEmpty())
        {
            info.pilot = pilot;
            LoadPilot(in pilot, in job, info.personality);
        }
    }

    public static bool SetNpcShipArch(NpcShipInfo info, uint arch, in ID_String pilot, in ID_String extra)
    {
        NpcShipArch? record = FindNpcShipArch(arch, g_npc_ship_archs);
        ApplyNpcShipArch(info, record, in pilot, in extra);
        return record != null;
    }

    public static bool PickNpcLooks(uint faction, int gender, NpcShipInfo info)
    {
        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return false;
        }
        props.pick_costume(gender, ref info.costume);
        props.pick_voice(gender != 1 ? VOICE_FEMALE : VOICE_MALE, ref info.voice);
        return true;
    }
}

internal static partial class NpcCreate_cpp
{
    internal static readonly string[] BEHAVIOR_LINES = new string[12]
    {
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
    };

    internal static uint GetBehaviorLine(int line, uint voice)
    {
        string text = "";
        if (GetLineVariant(BEHAVIOR_LINES[line], "", voice, ref text) == 0)
        {
            return Pub.GetNicknameId(text);
        }
        return 0;
    }
}
