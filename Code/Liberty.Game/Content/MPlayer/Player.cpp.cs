
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using static System.FormattableString;
using static Liberty.Game.Content.Player_cpp;

public partial class MPlayer
{
    public MPlayer(uint client)
    {
        this.client = client;
        ship = null;
        location = 0;
        system = null;
        @base = null;
        can_dock = true;
        can_tl = true;
        flags = PlayerFlags.None;
        flags_timer = NO_TIME;
        mission = 0;
        story_state = 0;
        next_offer = 1;
        maneuver = 0;
        maneuver_target = 0;

        Pub.Player.GetRep(client, ref rep);
    }

    public virtual void Release()
    {
        --refCount;
    }

    public PlayerFlags get_flags()
    {
        return flags;
    }

    public void set_flags(PlayerFlags flags)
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

    public void set_dock(bool can_dock, List<uint>? exceptions)
    {
        this.can_dock = can_dock;
        dock_exceptions.Clear();
        foreach (uint exception in exceptions ?? [])
        {
            dock_exceptions.Add(exception);
        }
    }

    public bool may_dock(uint target)
    {
        bool excepted = dock_exceptions.Contains(target);
        return can_dock != excepted;
    }

    public void set_trade_lanes(bool can_tl, List<TradeLaneException>? exceptions)
    {
        this.can_tl = can_tl;
        tl_exceptions.Clear();
        if (exceptions != null && exceptions.Count != 0)
        {
            tl_exceptions.AddRange(exceptions);
        }
    }

    public int check_trade_lane(uint ring, uint next)
    {
        int result = can_tl ? 0 : 1;
        if (system == null || tl_exceptions.Count == 0)
        {
            return result;
        }

        List<TradeLaneRing> lane = new();
        system.get_trade_lane(ring, lane);
        foreach (TradeLaneRing it in lane)
        {
            foreach (TradeLaneException exception in tl_exceptions)
            {
                if (it.ring == exception.first_ring && ring == exception.first_ring)
                {
                    if (IsBetweenRings(lane, exception.first_ring, exception.last_ring, next))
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

    public List<uint> get_group_members()
    {
        return GetGroupMembers(client);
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

    public void start_mission(uint mission, uint @base, in ID_String npc, bool announce_save, uint save_strid)
    {
        if (@base != 0 && !npc.IsEmpty())
        {
            VisitedNpc? meeting = find_meeting(@base, npc.get_id());
            if (meeting != null)
            {
                meeting.state = MISSION_RUNNING;
            }
        }

        foreach (uint member in GetGroupMembers(client))
        {
            MPlayer? player = FindPlayer(member);
            if (player != null)
            {
                player.set_mission(mission, client, announce_save, save_strid);
            }
        }
    }

    public void end_mission(int result, bool group)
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

    public void set_mission(uint id, uint owner, bool announce_save, uint save_strid)
    {
        mission = id;

        ControllerArgs args = new();
        args.id = mission;
        args.client = client;
        SendContentMessage(ALL_OBJECTS, CONTENT_MSG_MISSION_STARTED, args);
        Pub.Player.SetMsnID(client, mission, owner != 0 ? owner : client, announce_save, save_strid);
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
        VisitedNpc? meeting = find_meeting(@base, npc);
        return meeting != null ? meeting.count : 0;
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

        VisitedNpc? meeting = find_meeting(@base, npc.get_id());
        if (meeting == null || meeting.count == 0)
        {
            vnpcs.Add(new VisitedNpc(@base, npc.get_id(), 1, 0));
            return;
        }

        if (meeting.state != MISSION_RUNNING)
        {
            meeting.state = 0;
        }
        meeting.count++;
    }

    public uint get_known(uint id)
    {
        foreach (PlayerKnowledge it in known)
        {
            if (it.id == id)
            {
                return it.count;
            }
        }
        return 0;
    }

    public void learn(uint knowledge)
    {
        foreach (ref PlayerKnowledge it in CollectionsMarshal.AsSpan(known))
        {
            if (it.id == knowledge)
            {
                it.count++;
                return;
            }
        }
        known.Add(new PlayerKnowledge(knowledge, 1));
    }

    public void save(TextWriter? file)
    {
        VectorSet<uint> gates = new();
        GetLockedGates(client, gates);

        file!.WriteLine("[mPlayer]");
        foreach (uint gate in gates)
        {
            file!.WriteLine(Invariant($"locked_gate = {gate}"));
        }

        foreach (VisitedNpc npc in vnpcs)
        {
            string base_name = "";
            Pub.GetBaseNickname(ref base_name, 64u, npc.first);

            ID_String nickname = new();
            nickname.id = npc.second;
            file!.WriteLine(Invariant($"vnpc = {npc.first}, {nickname.get_id()}, {(uint)npc.count}, {(uint)npc.state} ; {base_name}, {nickname.get_string()}"));
        }

        foreach (PlayerKnowledge rumor in known)
        {
            file!.WriteLine(Invariant($"rumor = {rumor.id}, {rumor.count}"));
        }

        file!.WriteLine(Invariant($"can_dock = {(can_dock ? 1 : 0)}"));
        foreach (uint dock in dock_exceptions)
        {
            file!.WriteLine(Invariant($"dock_exception = {dock}"));
        }

        file!.WriteLine(Invariant($"can_tl = {(can_tl ? 1 : 0)}"));
        foreach (TradeLaneException lane in tl_exceptions)
        {
            file!.WriteLine(Invariant($"tlr_exception = {lane.first_ring}, {lane.last_ring}"));
        }

        stats.save(file);
    }

    public void load(INI_Reader ini)
    {
        vnpcs.Clear();
        known.Clear();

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
                        vnpcs.Add(new VisitedNpc(npc_base, npc, npc_count, npc_state));
                    }
                    else if (ini.is_value("can_dock"))
                    {
                        can_dock = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("dock_exception"))
                    {
                        dock_exceptions.Add((uint)ini.get_value_int(0));
                    }
                    else if (ini.is_value("can_tl"))
                    {
                        can_tl = ini.get_value_bool(0);
                    }
                    else if (ini.is_value("tlr_exception"))
                    {
                        uint last = (uint)ini.get_value_int(1);
                        uint first = (uint)ini.get_value_int(0);
                        tl_exceptions.Add(new TradeLaneException(first, last));
                    }
                    else if (ini.is_value("rumor"))
                    {
                        uint value = (uint)ini.get_value_int(1);
                        uint id = (uint)ini.get_value_int(0);
                        known.Add(new PlayerKnowledge(id, value));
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

            string name = CutText(ini.get_value_string(0), MaxMissionNameLength);

            MissionCreateInfo info = new();
            CreateMissionCreator(info);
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
            ((RefCounted)info.mission).Release();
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

    internal static List<uint> GetGroupMembers(uint client)
    {
        List<uint> members = new();
        Pub.Player.GetGroupMembers(client, members);
        return members;
    }

    internal static bool IsBetweenRings(List<TradeLaneRing> lane, uint first, uint last, uint ring)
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
