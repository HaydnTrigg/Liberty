
namespace Liberty.Game.Content;
using static Liberty.Game.Content.GameSupport_cpp;

public partial class GameSupport
{
    public GameSupport(uint id)
    {
        controller = id;
        Pub.Controller.SetHeartbeatInterval(controller, 1.0f);

        new TimerMessageRouter();
        LoadContentData();
    }

    protected override void Destruct()
    {
        ClearContentData();
        ((TimerMessageRouter?)g_message_router)?.Delete();
        base.Destruct();
    }

    public override void handle_message(int message, object? data)
    {
        switch (message)
        {
            case (int)CONTROLLER_MSG_HEARTBEAT:
            {
                float time = (float)data!;
                s_game_time += time;
                foreach (ref StdPair<uint, MPlayer?> player in g_players)
                {
                    player.second!.add_time(time);
                }
                break;
            }

            case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            {
                MPlayer? player = FindPlayerByShip(((ObjectDestroyedMessage)data!).@object);
                if (player != null)
                {
                    player.set_ship(null);
                    player.ship_destroyed = true;
                }
                break;
            }

            case (int)CONTROLLER_MSG_TRADELANE_LEAVE:
                LeaveTradeLane((TradelaneMessage)data!);
                break;

            case (int)CONTROLLER_MSG_TRADELANE_ENTER:
                EnterTradeLane((TradelaneMessage)data!);
                break;

            case (int)CONTROLLER_MSG_SHIP_JUMPED:
            {
                ShipJumpedMessage jumped = (ShipJumpedMessage)data!;
                MPlayer? player = FindPlayerByShip(jumped.ship);
                if (player != null)
                {
                    player.ship!.set_target(jumped.gate);
                }
                break;
            }

            case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
                CreatePlayerShip(((PlayerLaunchedMessage)data!).client);
                break;

            case (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
                FindPlayer(((ShipDestroyedMessage)data!).client)!.set_ship(null);
                break;

            case (int)CONTROLLER_MSG_SYSTEM_ENTER:
            {
                SystemEnterMessage enter = (SystemEnterMessage)data!;
                FindPlayer(enter.client)!.set_system(enter.system);
                break;
            }

            case (int)CONTROLLER_MSG_SYSTEM_EXIT:
                FindPlayer(((SystemExitMessage)data!).client)!.set_system(0);
                break;

            case (int)CONTROLLER_MSG_BASE_ENTER:
            {
                ControllerArgs args = (ControllerArgs)data!;
                FindPlayer(args.client)!.set_base(args.id);

                BaseInfo? @base = FindBaseInfo(args.id);
                if (@base != null)
                {
                    @base.load(null);
                    @base.add_client(args.client);
                }
                break;
            }

            case (int)CONTROLLER_MSG_BASE_EXIT:
            {
                ControllerArgs args = (ControllerArgs)data!;
                BaseInfo? @base = FindBaseInfo(args.id);
                MPlayer? player = FindPlayer(args.client);
                if (player != null)
                {
                    if (@base != null)
                    {
                        @base.remove_client(args.client);
                    }
                    player.set_base(0);
                }
                break;
            }

            case (int)CONTROLLER_MSG_BEST_PATH:
            {
                BestPathMessage request = (BestPathMessage)data!;
                if (request.fromSystem == request.toSystem)
                {
                    SendSystemPath(request);
                }
                else
                {
                    SendGatePath(request);
                }
                break;
            }

            case (int)CONTROLLER_MSG_PLAYER_STATS:
            {
                uint client = (uint)data!;
                MPlayer? player = FindPlayer(client);
                if (player != null)
                {
                    SendPlayerStats(client, player);
                }
                break;
            }

            case (int)CONTROLLER_MSG_LOCATION_EXIT:
                FindPlayer(((ControllerArgs)data!).client)!.set_location(0);
                break;

            case (int)CONTROLLER_MSG_LOCATION_ENTER:
            {
                ControllerArgs args = (ControllerArgs)data!;
                FindPlayer(args.client)!.set_location(args.id);
                break;
            }

            case (int)CONTROLLER_MSG_PLAYER_CHANGED:
                FindPlayer((uint)data!)!.update_rank();
                break;

            case (int)CONTROLLER_MSG_WRITE_SAVE:
            {
                ContentSaveData save = (ContentSaveData)data!;
                FindPlayer(save.client)!.save(save.file);
                break;
            }

            case (int)CONTROLLER_MSG_CHARACTER_LOADED:
                load_player((ContentLoadData)data!);
                break;

            case (int)CONTROLLER_MSG_LOGOUT:
                RemovePlayer((uint)data!);
                break;

            case (int)CONTROLLER_MSG_LOAD_GAME:
            {
                INI_Reader ini = (INI_Reader)data!;
                LoadBaseInfos(ini);
                ini.reset();
                LoadLockedGates(ini);
                ini.reset();
                LoadSystemData(ini);
                ini.reset();
                InitSystemPaths();
                break;
            }

            case (int)CONTROLLER_MSG_SAVE_GAME:
            {
                CFile? file = (CFile?)data;
                SaveBaseInfos(file);
                SaveLockedGates(file);
                SaveSystemData(file);
                break;
            }
        }
    }

    private void load_player(ContentLoadData? message)
    {
        RemovePlayer(message!.client);

        MPlayer player = new MPlayer(message.client);
        g_players[message.client] = player;
        message.ini!.reset();
        player.load(message.ini);
    }
}

public static partial class Globals
{
    public static uint NextSerialNumber()
    {
        return ++s_serial_number;
    }

    public static double GetGameTime()
    {
        return s_game_time;
    }

    public static double GetTimeDifference(double a, double b)
    {
        if (a == -1.0 || b == -1.0)
        {
            return -1.0;
        }
        return global::System.Math.Abs(a - b);
    }
}

internal static partial class GameSupport_cpp
{
    internal static double s_game_time = 0.0;
    internal static uint s_serial_number = 0;

    internal const int MAX_PATH_POINTS = 99;
    internal const int MAX_WAYPOINTS = 25;
    internal const float PLAYER_PATH_RADIUS = 500.0f;
    internal const float PATH_RADIUS = 1.0f;

    internal static void SendSystemPath(BestPathMessage? request)
    {
        BestPath answer = new();
        answer.id = request!.id;
        SystemInfo? system = GetSystemInfo(request.fromSystem);
        if (system == null)
        {
            answer.failed = true;
            Pub.Player.ReturnBestPath(request.client, answer);
            return;
        }
        system.load(false);

        StdList<GuideWaypoint> path = new();
        bool found = FindPlayerPath(request.client, system, request.from, request.to, path, MAX_WAYPOINTS,
            PLAYER_PATH_RADIUS, true);

        answer.failed = !found;
        Vector last = new Vector(0.0f, 0.0f, 0.0f);
        foreach (GuideWaypoint waypoint in path)
        {
            if (last != waypoint.start && (!answer.waypoints.empty() || waypoint.start_ring != 0))
            {
                answer.waypoints.push_back(new BestPathWaypoint { position = waypoint.start, @object = waypoint.start_ring, system = request.fromSystem });
            }
            answer.waypoints.push_back(new BestPathWaypoint { position = waypoint.end, @object = waypoint.end_ring, system = request.fromSystem });
            last = waypoint.end;
        }
        Pub.Player.ReturnBestPath(request.client, answer);
        system.unload();
    }

    internal static void SendGatePath(BestPathMessage? request)
    {
        BestPath answer = new();
        answer.id = request!.id;
        StdList<uint> systems = GetSystemPath(request.fromSystem, request.toSystem, (int)CONNECTION_JUMP_GATE);
        VectorSet<uint> locked = new();
        GetLockedGates(request.client, locked);

        if (systems.size() < 2)
        {
            answer.failed = true;
            Pub.Player.ReturnBestPath(request.client, answer);
            return;
        }

        bool failed = false;
        StdList<uint>.Iterator next = systems.begin();
        ++next;
        uint current = request.fromSystem;
        uint previous = current;
        do
        {
            uint next_system;
            if (next != systems.end())
            {
                next_system = next.Value;
                next++;
            }
            else
            {
                next_system = request.toSystem;
            }

            SystemInfo? system = GetSystemInfo(current);
            if (system == null)
            {
                failed = true;
                break;
            }
            system.load(false);

            Vector from = new Vector(0.0f, 0.0f, 0.0f);
            if (current == request.fromSystem)
            {
                from = request.from;
            }
            else
            {
                uint entry = GetNextJump(current, previous, (int)CONNECTION_JUMP_GATE);
                GetJumpPosition(current, entry, ref from);
                if (locked.contains(entry))
                {
                    system.unload();
                    failed = true;
                    break;
                }
            }

            Vector to = new Vector(0.0f, 0.0f, 0.0f);
            bool to_jump = false;
            uint jump = 0;
            if (current == request.toSystem)
            {
                to = request.to;
            }
            else
            {
                jump = GetNextJump(current, next_system, (int)CONNECTION_JUMP_GATE);
                GetJumpPosition(current, jump, ref to);
                to_jump = true;
            }

            StdList<GuideWaypoint> path = new();
            if (!PlanWaypoints(system, from, to, path, MAX_WAYPOINTS, PATH_RADIUS, false))
            {
                system.unload();
                failed = true;
                break;
            }

            StdVector<BestPathWaypoint> points = answer.waypoints;
            int first = points.size();
            Vector last = new Vector(0.0f, 0.0f, 0.0f);
            foreach (GuideWaypoint waypoint in path)
            {
                if (points.size() >= MAX_PATH_POINTS - 1)
                {
                    break;
                }

                if (last != waypoint.start && (!points.empty() || waypoint.start_ring != 0))
                {
                    points.push_back(new BestPathWaypoint { position = waypoint.start, @object = waypoint.start_ring, system = current });
                }
                points.push_back(new BestPathWaypoint { position = waypoint.end, @object = waypoint.end_ring, system = current });
                last = waypoint.end;
            }

            if (points.size() > first && to_jump)
            {
                points.back().@object = jump;
            }

            system.unload();

            if (current == next_system)
            {
                break;
            }
            previous = current;
            current = next_system;
        }
        while (answer.waypoints.size() < MAX_PATH_POINTS - 1);

        answer.failed = failed;
        if (failed)
        {
            answer.waypoints.clear();
        }
        Pub.Player.ReturnBestPath(request.client, answer);
    }

    public partial class GroupFeelings : Pub.Reputation.Enumerator
    {
        public GroupFeelings(int rep)
        {
            this.rep = rep;
        }

        public override bool process(uint group)
        {
            FLPACKET_REPRELATION entry = default;
            entry.group = group;
            if (Pub.Reputation.GetGroupFeelingsTowards(rep, group, ref entry.feeling) != 0)
            {
                entry.feeling = 0.0f;
            }
            feelings.push_back(entry);
            return true;
        }

        public StdVector<FLPACKET_REPRELATION> feelings = new();
        public int rep;
    }

    internal const byte RM_TYPE_COUNT = 6;
    internal const byte RM_TYPE_COMPLETED_ONLY = 7;

    internal static void SendPlayerStats(uint client, MPlayer? player)
    {
        int rep = -1;
        Pub.Player.GetRep(client, ref rep);
        GroupFeelings reputations = new(rep);
        Pub.Reputation.EnumerateGroups(reputations);

        PlayerStats stats = new();
        stats.kills.resize(player!.get_ship_kill_types());
        player.get_ship_kills(stats.kills.data());
        stats.missionsCompleted = player.get_rm_completed(RM_TYPE_COMPLETED_ONLY);
        for (byte type = 0; type < RM_TYPE_COUNT; type++)
        {
            stats.missionsCompleted += player.get_rm_completed(type);
            stats.missionsAborted += player.get_rm_aborted(type);
            stats.missionsFailed += player.get_rm_failed(type);
        }
        stats.basesVisited = player.get_bases_visited();
        stats.holesVisited = player.get_holes_visited();
        stats.systemsVisited = player.get_systems_visited();
        stats.cashEarned = (float)player.get_cash_earned();
        stats.timePlayed = (float)player.get_time_played();

        if (Pub.SinglePlayer())
        {
            Pub.Player.GetRank(client, ref stats.rank);
        }
        else
        {
            float rank = 0.0f;
            Pub.Reputation.GetRank(rep, ref rank);
            stats.rank = CRuntime.LegacyFtol(rank);
        }

        int cash = 0;
        Pub.Player.InspectCash(client, ref cash);
        float assets = 0.0f;
        Pub.Player.GetAssetValue(client, ref assets);
        stats.worth = cash + CRuntime.LegacyFtol(assets);
        Pub.Player.GetMoneyNeededToNextRank(client, ref stats.moneyToNextRank);

        stats.feelings = reputations.feelings;
        Pub.Player.ReturnPlayerStats(client, stats);
    }

    internal static void CreatePlayerShip(uint client)
    {
        PlayerShipInfo info = new();
        Pub.Player.GetShip(client, ref info.ship);
        uint archetype = 0;
        Pub.Player.GetShipID(client, ref archetype);
        info.ship_arch = archetype;
        GetShipClasses(archetype, info.members);

        MPlayer? player = FindPlayer(client);
        info.rep.Assign(player);
        info.system = player!.get_system();

        uint type = 0;
        Pub.SpaceObj.GetType(info.ship, ref type);
        if ((type & OBJ_FIGHTER) != 0)
        {
            info.members.insert(SHIPCLASS_FIGHTER);
        }
        else if ((type & OBJ_FREIGHTER) != 0)
        {
            info.members.insert(SHIPCLASS_FREIGHTER);
        }

        player.set_ship(new PlayerShip(info));

        info.Delete();
    }

    internal static void EnterTradeLane(TradelaneMessage? message)
    {
        SystemInfo? system = GetSystemInfo(message!.system);
        NpcDirectives? ship = system != null ? system.find_ship(message.ship) : null;
        TradeLane? lane = null;
        if (ship == null || !system!.find_trade_lane(message.ring1, ref lane))
        {
            return;
        }

        const uint NONE = unchecked((uint)-1);
        uint entry = NONE;
        uint target = NONE;
        for (uint i = 0; i < (uint)lane!.rings.size(); i++)
        {
            if (lane.rings[(int)i].ring == message.ring1)
            {
                entry = i;
                if (target != NONE)
                {
                    break;
                }
            }
            else if (lane.rings[(int)i].ring == message.ring2)
            {
                target = i;
                if (entry != NONE)
                {
                    break;
                }
            }
        }

        if (entry < target)
        {
            ship.set_lane_rings(message.ring1, lane.rings.back().ring);
            system.enter_trade_lane(message.ring1, 1, ship.get_id());
        }
        else
        {
            ship.set_lane_rings(message.ring1, lane.rings.front().ring);
            system.enter_trade_lane(message.ring1, -1, ship.get_id());
        }
    }

    internal static void LeaveTradeLane(TradelaneMessage? message)
    {
        SystemInfo? system = GetSystemInfo(message!.system);
        NpcDirectives? ship = system != null ? system.find_ship(message.ship) : null;
        if (ship != null)
        {
            ship.set_lane_rings(0, 0);
            system!.leave_trade_lane(message.ship, message.ring1);
        }
    }

    internal static void RemovePlayer(uint client)
    {
        StdMap<uint, MPlayer?>.Iterator it = g_players.find(client);
        if (it != g_players.end())
        {
            it.Value.second!.Delete();
            g_players.erase(it);
        }
    }
}
