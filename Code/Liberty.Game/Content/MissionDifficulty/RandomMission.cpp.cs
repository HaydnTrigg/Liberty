
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Linq;
using static Liberty.Game.Content.RandomMission_cpp;

public partial class RandomMission
{
    public RandomMission(uint id, Pub.Controller.CreateParms? parms) : base(id)
    {
        StateMachineGroup.Construct(this, ContentModule.Current.g_message_router);
        info = new RefPtr<RandomMissionInfo>((RandomMissionInfo?)parms);
        players_left = 0;
        elapsed = 0.0f;
        failure_reason = 0;

        RandomMissionInfo? description = (RandomMissionInfo?)parms;

        mission_offer.CopyFrom(info.@object!.text);
        heartbeat = 1.0f;
        Pub.Controller.SetHeartbeatInterval(this.id, heartbeat);
        set_client(description!.player);

        foreach (MPlayer? player in player_list)
        {
            get_player(player!.client)!.send_temporary_objective();
        }

        Pub.Player.DisplayMissionMessage(description.player, new FmtStr(), MISSION_MESSAGE_START, true);
        Pub.Player.DisplayMissionMessage(description.player, mission_offer, MISSION_MESSAGE_HISTORY, true);
    }

    protected override void Destruct()
    {
        info.release();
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

    public virtual List<MPlayer?> get_players()
    {
        return player_list;
    }

    public virtual SortedDictionary<uint, MPlayer?> get_player_map()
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

    public virtual void update_players_left_objective(MissionPlayer? player, ref bool changed)
    {
        if (player_names.Count == 1)
        {
            return;
        }

        bool found = false;
        foreach (MissionObjective? objective in player!.objectives)
        {
            if (objective!.get_type() == 8)
            {
                NumberObjective number = (NumberObjective)objective;
                if (players_left > 0 && number.number != (uint)(players_left - 1))
                {
                    number.number = (uint)(players_left - 1);
                    number.objective.changes |= STATE_CHANGED;
                    number.update_text();
                    changed = true;
                }
                found = true;
                break;
            }
        }

        if (!found)
        {
            NumberObjective objective = (NumberObjective)player.objectives.create(8, this)!;
            objective.objective.State = STATE_PLAYERS_LEFT;
            objective.hidden = false;
            objective.ids = IDS_PLAYERS_LEFT;
            objective.number = (uint)(players_left - 1);
            objective.update_text();
            changed = true;
        }
    }

    public virtual void update_position_objective(MissionPlayer? player, ref bool changed)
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
                    return;
                }

                Vector position = record.get_position();
                if (!IsKnownPosition(position))
                {
                    return;
                }

                MissionObjective? objective = null;
                CreateObjective(2, this, ref objective);

                NavMarkerObjective marker = (NavMarkerObjective)objective!;
                marker.hidden = false;
                marker.ids = IDS_GO_TO_POSITION;
                marker.objective.State = STATE_GO_TO_POSITION;
                marker.marker.system = record.get_system_id();
                marker.marker.idsName = 0;
                marker.marker.pos = position;
                player.objectives.Insert(0, marker);
                changed = true;
            }
        }
        else if (front != null && front.ids == IDS_GO_TO_POSITION)
        {
            player.objectives.delete_front();
            changed = true;
        }
    }

    public virtual void update_route_objectives(MissionPlayer? player, ref bool changed)
    {
        uint target = (uint)get_mission_system();
        if (target == 0)
        {
            changed = false;
            return;
        }

        MPlayer? record = FindPlayer(player!.id);
        if (record == null)
        {
            return;
        }

        Vector position = record.get_position();
        if (!IsKnownPosition(position))
        {
            return;
        }

        SystemInfo? system = record.get_system();
        if (system == null || system.get_id() == target)
        {
            changed = false;
            return;
        }

        ObjectiveListEx objectives = player.objectives;

        if (record.has_ship() && record.ship!.in_trade_lane())
        {
            if (!player.in_trade_lane)
            {
                player.in_trade_lane = true;
                if (objectives.Count > 0)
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

            List<GuideWaypoint> route = new();
            PlanWaypoints(system, position, destination, route, 0.0f);
            changed = set_route_objectives(system, route, objectives, RandomIndex(IDS_ROUTE_FIRST_COUNT) + IDS_ROUTE_FIRST,
                IDS_ROUTE_LANE, IDS_ROUTE_POINT, jump, STATE_ROUTE_FIRST, STATE_ROUTE_LANE, STATE_ROUTE_POINT, false);
        }
    }

    public virtual int dec_players_left()
    {
        return --players_left;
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

        player_list.Clear();
        foreach (KeyValuePair<uint, MPlayer?> entry in player_map)
        {
            player_list.Add(FindPlayer(entry.Key));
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
        bool itFound = player_map.TryGetValue(client, out MPlayer? itValue);
        if (!itFound)
        {
            return;
        }

        MPlayer? player = itValue;

        if (system == info.@object!.system)
        {
            if (player!.has_ship())
            {
                player.set_flags(player.get_flags() | PlayerFlags.ClampAttitudes | PlayerFlags.NoTradeLaneAttacks);
            }
            return;
        }

        uint base_system = 0;
        Pub.GetSystem(ref base_system, info.@object.offer_base);
        if (player!.has_ship())
        {
            if (system == base_system)
            {
                player.set_flags(player.get_flags() | PlayerFlags.ClampAttitudes);
            }
            else
            {
                player.set_flags(player.get_flags() & ~(PlayerFlags.ClampAttitudes | PlayerFlags.NoTradeLaneAttacks));
            }
        }
    }

    public void player_leaves(uint client, int reason)
    {
        if (player_map.ContainsKey(client))
        {
            player_failed(client, reason);
        }
    }

    public virtual bool handle_event(SMEventData? @event, int state)
    {
        if (player_list.Count == 0 || state >= 0 || @event!.get_event_type() != SM_EVENT_USER)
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

                if (player_map.ContainsKey(client))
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
                            player!.set_flags(player.get_flags() & ~PlayerFlags.ClampAttitudes);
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
                group_left((uint)data!);
                break;

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data!;
                if (player_map.ContainsKey(destroyed.ownerPlayer) && dec_players_left() <= 0)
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
                if (player_map.ContainsKey(client))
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
        player_map.Clear();
        player_list.Clear();
        base.set_client(client);

        if (client == 0)
        {
            owner_client = 0;
            owner_player = null;
            return;
        }

        foreach (uint member in owner_player!.get_group_members())
        {
            MPlayer? player = FindPlayer(member);
            player_map.TryAdd(member, player);
            player_list.Add(player);

            string name = player!.get_name();
            if (!player_names.Contains(name))
            {
                if ((uint)player_names.Count < MAX_COUNTED_PLAYERS)
                {
                    ++players_left;
                }
                player_names.AddUnique(name);
            }
        }
    }

    public void group_left(uint client)
    {
        bool itFound = player_map.TryGetValue(client, out MPlayer? itValue);
        if (!itFound)
        {
            return;
        }

        if (itValue!.get_group_members().Count > 1)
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
            player!.set_flags(PlayerFlags.None);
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
            owner.end_mission(MISSION_FAILED, true);
        }
    }

    public virtual void player_failed(uint client, int reason)
    {
        float amount = GetEmpathyEvent(info.@object!.offer_group, reason == RESULT_ABORTED ? EMPATHY_ABORTION : EMPATHY_FAILURE);
        change_player_rep_once(client, info.@object.offer_group, amount, false, true);
        remove_player_id(client);

        player_map.Remove(client);
        player_list.Clear();
        foreach (KeyValuePair<uint, MPlayer?> entry in player_map)
        {
            player_list.Add(entry.Value);
        }

        base.set_client(player_map.Count == 0 ? 0 : player_map.Keys.First());

        MPlayer? player = FindPlayer(client);
        if (player == null)
        {
            return;
        }
        player.set_flags(PlayerFlags.None);

        switch (reason)
        {
            case RESULT_ABORTED:
                player.end_mission(MISSION_ABORTED, false);
                break;

            case RESULT_LEFT_GAME:
                break;

            default:
                player.end_mission(MISSION_FAILED, false);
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
        if (player_map.ContainsKey(client) || player_list.Count == 0 || !player_list[0]!.is_group_member(client))
        {
            return;
        }

        MPlayer? player = FindPlayer(client);
        player_map.Add(client, player);
        player_list.Add(player);

        string name = player!.get_name();
        if (!player_names.Contains(name))
        {
            if ((uint)player_names.Count < MAX_COUNTED_PLAYERS)
            {
                ++players_left;
            }
            player_names.AddUnique(name);
        }

        player.set_mission(id, 0, false, 0);

        get_player(player.get_client())!.send_temporary_objective();
        Pub.Player.DisplayMissionMessage(player.get_client(), new FmtStr(), MISSION_MESSAGE_START, false);
        Pub.Player.DisplayMissionMessage(player.get_client(), mission_offer, MISSION_MESSAGE_HISTORY, false);
    }

    public virtual void change_player_rep_once(uint client, uint faction, float amount, bool always, bool empathy)
    {
        if (!always && has_rep_change(client, faction))
        {
            return;
        }

        rep_changes.Add((GetPlayerName(client), (int)faction));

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
        foreach (KeyValuePair<uint, MPlayer?> entry in player_map)
        {
            change_player_rep_once(entry.Key, faction, amount, false, empathy);
        }
    }

    public virtual void change_all_players_rep(uint faction, float amount)
    {
        foreach (KeyValuePair<uint, MPlayer?> entry in player_map)
        {
            change_player_rep(entry.Key, faction, amount);
        }
    }

    public bool has_rep_change(uint client, uint faction)
    {
        return rep_changes.Contains((GetPlayerName(client), (int)faction));
    }
}

internal static partial class RandomMission_cpp
{
    internal const float MUSIC_CROSSFADE = 0.25f;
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
    internal const Pub.Player.ObjectiveChanges STATE_CHANGED = Pub.Player.ObjectiveChanges.Queued | Pub.Player.ObjectiveChanges.QueueAgain;
    internal const uint STATE_GO_TO_POSITION = 0x10;
    internal const int STATE_ROUTE_FIRST = 90;
    internal const int STATE_ROUTE_LANE = 9;
    internal const int STATE_ROUTE_POINT = 26;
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
        tryptich.crossFadeDuration = MUSIC_CROSSFADE;
        tryptich.playOnce = true;
        return tryptich;
    }
}
