
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Player_cpp;

public partial class MPlayer
{
    public MPlayer(uint client) : base(client)
    {
        this.client = client;
        ship = null;
        location = 0;
        system = null;
        @base = null;
        ship_destroyed = false;
        can_dock = true;
        can_tl = true;
        flags = 0;
        flags_timer = NO_TIME;
        mission = 0;
        story_state = 0;
        next_offer = 1;
        maneuver = 0;
        maneuver_target = 0;

        Pub.Player.GetRep(client, ref rep);
    }

    public virtual int Release()
    {
        return --RefCounted_state.refCount;
    }

    public uint get_flags()
    {
        return flags;
    }

    public void set_flags(uint flags)
    {
        this.flags = flags;
    }

    public void set_flags_timer(float time)
    {
        flags_timer = time;
    }

    public void set_ship(PlayerShip? ship)
    {
        this.ship?.Delete();
        this.ship = ship;
    }

    public uint get_ship_id()
    {
        return ship != null ? ship.id : 0;
    }

    public uint get_system_id()
    {
        return system != null ? system.get_id() : 0;
    }

    public SystemInfo? get_system()
    {
        return system;
    }

    public void set_system(uint system)
    {
        this.system = GetSystemInfo(system);
        if (ship != null)
        {
            ship.set_system(this.system);
        }
        if (!IsNullID(system))
        {
            stats.visit_system(system);
        }
    }

    public BaseInfo? get_base()
    {
        return @base;
    }

    public uint get_base_id()
    {
        return @base != null ? @base.@base : 0;
    }

    public void set_base(uint @base)
    {
        this.@base = FindBaseInfo(@base);
        if (!IsNullID(@base))
        {
            stats.visit_base(@base);
        }
    }

    public uint get_location()
    {
        return location;
    }

    public void set_location(uint location)
    {
        this.location = location;
    }

    public Vector get_position()
    {
        Vector position = new(0.0f, 0.0f, 0.0f);
        if (ship != null)
        {
            position = ship.get_position();
        }
        else
        {
            Pub.GF.GetBasePosition(get_system_id(), get_base_id(), ref position);
        }
        return position;
    }

    public void set_mission_state(int state, bool advance)
    {
        if (advance && IsRankState(state))
        {
            int rank = 0;
            Pub.Player.GetRank(client, ref rank);
            Pub.Player.SetRank(client, ++rank);
        }
        story_state = state;
    }

    public void set_dock(bool can_dock, StdVector<uint>? exceptions)
    {
        this.can_dock = can_dock;
        dock_exceptions.clear();
        if (exceptions != null && !exceptions.empty())
        {
            dock_exceptions.CopyFrom(exceptions);
        }
    }

    public bool may_dock(uint target)
    {
        bool excepted = Std.find(dock_exceptions.begin(), dock_exceptions.end(), target) != dock_exceptions.end();
        return can_dock != excepted;
    }

    public void set_trade_lanes(bool can_tl, StdVector<StdPair<uint, uint>>? exceptions)
    {
        this.can_tl = can_tl;
        tl_exceptions.clear();
        if (exceptions != null && !exceptions.empty())
        {
            tl_exceptions.CopyFrom(exceptions);
        }
    }

    public int check_trade_lane(uint ring, uint next)
    {
        int result = can_tl ? 0 : 1;
        if (system == null || tl_exceptions.empty())
        {
            return result;
        }

        StdVector<TradeLaneRing> lane = new();
        system.get_trade_lane(ring, lane);
        foreach (TradeLaneRing it in lane)
        {
            foreach (ref StdPair<uint, uint> exception in tl_exceptions)
            {
                if (it.ring == exception.first && ring == exception.first)
                {
                    if (IsBetweenRings(lane, exception.first, exception.second, next))
                    {
                        result = can_tl ? 1 : 0;
                    }
                    else
                    {
                        result = 2;
                    }
                }
            }
        }
        return result;
    }

    public void adjust_cash(int amount)
    {
        Pub.Player.AdjustCash(client, amount);
    }

    public void reward_group(int amount)
    {
        Pub.Player.RewardGroup(client, amount);
    }

    public float get_worth()
    {
        int cash = 0;
        Pub.Player.InspectCash(client, ref cash);
        float assets = 0.0f;
        Pub.Player.GetAssetValue(client, ref assets);
        return cash + assets;
    }

    public uint get_group_size()
    {
        uint size = 1;
        Pub.Player.GetGroupSize(client, ref size);
        return size;
    }

    public string get_name()
    {
        string name = "";
        Pub.Player.GetName(client, ref name);
        return name;
    }

    public bool is_group_member(uint client)
    {
        if (this.client == client)
        {
            return true;
        }

        bool member = false;
        Pub.Player.IsGroupMember(this.client, client, ref member);
        return member;
    }

    public void get_group_members(StdVector<uint> members)
    {
        members.CopyFrom(GetGroupMembers(client));
    }

    public uint get_mission()
    {
        return mission;
    }

    public uint get_group_mission()
    {
        if (mission != 0)
        {
            return mission;
        }

        foreach (uint member in GetGroupMembers(client))
        {
            MPlayer? player = FindPlayer(member);
            if (player != null && player.mission != 0)
            {
                return player.mission;
            }
        }
        return 0;
    }

    public void start_mission(uint mission, uint @base, in ID_String npc, bool flag, uint save_strid)
    {
        if (@base != 0 && !npc.IsEmpty())
        {
            StdVector<VisitedNpc>.Iterator meeting = find_meeting(@base, npc.get_id());
            if (meeting != vnpcs.end())
            {
                meeting.Value.state = MISSION_RUNNING;
            }
        }

        foreach (uint member in GetGroupMembers(client))
        {
            MPlayer? player = FindPlayer(member);
            if (player != null)
            {
                player.set_mission(mission, client, flag, save_strid);
            }
        }
    }

    public void end_mission(uint mission, int result, bool group)
    {
        foreach (VisitedNpc npc in vnpcs)
        {
            if (npc.state == MISSION_RUNNING)
            {
                npc.state = result;
            }
        }

        if (!group)
        {
            set_mission(0, 0, false, 0);
            return;
        }

        foreach (uint member in GetGroupMembers(client))
        {
            MPlayer? player = FindPlayer(member);
            if (player != null)
            {
                player.set_mission(0, 0, false, 0);
            }
        }
    }

    public void set_mission(uint id, uint owner, bool flag, uint save_strid)
    {
        mission = id;

        ControllerArgs args = new();
        args.id = mission;
        args.client = client;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_MISSION_STARTED, args);
        Pub.Player.SetMsnID(client, mission, owner != 0 ? owner : client, flag, save_strid);
    }

    public int get_maneuver()
    {
        return maneuver;
    }

    public void set_maneuver(int value)
    {
        maneuver = value;
    }

    public int get_maneuver_target()
    {
        return maneuver_target;
    }

    public void set_maneuver_target(int value)
    {
        maneuver_target = value;
    }

    public int next_offer_id()
    {
        return next_offer++;
    }

    public int get_meeting_count(uint @base, uint npc)
    {
        StdVector<VisitedNpc>.Iterator it = find_meeting(@base, npc);
        return it != vnpcs.end() ? it.Value.count : 0;
    }

    public bool get_vnpc_state(uint @base, in ID_String npc, ref int state)
    {
        foreach (VisitedNpc it in vnpcs)
        {
            if (it.first == @base && it.second == npc.get_id())
            {
                state = it.state;
                return true;
            }
        }
        return false;
    }

    public void meet(uint @base, ID_String npc)
    {
        if (npc.get_id() == 0)
        {
            return;
        }

        StdVector<VisitedNpc>.Iterator it = find_meeting(@base, npc.get_id());
        if (it == vnpcs.end() || it.Value.count == 0)
        {
            vnpcs.push_back(new VisitedNpc(@base, npc.get_id(), 1, 0));
            return;
        }

        if (it.Value.state != MISSION_RUNNING)
        {
            it.Value.state = 0;
        }
        it.Value.count++;
    }

    public uint get_known(uint id)
    {
        foreach (ref StdPair<uint, uint> it in known)
        {
            if (it.first == id)
            {
                return it.second;
            }
        }
        return 0;
    }

    public void learn(uint knowledge)
    {
        foreach (ref StdPair<uint, uint> it in known)
        {
            if (it.first == knowledge)
            {
                it.second++;
                return;
            }
        }
        known.push_back(new StdPair<uint, uint>(knowledge, 1));
    }

    public void save(CFile? file)
    {
        VectorSet<uint> gates = new();
        GetLockedGates(client, gates);

        CFile.fprintf(file!, "[%s]\n", "mPlayer");
        foreach (uint gate in gates)
        {
            CFile.fprintf(file!, "%s = %u\n", "locked_gate", gate);
        }

        foreach (VisitedNpc npc in vnpcs)
        {
            string base_name = "";
            Pub.GetBaseNickname(ref base_name, 64u, npc.first);

            ID_String nickname = new();
            nickname.id = npc.second;
            CFile.fprintf(file!, "%s = %u, %u, %u, %u ; %s, %s\n", "vnpc", npc.first, nickname.get_id(), npc.count, npc.state,
                base_name, nickname.get_string());
        }

        foreach (ref StdPair<uint, uint> rumor in known)
        {
            CFile.fprintf(file!, "%s = %u, %u\n", "rumor", rumor.first, rumor.second);
        }

        CFile.fprintf(file!, "%s = %d\n", "can_dock", can_dock ? 1 : 0);
        foreach (uint dock in dock_exceptions)
        {
            CFile.fprintf(file!, "%s = %u\n", "dock_exception", dock);
        }

        CFile.fprintf(file!, "%s = %d\n", "can_tl", can_tl ? 1 : 0);
        foreach (ref StdPair<uint, uint> lane in tl_exceptions)
        {
            CFile.fprintf(file!, "%s = %u, %u\n", "tlr_exception", lane.first, lane.second);
        }

        stats.save(file);
    }

    public void load(INI_Reader ini)
    {
        vnpcs.clear();
        known.clear();

        INI_Reader.State state = new();
        ini.get_state(state);
        while (ini.read_header())
        {
            if (ini.is_header("mPlayer"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("locked_gate"))
                    {
                        LockGate(client, (uint)ini.get_value_int(0));
                    }
                    else if (ini.is_value("vnpc"))
                    {
                        int npc_state = ini.get_value_int(3);
                        int npc_count = ini.get_value_int(2);
                        uint npc = (uint)ini.get_value_int(1);
                        uint npc_base = (uint)ini.get_value_int(0);
                        vnpcs.push_back(new VisitedNpc(npc_base, npc, npc_count, npc_state));
                    }
                    else if (ini.is_value("can_dock"))
                    {
                        can_dock = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("dock_exception"))
                    {
                        dock_exceptions.push_back((uint)ini.get_value_int(0));
                    }
                    else if (ini.is_value("can_tl"))
                    {
                        can_tl = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("tlr_exception"))
                    {
                        uint last = (uint)ini.get_value_int(1);
                        uint first = (uint)ini.get_value_int(0);
                        tl_exceptions.push_back(new StdPair<uint, uint>(first, last));
                    }
                    else if (ini.is_value("rumor"))
                    {
                        uint value = (uint)ini.get_value_int(1);
                        uint id = (uint)ini.get_value_int(0);
                        known.push_back(new StdPair<uint, uint>(id, value));
                    }
                    else
                    {
                        stats.read_value(ini);
                    }
                }
            }
            else if (ini.is_header("RandomMission") && ini.read_value())
            {
                load_mission(ini);
            }
        }

        update_rank();
        ini.set_state(state);
    }

    public void load_mission(INI_Reader ini)
    {
        do
        {
            if (!ini.is_value("type"))
            {
                continue;
            }

            string name = Text.Fit(ini.get_value_string(0), 60 - 1);

            MissionCreateInfo info = new();
            CreateMissionCreator(name, info);
            Pub.Controller.CreateParms? parms = null;
            if (info.mission!.load(ini, ref parms, client))
            {
                mission = Pub.Controller.Create("content.dll", name, parms, Pub.Controller.PRIORITY.PRIORITY_ABOVE_NORMAL);

                ControllerArgs args = new();
                args.id = mission;
                args.client = client;
                SendContentMessage(ALL_OBJECTS, CONTENT_MSG_MISSION_STARTED, args);
                Pub.Player.SetMsnID(client, mission, client, false, 0);
            }
            ((IRefCounted)info.mission).Release();
        }
        while (ini.read_value());
    }
}

internal static partial class Player_cpp
{
    internal static bool IsRankState(int state)
    {
        switch (state)
        {
            case 3:
            case 5:
            case 7:
            case 9:
            case 10:
            case 12:
            case 13:
            case 15:
            case 16:
            case 18:
            case 19:
            case 22:
            case 24:
            case 25:
            case 27:
            case 28:
            case 31:
            case STORY_STATE_END:
                return true;
            default:
                return false;
        }
    }

    internal static StdVector<uint> GetGroupMembers(uint client)
    {
        StdVector<uint> members = new();
        Pub.Player.GetGroupMembers(client, members);
        return members;
    }

    internal static bool IsBetweenRings(StdVector<TradeLaneRing> lane, uint first, uint last, uint ring)
    {
        if (ring == first || ring == last)
        {
            return true;
        }

        bool inside = false;
        foreach (TradeLaneRing it in lane)
        {
            if (it.ring == first || it.ring == last)
            {
                inside = !inside;
            }
            if (it.ring == ring && inside)
            {
                return true;
            }
        }
        return false;
    }
}
