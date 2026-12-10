
namespace Liberty.Game.Content;
using static Liberty.Game.Content.SpaceSupport_cpp;

public partial class SpaceSupport
{
    public SpaceSupport(uint id)
    {
        g_space_support_id = id;
        Pub.Controller.SetHeartbeatInterval(g_space_support_id, HEARTBEAT_INTERVAL);
        init_gcs();
    }

    private static readonly int[] init_gcs_MISSION_KINDS = { 6, 7, 8, 10, 11, 13, 14, 15, 16 };

    public void init_gcs()
    {
        gcs_handlers.add(0);
        gcs_handlers.add(1);
        gcs_handlers.add(2);

        SetGcsInterval(2, GCS_DOCK_INTERVAL);
        SetGcsInterval(25, GCS_CHATTER_INTERVAL);
        SetGcsDefaultInterval(GCS_DEFAULT_INTERVAL);
        SetGcsChance(7, 0.4f);
        SetGcsChance(6, 0.05f);
        SetGcsInterval(6, GCS_COMBAT_INTERVAL * 2);
        SetGcsInterval(7, 0.0f);
        SetGcsInterval(8, GCS_COMBAT_INTERVAL * 2);
        SetGcsInterval(9, GCS_COMBAT_INTERVAL);
        SetGcsInterval(10, GCS_COMBAT_INTERVAL);
        SetGcsInterval(11, GCS_COMBAT_INTERVAL);
        SetGcsInterval(13, GCS_COMBAT_INTERVAL);
        SetGcsInterval(14, GCS_COMBAT_INTERVAL);
        SetGcsInterval(15, GCS_COMBAT_INTERVAL);
        SetGcsInterval(16, GCS_COMBAT_INTERVAL);

        foreach (int kind in init_gcs_MISSION_KINDS)
        {
            AddGcsSenderKind(kind);
            AddGcsReceiverKind(kind);
        }
    }

    public override void handle_message(int message, object? data)
    {
        switch (message)
        {
        case (int)CONTROLLER_MSG_DAMAGE:
        case (int)CONTROLLER_MSG_HAIL:
        case (int)CONTROLLER_MSG_HEARTBEAT:
        case (int)CONTROLLER_MSG_PHANTOM_ENTER:
        case (int)CONTROLLER_MSG_PHANTOM_LEAVE:
        case (int)CONTROLLER_MSG_DEATH_FUSE:
        case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
        case (int)CONTROLLER_MSG_TIMER_EXPIRED:
        case CONTENT_MSG_COMBAT_STATE:
        case CONTENT_MSG_COMBAT_DRIFT:
        case CONTENT_MSG_HELP:
        case CONTENT_MSG_FLEE:
        case CONTENT_MSG_FRIENDLY_FIRE:
        case CONTENT_MSG_NEW_LEADER:
        case CONTENT_MSG_INSIGHTS:
            gcs_handlers.receive(message, data);
            break;
        }

        if (message == (int)CONTROLLER_MSG_COMM_COMPLETE || message == (int)CONTROLLER_MSG_OBJECT_DESTROYED ||
            message == (int)CONTROLLER_MSG_TIMER_EXPIRED)
        {
            NpcShipEvents.instance.receive(message, data);
        }

        switch (message)
        {
        case (int)CONTROLLER_MSG_HEARTBEAT:
            UpdateSpace((float)data!);
            break;

        case (int)CONTROLLER_MSG_TIMER_EXPIRED:
        {
            Pub.Controller.TimerExpired timer = (Pub.Controller.TimerExpired)data!;

            if (timer.id == music_timer)
            {
                Pub.Audio.CancelMusic((uint)timer.data!);
            }
            else
            {
                ReleaseNames(timer);
                ((TimerMessageRouter)g_message_router!).timer_expired(timer);
            }
            break;
        }

        case (int)CONTROLLER_MSG_DAMAGE:
        {
            DamageMessage damage = (DamageMessage)data!;

            on_damage(damage);

            NpcDirectives? victim = GetSystemInfo(damage.system)!.find_ship(damage.@object);

            if (victim != null)
            {
                victim.add_threat(damage.inflictor, damage.damage);
            }
            break;
        }

        case (int)CONTROLLER_MSG_EQUIPMENT_LOOT:
            player_loot((EquipLootMessage?)data);
            break;

        case (int)CONTROLLER_MSG_OBJECT_DESTROYED:
            ShipDestroyed(this, (ObjectDestroyedMessage?)data);
            break;

        case (int)CONTROLLER_MSG_COMM_COMPLETE:
        {
            CommCompleteMessage done = (CommCompleteMessage)data!;
            SystemInfo? system = GetSystemInfo(done.system);

            if (system != null)
            {
                system.cancel_comm(done.arg1, done.arg2, done.arg3);
            }
            GcsManager.instance.comm_done(done);
            break;
        }

        case (int)CONTROLLER_MSG_FORMATION_REQUEST:
        {
            ShipRequestMessage request = (ShipRequestMessage)data!;
            SystemInfo? system = GetSystemInfo(request.system);
            int response = JoinFormation(request.ship, request.target, system);

            if (response == 0)
            {
                NpcDirectives? npc = system!.find_ship(request.ship);

                UpdateFormation(npc);
                Pub.SpaceObj.FormationResponse(request.ship, (FORMATION_RTYPE)0);
                FollowLeaderDock(npc);
            }
            else
            {
                Pub.SpaceObj.FormationResponse(request.ship, (FORMATION_RTYPE)response);
            }
            break;
        }

        case (int)CONTROLLER_MSG_FORMATION_CANCEL:
        {
            ShipRequestMessage request = (ShipRequestMessage)data!;
            SystemInfo? system = GetSystemInfo(request.system);

            LeaveLeader(system!.find_ship(request.ship));
            UpdateFormation(system.find_ship(request.ship));
            if (Pub.SinglePlayer())
            {
                MPlayer? player = FindPlayerByShip(request.ship);

                if (player != null && player.get_maneuver() == 10)
                {
                    player.set_maneuver(0);
                }
            }
            break;
        }

        case (int)CONTROLLER_MSG_DOCKED:
        {
            DockedMessage docked = (DockedMessage)data!;

            if (docked.landed)
            {
                CancelDock(docked.ship, 0, false);
            }
            else
            {
                StdList<DockReservation>.Iterator it = FindDockEntry(dock_requests, docked.ship);

                if (it != dock_requests.end())
                {
                    it.Value.at_point = true;
                    SetDockActivation(it.Value.target, it.Value.index, false);
                    UpdateDockReservations();
                }
            }
            break;
        }

        case (int)CONTROLLER_MSG_JUMP_OUT:
        {
            JumpOutMessage jump = (JumpOutMessage)data!;
            SystemInfo? system = GetSystemInfo(jump.system);

            if (system == null)
            {
                break;
            }
            DockFollowers(system.get_id(), jump.ship, true, false);
            SetShipLights(jump.ship, false, false, null);

            StdList<DockReservation>.Iterator it = FindDockEntry(dock_requests, jump.ship);

            if (it != dock_requests.end())
            {
                ReleaseDockReservation(ref it);
                UpdateDockReservations();
            }
            break;
        }

        case (int)CONTROLLER_MSG_SHIP_JUMPED:
        {
            ShipJumpedMessage jumped = (ShipJumpedMessage)data!;
            SystemInfo? system = GetSystemInfo(jumped.system);

            if (system != null && system.find_npc_ship(jumped.ship) != null)
            {
                Pub.SpaceObj.Destroy(jumped.ship, VANISH);
            }
            break;
        }

        case (int)CONTROLLER_MSG_SYSTEM_EXIT:
            PlayerLeft((SystemExitMessage?)data);
            break;

        case (int)CONTROLLER_MSG_SYSTEM_ENTER:
            PlayerEntered((SystemEnterMessage?)data);
            break;

        case (int)CONTROLLER_MSG_DOCK_REQUEST:
        {
            DockRequestMessage request = (DockRequestMessage)data!;
            StdList<DockReservation>.Iterator it = FindDockEntry(dock_requests, request.ship);

            if (it != dock_requests.end())
            {
                ReleaseDockReservation(ref it);
            }
            request_dock(request);
            break;
        }

        case (int)CONTROLLER_MSG_DOCK_CANCEL:
        {
            ShipRequestMessage request = (ShipRequestMessage)data!;

            CancelDock(request.ship, request.target, true);
            break;
        }

        case (int)CONTROLLER_MSG_LAUNCH_COMPLETE:
        {
            ShipEventMessage launch = (ShipEventMessage)data!;
            StdList<DockReservation>.Iterator it = FindDockEntry(dock_requests, launch.ship);

            if (it != dock_requests.end())
            {
                ReleaseDockReservation(ref it);
            }
            break;
        }

        case (int)CONTROLLER_MSG_LANE_REQUEST:
            request_lane((LaneRequestMessage?)data);
            break;

        case (int)CONTROLLER_MSG_LANE_CANCEL:
            deactivate_lane((ShipRequestMessage?)data);
            break;

        case (int)CONTROLLER_MSG_PLAYER_SHIP_DESTROYED:
        {
            ShipDestroyedMessage destroyed = (ShipDestroyedMessage)data!;

            if (IsNullID(destroyed.system) || !HasPlayersInSystem(destroyed.system))
            {
                ClearShipQueue();
            }

            SystemInfo? system = GetSystemInfo(destroyed.system);

            if (system != null)
            {
                system.player_changed(FindPlayer(destroyed.client));
            }
            break;
        }

        case (int)CONTROLLER_MSG_PLAYER_LAUNCHED:
            PlayerLaunched(this, (PlayerLaunchedMessage?)data);
            break;

        case (int)CONTROLLER_MSG_FREE_TERMINAL:
        {
            FreeTerminalMessage request = (FreeTerminalMessage)data!;
            uint ship = 0;

            Pub.Player.GetShipID(request.client, ref ship);

            VectorSet<uint> classes = new();

            if (GetShipClasses(ship, classes))
            {
                int terminal = Pub.SinglePlayer() ? 0 : -1;

                if (PickDockPoint(classes, request.@object, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), ref terminal) == 4)
                {
                    Pub.ReportFreeTerminal(request.@object, terminal);
                }
            }
            break;
        }

        case (int)CONTROLLER_MSG_SYSTEM_UNLOADED:
            GetSystemInfo((uint)data!)!.deactivate();
            DockState.activations.clear();
            break;

        case (int)CONTROLLER_MSG_SYSTEM_LOADED:
            GetSystemInfo((uint)data!)!.activate();
            break;

        case (int)CONTROLLER_MSG_MANEUVER:
        {
            ManeuverMessage maneuver = (ManeuverMessage)data!;
            MPlayer? player = FindPlayer(maneuver.client);

            if (player != null)
            {
                player.set_maneuver((int)maneuver.maneuver);
                player.set_maneuver_target((int)maneuver.ship);
            }
            break;
        }

        case CONTENT_MSG_FRIENDLY_FIRE:
        {
            AngerMessage anger = (AngerMessage)data!;
            SystemInfo? system = GetSystemInfo(anger.system);

            if (system != null && anger.hostile == 1)
            {
                NpcDirectives? player_ship = system.find_ship(anger.playerShip);
                NpcDirectives? @object = system.find_ship(anger.@object);

                if (player_ship != null && @object != null && FindPlayerByShip(anger.playerShip) != null &&
                    player_ship.leader == @object.leader)
                {
                    BreakFormation(player_ship);
                }
            }
            break;
        }

        case CONTENT_MSG_NPC_CREATED:
            UpdateFormation((NpcShip?)(ObjDistance?)data);
            break;
        }

        if (message == (int)CONTROLLER_MSG_SYSTEM_LOADED || message == (int)CONTROLLER_MSG_SYSTEM_UNLOADED)
        {
            gcs_handlers.receive(message, data);
        }
        if (message != CONTENT_MSG_JUMPGATE_ACTIVATED)
        {
            UpdateDockActivations();
        }

        for (StdList<NpcShip?>.Iterator it = behavior_ships.begin(); it != behavior_ships.end(); ++it)
        {
            if (it.Value != null)
            {
                it.Value.update_behavior((uint)message, data);
            }
        }
        for (StdList<NpcShip?>.Iterator it = behavior_ships.begin(); it != behavior_ships.end();)
        {
            if (it.Value == null)
            {
                it = behavior_ships.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }
}

internal static partial class SpaceSupport_cpp
{
    internal const float HEARTBEAT_INTERVAL = 1.0f;
    internal const float GCS_DOCK_INTERVAL = 12.0f;
    internal const float GCS_CHATTER_INTERVAL = 30.0f;
    internal const float GCS_COMBAT_INTERVAL = 3.0f;
    internal const float GCS_DEFAULT_INTERVAL = 15.0f;
    internal const string MUSIC_DEATH = "music_death";
    internal static uint music_timer;

    internal static void UpdateSpace(float delta)
    {
        StdMap<uint, SystemInfo> systems = GetSystemInfos();

        for (StdMap<uint, SystemInfo>.Iterator it = systems.begin(); it != systems.end(); ++it)
        {
            it.Value.second.update_ships(HEARTBEAT_INTERVAL);
        }
        for (StdMap<uint, SystemInfo>.Iterator it = systems.begin(); it != systems.end(); ++it)
        {
            it.Value.second.despawn_far_solars(HEARTBEAT_INTERVAL);
        }

        UpdateDockReservations();
        CreateQueuedShips();
        UpdateRepAttitudes(HEARTBEAT_INTERVAL);

        for (StdMap<uint, MPlayer?>.Iterator it = g_players.begin(); it != g_players.end(); ++it)
        {
            if (it.Value.second!.ship != null)
            {
                it.Value.second.ship.update(delta);
            }
        }
        GcsManager.instance.update(delta);
    }

    internal static void ClearShipQueue()
    {
        for (StdMap<uint, StdList<NpcShipInfo>>.ReverseIterator it = NpcShipQueue.ships.rbegin(); it != NpcShipQueue.ships.rend(); ++it)
        {
            foreach (NpcShipInfo info in it.Value.second)
            {
                info.Delete();
            }
        }
        NpcShipQueue.ships.clear();
    }

    internal static void ShipDestroyed(SpaceSupport? support, ObjectDestroyedMessage? destroyed)
    {
        uint ship = destroyed!.@object;

        for (StdMap<uint, MPlayer?>.Iterator it = g_players.begin(); it != g_players.end(); ++it)
        {
            if ((uint)it.Value.second!.get_maneuver_target() == ship)
            {
                it.Value.second.set_maneuver_target(0);
            }
        }

        SystemInfo? system = GetSystemInfo(destroyed.system);

        if (system != null)
        {
            NpcDirectives? npc = system.find_ship(ship);

            if (npc != null)
            {
                if (npc.in_trade_lane())
                {
                    uint ring = 0;
                    uint lane = 0;

                    npc.get_lane_rings(ref ring, ref lane);
                    system.leave_trade_lane(ship, ring);
                }

                NpcShip? npc_ship = npc.is_npc_ship() ? (NpcShip)npc : null;
                bool replaced = false;

                if (destroyed.type == (uint)FUSE)
                {
                    uint player = 0;
                    uint any = 0;

                    npc.get_top_threats(ref player, ref any);
                    if (player != 0 && player == any)
                    {
                        support!.make_loot(system, npc.id, destroyed.loot, true);
                    }
                    else
                    {
                        destroyed.loot.equip.clear();
                    }

                    support!.on_kill(npc, player != 0 ? player : destroyed.killer);
                    if (npc_ship != null)
                    {
                        replaced = support.replace_leader(system, npc_ship);
                    }

                    MPlayer? killer = FindPlayerByShip(destroyed.killer);

                    if (killer != null)
                    {
                        killer.add_ship_kill(npc.ship_arch);
                    }
                }

                if (npc_ship != null && !replaced && npc_ship.get_behavior() != null)
                {
                    npc_ship.behavior.ptr!.set_owner(null);
                }
            }
        }

        if (destroyed.ownerPlayer != 0 && destroyed.type == (uint)FUSE)
        {
            Pub.Audio.Tryptich music = new();

            music.overrideMusic = Pub.GetNicknameId(MUSIC_DEATH);
            music.playOnce = true;
            Pub.Audio.SetMusic(destroyed.ownerPlayer, music);
        }

        StdMap<uint, StdList<NpcShipInfo>>.Iterator queued = NpcShipQueue.ships.find(ship);

        if (queued != NpcShipQueue.ships.end())
        {
            foreach (NpcShipInfo info in queued.Value.second)
            {
                info.Delete();
            }
        }
        NpcShipQueue.ships.erase(ship);
        UnlockGateForNpcs(ship);
        UnlockGate(ALL_OBJECTS, ship);
        if (system != null)
        {
            system.remove_ship(ship, true);
            system.remove_solar(ship);
        }
        CancelDock(ship, 0, false);

        for (StdVector<DockActivation>.Iterator it = DockState.pending_activations.begin();
            it != DockState.pending_activations.end(); ++it)
        {
            if (it.Value.@object == ship)
            {
                DockState.pending_activations.erase(it);
                break;
            }
        }
        for (StdVector<DockActivation>.Iterator it = DockState.activations.begin(); it != DockState.activations.end();
            ++it)
        {
            if (it.Value.@object == ship)
            {
                DockState.activations.erase(it);
                break;
            }
        }
    }

    internal static void PlayerLaunched(SpaceSupport? support, PlayerLaunchedMessage? launched)
    {
        if (!Pub.SinglePlayer())
        {
            ControllerArgs args = new() { id = launched!.system, client = launched.client };

            support!.update_solar_attitudes(args);
        }

        uint type = 0;

        if (Pub.SpaceObj.GetType(launched!.dockObject, ref type) != 0 || (type & DOCK_OBJECT_TYPES) == 0)
        {
            return;
        }

        DockReservation reservation = new();

        reservation.system = launched.system;
        reservation.target = launched.dockObject;
        reservation.index = launched.dockIndex;
        Pub.Player.GetShip(launched.client, ref reservation.ship);
        reservation.at_point = true;
        SpaceSupport.dock_requests.push_back(reservation.Clone());

        if ((type & LAUNCH_HAIL_TYPES) != 0)
        {
            ((GcsPhantomHandler)GetGcsHandler(0)!).add(reservation.ship, ANY_PHANTOM, LAUNCH_HAIL_DELAY);
        }

        GcsLaunchEvent @event = new(GetSystemInfo(launched.system));
        Pub.SpaceObj.TerminalInfo terminal = new();

        Pub.SpaceObj.GetTerminalInfo(reservation.target, reservation.index, terminal);
        @event.dock_type = terminal.type;
        @event.sender = reservation.target;
        @event.receiver = reservation.ship;
        @event.number = reservation.index;
        GcsManager.instance.handle(@event);
    }

    internal static void PlayerEntered(SystemEnterMessage? entered)
    {
        SystemInfo? system = GetSystemInfo(entered!.system);

        if (system != null)
        {
            MPlayer? player = FindPlayer(entered.client);

            system.add_player(player);
            if (player!.ship != null)
            {
                player.ship.being_scanned = false;
                player.ship.reset_threats();
            }
        }

        uint type = 0;

        if (entered.gate != 0 && Pub.SpaceObj.GetType(entered.gate, ref type) == 0 && (type & OBJ_AIRLOCK_GATE) != 0)
        {
            DockReservation reservation = new();

            reservation.system = entered.system;
            reservation.target = entered.gate;
            reservation.index = 0;
            Pub.Player.GetShip(entered.client, ref reservation.ship);
            reservation.at_point = true;
            SpaceSupport.dock_requests.push_back(reservation);
        }
    }

    internal static void PlayerLeft(SystemExitMessage? left)
    {
        if (IsNullID(left!.system) || !HasPlayersInSystem(left.system))
        {
            ClearShipQueue();
        }

        SystemInfo? system = GetSystemInfo(left.system);

        if (system == null)
        {
            return;
        }

        MPlayer? player = FindPlayer(left.client);

        if (player!.ship != null)
        {
            StdList<DockReservation>.Iterator it = FindDockEntry(SpaceSupport.dock_requests, player.ship.id);

            if (it != SpaceSupport.dock_requests.end() && it.Value.system != left.toSystem)
            {
                ReleaseDockReservation(ref it);
            }
        }
        system.remove_player(player);
    }
}
