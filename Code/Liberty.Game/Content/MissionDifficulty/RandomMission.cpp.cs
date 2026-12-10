
namespace Liberty.Game.Content;
using static Liberty.Game.Content.RandomMission_cpp;

public partial class RandomMission
{
    public RandomMission(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        StateMachineGroup.Construct(this, g_message_router);
        info = new RefPtr<RandomMissionInfo>((RandomMissionInfo?)parms);
        players_left = 0;
        elapsed = 0.0f;
        unknown238 = 0;
        failure_reason = 0;

        RandomMissionInfo? description = (RandomMissionInfo?)parms;

        mission_offer.CopyFrom(info.@object!.text);
        heartbeat = 1.0f;
        Pub.Controller.SetHeartbeatInterval(this.id, heartbeat);
        set_client(description!.player);
        ++s_random_missions;

        foreach (MPlayer? player in player_list)
        {
            get_player(player!.client)!.send_temporary_objective();
        }

        Pub.Player.DisplayMissionMessage(description.player, new FmtStr(), MISSION_MESSAGE_START, true);
        Pub.Player.DisplayMissionMessage(description.player, mission_offer, MISSION_MESSAGE_HISTORY, true);
    }

    protected override void Destruct()
    {
        --s_random_missions;
        info.Delete();
        StateMachineGroup.Destruct(this);
        base.Destruct();
    }

    public override MissionPlayer? get_player(uint id)
    {
        MissionPlayer? player = base.get_player(id);
        if (player != null && player.is_resending())
        {
            player.set_resending(false);
        }
        return player;
    }

    public override void on_message(int message, object? data)
    {
        SMControllerEvent @event = new(message, data);
        process(@event);
    }

    public virtual StdVector<MPlayer?> get_players()
    {
        return player_list;
    }

    public virtual StdMap<uint, MPlayer?> get_player_map()
    {
        return player_map;
    }

    public virtual void refresh_objectives()
    {
        foreach (MPlayer? player in player_list)
        {
            refresh_player_objectives(player!.client);
        }
    }

    public virtual void refresh_player_objectives(uint client)
    {
        MissionPlayer? player = get_player(client);
        if (player == null)
        {
            return;
        }

        bool route = false;
        bool position = false;
        bool left = false;

        update_route_objectives(player, ref route);
        update_position_objective(player, ref position);
        if (!Pub.SinglePlayer())
        {
            update_players_left_objective(player, ref left);
        }

        if (position || route || left)
        {
            player.send_objectives();
        }
    }

    public virtual bool update_players_left_objective(MissionPlayer? player, ref bool changed)
    {
        if (player_names.size() == 1)
        {
            return changed;
        }

        StdList<MissionObjective?>.Iterator it;
        for (it = player!.objectives.begin(); it != player.objectives.end(); ++it)
        {
            if (it.Value!.get_type() == 8)
            {
                NumberObjective objective = (NumberObjective)it.Value;
                if (players_left > 0 && objective.number != (uint)(players_left - 1))
                {
                    objective.number = (uint)(players_left - 1);
                    objective.objective.unknown00 |= STATE_CHANGED;
                    objective.update_text();
                    changed = true;
                }
                break;
            }
        }

        if (it == player.objectives.end())
        {
            NumberObjective objective = (NumberObjective)player.objectives.create(8, this)!;
            objective.objective.unknown00 = STATE_PLAYERS_LEFT;
            objective.hidden = false;
            objective.ids = IDS_PLAYERS_LEFT;
            objective.number = (uint)(players_left - 1);
            objective.update_text();
            changed = true;
        }

        return changed;
    }

    public virtual bool update_position_objective(MissionPlayer? player, ref bool changed)
    {
        changed = false;

        MissionObjective? front = player!.objectives.front();

        if (player.record!.ship == null)
        {
            if (front == null || front.ids != IDS_GO_TO_POSITION)
            {
                MPlayer? record = FindPlayer(player.id);
                if (record == null)
                {
                    return false;
                }

                Vector position = record.get_position();
                if (!IsKnownPosition(position))
                {
                    return false;
                }

                MissionObjective? objective = null;
                CreateObjective(2, this, ref objective);

                NavMarkerObjective marker = (NavMarkerObjective)objective!;
                marker.hidden = false;
                marker.ids = IDS_GO_TO_POSITION;
                marker.objective.unknown00 = STATE_GO_TO_POSITION;
                marker.marker.system = record.get_system_id();
                marker.marker.idsName = 0;
                marker.marker.pos = position;
                player.objectives.push_front(marker);
                changed = true;
            }
        }
        else if (front != null && front.ids == IDS_GO_TO_POSITION)
        {
            player.objectives.delete_front();
            changed = true;
        }

        return changed;
    }

    public virtual bool update_route_objectives(MissionPlayer? player, ref bool changed)
    {
        uint target = (uint)get_mission_system();
        if (target == 0)
        {
            changed = false;
            return false;
        }

        MPlayer? record = FindPlayer(player!.id);
        if (record == null)
        {
            return false;
        }

        Vector position = record.get_position();
        if (!IsKnownPosition(position))
        {
            return false;
        }

        SystemInfo? system = record.get_system();
        if (system == null || system.get_id() == target)
        {
            changed = false;
            return false;
        }

        ObjectiveListEx objectives = player.objectives;

        if (record.has_ship() && record.ship!.in_trade_lane())
        {
            if (!player.in_trade_lane)
            {
                player.in_trade_lane = true;
                if (!objectives.empty())
                {
                    MissionObjective? first = objectives.front();
                    if (first!.get_type() == 5 &&
                        (record.get_position() - ((ObjectObjective)first).marker.pos).MagnitudeSquared() < WAYPOINT_REACHED_SQUARED)
                    {
                        objectives.delete_front();
                        changed = true;
                    }
                }
            }
        }
        else
        {
            player.in_trade_lane = false;

            uint jump = GetNextJump(system.get_id(), target, get_jump_pref());
            Vector destination = default;
            GetJumpPosition(system.get_id(), jump, ref destination);

            StdList<GuideWaypoint> route = new(() => new GuideWaypoint());
            PlanWaypoints(system, position, destination, route, MAX_ROUTE_LEGS, 0.0f, true);
            changed = set_route_objectives(system, route, objectives, RandomIndex(IDS_ROUTE_FIRST_COUNT) + IDS_ROUTE_FIRST,
                IDS_ROUTE_LANE, IDS_ROUTE_POINT, jump, STATE_ROUTE_FIRST, STATE_ROUTE_LANE, STATE_ROUTE_POINT, null);
        }

        return changed;
    }

    public virtual int dec_players_left()
    {
        return --players_left;
    }

    public virtual int inc_players_left()
    {
        return ++players_left;
    }

    public virtual int get_players_left()
    {
        return players_left;
    }

    public void add_player(uint client)
    {
        MPlayer? player = FindPlayer(client);

        if (owner_client == client)
        {
            owner_player = player;
        }

        player!.set_mission(id, player.client, false, 0);
        player_map[client] = player;

        player_list.clear();
        foreach (ref StdPair<uint, MPlayer?> entry in player_map)
        {
            player_list.push_back(FindPlayer(entry.first));
        }

        MissionPlayer? record = find_player(client);
        if (record != null)
        {
            record.record = player;
            remove_player(record);
        }
    }

    public void update_location(uint client, uint system)
    {
        StdMap<uint, MPlayer?>.Iterator it = player_map.find(client);
        if (it == player_map.end())
        {
            return;
        }

        MPlayer? player = it.Value.second;

        if (system == info.@object!.system)
        {
            if (player!.has_ship())
            {
                player.set_flags(player.get_flags() | 0xC);
            }
            return;
        }

        uint base_system = 0;
        Pub.GetSystem(ref base_system, info.@object.offer_base);
        if (player!.has_ship())
        {
            if (system == base_system)
            {
                player.set_flags(player.get_flags() | 4);
            }
            else
            {
                player.set_flags(player.get_flags() & ~0xCu);
            }
        }
    }

    public void player_leaves(uint client, int reason)
    {
        if (player_map.find(client) != player_map.end())
        {
            player_failed(client, reason);
        }
    }

    public virtual bool handle_event(SMEventData? @event, int state)
    {
        if (player_list.empty() || state >= 0 || @event!.get_event_type() != SM_EVENT_USER)
        {
            return false;
        }

        SMControllerEvent controller = (SMControllerEvent)@event;
        object? data = controller.data;

        switch (controller.@event)
        {
            case (int)CONTROLLER_MSG_SYSTEM_ENTER:
            {
                SystemEnterMessage enter = (SystemEnterMessage)data!;
                if (elapsed <= info.@object!.time_limit)
                {
                    update_location(enter.client, enter.system);
                }
                return true;
            }

            case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
            {
                PlayerLaunchedMessage launched = (PlayerLaunchedMessage)data!;
                uint client = launched.client;

                if (player_map.find(client) != player_map.end())
                {
                    get_player(client)!.clear_objectives();
                    refresh_player_objectives(client);
                }

                if (elapsed <= info.@object!.time_limit)
                {
                    update_location(client, launched.system);
                }
                return true;
            }

            case (int)CONTROLLER_MSG_HEARTBEAT:
                if ((!Pub.SinglePlayer() || owner_player!.ship != null) && elapsed != -1.0f)
                {
                    if (elapsed >= info.@object!.time_limit)
                    {
                        elapsed = -1.0f;
                        foreach (MPlayer? player in player_list)
                        {
                            player!.set_flags(player.get_flags() & ~4u);
                        }
                    }
                    else
                    {
                        elapsed += (float)data!;
                    }
                }
                base.on_message(controller.@event, data);
                break;

            case (int)CONTROLLER_MSG_ABORT_MISSION:
                group_left(((ControllerArgPair)data!).arg1);
                break;

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;
                if (player_map.find(destroyed.ownerPlayer) != player_map.end() && dec_players_left() <= 0)
                {
                    mission_failed(Pub.SinglePlayer() ? RESULT_SHIP_DESTROYED_SP : RESULT_SHIP_DESTROYED_MP);
                }
                break;
            }

            case CONTENT_MSG_NEW_LEADER:
                break;

            case (int)CONTROLLER_MSG_CHARACTER_LOADED:
            {
                uint client = ((ContentLoadData)data!).client;
                if (player_map.find(client) != player_map.end())
                {
                    add_player(client);
                }
                break;
            }

            case (int)CONTROLLER_MSG_GROUP_MEMBER_ADDED:
                join((uint)data!);
                break;

            case (int)CONTROLLER_MSG_LOGOUT:
                player_leaves((uint)data!, RESULT_LEFT_GAME);
                base.on_message(controller.@event, data);
                break;

            case (int)CONTROLLER_MSG_GROUP_MEMBER_REMOVED:
                player_leaves((uint)data!, RESULT_ABORTED);
                base.on_message(controller.@event, data);
                break;

            default:
                base.on_message(controller.@event, data);
                break;
        }

        return true;
    }

    public override void set_client(uint client)
    {
        player_map.clear();
        player_list.clear();
        base.set_client(client);

        if (client == 0)
        {
            owner_client = 0;
            owner_player = null;
            return;
        }

        StdVector<uint> members = new();
        owner_player!.get_group_members(members);
        foreach (uint member in members)
        {
            MPlayer? player = FindPlayer(member);
            player_map.insert(new StdPair<uint, MPlayer?>(member, player));
            player_list.push_back(player);

            string name = player!.get_name();
            if (!player_names.contains(name))
            {
                if ((uint)player_names.size() < MAX_COUNTED_PLAYERS)
                {
                    ++players_left;
                }
                player_names.insert(name);
            }
        }
    }

    public void group_left(uint client)
    {
        StdMap<uint, MPlayer?>.Iterator it = player_map.find(client);
        if (it == player_map.end())
        {
            return;
        }

        StdVector<uint> members = new();
        it.Value.second!.get_group_members(members);
        if (members.size() > 1)
        {
            Pub.Player.RemoveFromGroup(client);
        }
        else
        {
            mission_failed(RESULT_ABORTED);
        }
    }

    public virtual void mission_failed(int result)
    {
        Pub.Audio.Tryptich music = EndMusic("music_failure");

        foreach (MPlayer? player in player_list)
        {
            player!.set_flags(0);
            if (result == RESULT_ABORTED)
            {
                player.add_rm_aborted(mission_type);
            }
            else
            {
                player.add_rm_failed(mission_type);
            }
            if (player.ship != null)
            {
                Pub.Audio.SetMusic(player.client, music);
            }
        }

        float amount = GetEmpathyEvent(info.@object!.offer_group, result == RESULT_ABORTED ? EMPATHY_ABORTION : EMPATHY_FAILURE);
        change_all_players_rep_once(info.@object.offer_group, amount, result != RESULT_ABORTED);

        clear_objectives();
        end_mission();

        MPlayer? owner = FindPlayer(owner_client);
        if (owner != null && owner.get_mission() == id)
        {
            owner.end_mission(id, MISSION_FAILED, true);
        }
    }

    public virtual void player_failed(uint client, int reason)
    {
        float amount = GetEmpathyEvent(info.@object!.offer_group, reason == RESULT_ABORTED ? EMPATHY_ABORTION : EMPATHY_FAILURE);
        change_player_rep_once(client, info.@object.offer_group, amount, false, true);
        remove_player_id(client);

        player_map.erase(player_map.find(client));
        player_list.clear();
        foreach (ref StdPair<uint, MPlayer?> entry in player_map)
        {
            player_list.push_back(entry.second);
        }

        base.set_client(player_map.empty() ? 0 : player_map.begin().Value.first);

        MPlayer? player = FindPlayer(client);
        if (player == null)
        {
            return;
        }
        player.set_flags(0);

        switch (reason)
        {
            case RESULT_ABORTED:
                player.add_rm_aborted(mission_type);
                player.end_mission(id, MISSION_ABORTED, false);
                break;

            case RESULT_LEFT_GAME:
                break;

            default:
                player.add_rm_failed(mission_type);
                player.end_mission(id, MISSION_FAILED, false);
                break;
        }
    }

    public override void succeed()
    {
        Pub.Audio.Tryptich music = EndMusic("music_victory");

        foreach (MPlayer? player in player_list)
        {
            player!.add_rm_completed(mission_type);
            if (player.ship != null)
            {
                Pub.Audio.SetMusic(player.client, music);
            }
        }

        change_all_players_rep(info.@object!.offer_group, GetEmpathyEvent(info.@object.offer_group, EMPATHY_SUCCESS));
        base.succeed();
    }

    public void join(uint client)
    {
        if (player_map.find(client) != player_map.end() || player_list.empty() || !player_list.front()!.is_group_member(client))
        {
            return;
        }

        MPlayer? player = player_map.insert(new StdPair<uint, MPlayer?>(client, FindPlayer(client))).first.Value.second;
        player_list.push_back(player);

        string name = player!.get_name();
        if (!player_names.contains(name))
        {
            if ((uint)player_names.size() < MAX_COUNTED_PLAYERS)
            {
                ++players_left;
            }
            player_names.insert(name);
        }

        player.set_mission(id, 0, false, 0);

        get_player(player.get_client())!.send_temporary_objective();
        Pub.Player.DisplayMissionMessage(player.get_client(), new FmtStr(), MISSION_MESSAGE_START, false);
        Pub.Player.DisplayMissionMessage(player.get_client(), mission_offer, MISSION_MESSAGE_HISTORY, false);
    }

    public override void end_mission()
    {
        base.end_mission();
    }

    public virtual void change_player_rep_once(uint client, uint faction, float amount, bool always, bool empathy)
    {
        if (!always && has_rep_change(client, faction))
        {
            return;
        }

        rep_changes.insert(new StdPair<string, int>(GetPlayerName(client), (int)faction));

        int rep = 0;
        Pub.Player.GetRep(client, ref rep);
        ApplyBribe(rep, amount, faction, empathy);
    }

    public virtual void change_player_rep(uint client, uint faction, float amount)
    {
        int rep = 0;
        Pub.Player.GetRep(client, ref rep);
        ApplyBribe(rep, amount, faction, true);
    }

    public virtual void change_all_players_rep_once(uint faction, float amount, bool empathy)
    {
        foreach (ref StdPair<uint, MPlayer?> entry in player_map)
        {
            change_player_rep_once(entry.first, faction, amount, false, empathy);
        }
    }

    public virtual void change_all_players_rep(uint faction, float amount)
    {
        foreach (ref StdPair<uint, MPlayer?> entry in player_map)
        {
            change_player_rep(entry.first, faction, amount);
        }
    }

    public bool has_rep_change(uint client, uint faction)
    {
        var range = rep_changes.equal_range(GetPlayerName(client));
        for (var it = range.first; it != range.second; ++it)
        {
            if ((uint)it.Value.second == faction)
            {
                return true;
            }
        }
        return false;
    }
}

internal static partial class RandomMission_cpp
{
    internal const float MUSIC_FADE = 0.25f;
    internal const uint MAX_COUNTED_PLAYERS = 8;
    internal const int RESULT_ABORTED = 1;
    internal const int RESULT_SHIP_DESTROYED_SP = 2;
    internal const int RESULT_SHIP_DESTROYED_MP = 3;
    internal const int RESULT_LEFT_GAME = 14;
    internal const uint IDS_PLAYERS_LEFT = 13082;
    internal const uint IDS_GO_TO_POSITION = 13081;
    internal const int IDS_ROUTE_FIRST = 13070;
    internal const int IDS_ROUTE_FIRST_COUNT = 5;
    internal const int IDS_ROUTE_LANE = 1;
    internal const int IDS_ROUTE_POINT = 13080;
    internal const uint STATE_PLAYERS_LEFT = 0x58;
    internal const uint STATE_CHANGED = 0x50;
    internal const uint STATE_GO_TO_POSITION = 0x10;
    internal const int STATE_ROUTE_FIRST = 90;
    internal const int STATE_ROUTE_LANE = 9;
    internal const int STATE_ROUTE_POINT = 26;
    internal const int MAX_ROUTE_LEGS = 25;
    internal const float WAYPOINT_REACHED_SQUARED = 1000000.0f;

    internal static bool IsKnownPosition(in Vector position)
    {
        return !position.Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f);
    }

    internal static string GetPlayerName(uint client)
    {
        string name = "";
        Pub.Player.GetName(client, ref name);
        return name;
    }

    internal static Pub.Audio.Tryptich EndMusic(string? music)
    {
        Pub.Audio.Tryptich tryptich = new();
        tryptich.overrideMusic = Pub.GetNicknameId(music);
        tryptich.crossFadeDuration = MUSIC_FADE;
        tryptich.playOnce = true;
        return tryptich;
    }

    internal static int s_random_missions = 0;
}
