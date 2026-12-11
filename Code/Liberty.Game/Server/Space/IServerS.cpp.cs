using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.IServerS_cpp;

public partial class IServerImpl
{

    public override void SystemSwitchOutComplete(uint ship, uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        GameObject? @object = null;
        StarSystem? system = null;
        if ((player.@base & ID_MASK) != 0 || (player.ship & ID_MASK) == 0 || !FindObject(ship, ref @object, ref system) ||
            system == null || @object.csimple().GetOwnerPlayer() != client)
        {
            return;
        }

        Ship jumping = (Ship)@object;
        GameObject? gate = system.find(jumping.jumpGate, OBJ_GATES);
        CSolar? solar = gate != null ? CObjectCast<CSolar>(gate) : null;
        if (solar == null)
        {
            return;
        }

        uint toSystem = solar.jumpSystem;
        ID_String arrival = new();
        arrival.id = solar.jumpObject;

        StarSystem? destination = FindStarSystem(toSystem);
        if (destination == null)
        {
            SERVER_ERROR("Server/Space/IServerS.cpp", 121, "FATAL: Couldn't find gate destination system!");
            return;
        }

        ShipJumpedMessage jumped = new();
        jumped.system = system.get_id();
        jumped.ship = ship;
        jumped.gate = jumping.jumpGate;
        SendControllerMessage((int)CONTROLLER_MSG_SHIP_JUMPED, jumped);

        PhySys.CreateParms parms = new();
        system.remove_ship(@object, parms);
        system.leave(client, toSystem);
        destination.enter(client);

        GameObject? arrivalObject = destination.find_solar(arrival.id);
        Vector position = default;
        Matrix3 orientation = default;
        if (arrivalObject != null)
        {
            ((Solar)arrivalObject).get_arrival_point(ref position, ref orientation);
        }
        else
        {
            SERVER_ERROR("Server/Space/IServerS.cpp", 145, $"Couldn't find arrival gate {arrival.get_string()}.");
            position = new Vector(0.0f, 0.0f, 0.0f);
            orientation = Matrix3.Identity;
        }

        destination.add_ship(@object, parms, position, orientation);
        destination.jump_in(@object, arrivalObject, position, orientation);
        player.system = toSystem;

        SystemEnterMessage enter = new();
        enter.system = destination.get_id();
        enter.client = client;
        enter.fromSystem = system.get_id();
        enter.gate = arrivalObject != null ? arrivalObject.get_id() : 0;
        enter.position = position;
        SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_ENTER, enter);

        player.save();
    }

    public override void RequestCreateShip(uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.createdShip & ID_MASK) != 0)
        {
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(client, true, player.createdShip);
            return;
        }

        uint id = 0;
        bool valid = false;
        CFLIDMaker? ids = CFLIDMaker.GetInstance();
        if (ids != null)
        {
            id = ids.AllocateObjectID();
            valid = (id & ID_MASK) != 0;
        }

        player.createdShip = id;
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(client, valid, id);
    }

    public override void LaunchComplete(uint base_id, uint ship)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object != null)
        {
            @object.instant_dock(base_id);
        }
    }

    public override void JumpInComplete(uint system_id, uint ship)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object != null)
        {
            @object.send_message(system_id);
        }
    }

    public override void PlayerLaunch(uint ship, uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.ship & ID_MASK) != 0 || (player.createdShip & ID_MASK) == 0 || ship != player.createdShip)
        {
            return;
        }

        StarSystem? system = FindStarSystem(player.system);
        if (system == null)
        {
            return;
        }

        player.prepare_launch();
        system.enter(client);

        PlayerLaunchMessage launchMessage = default;
        launchMessage.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_LAUNCH, launchMessage);

        NewShipInfo create = new();
        create.info.archID = player.get_ship_archetype();
        create.info.groupID = ServerModule.Current.Players.GetGroupID(client);

        Archetype.Ship? archetype = Archetype.GetShip(create.info.archID);
        archetype.load();

        Vector mount = new Vector(0.0f, 0.0f, 0.0f);
        HardpointPositionA(archetype.engineIndex, "HpMount", ref mount);

        uint dockObject = 0;
        int dockIndex = -1;
        GetLaunchPosition(client, ref dockObject, ref dockIndex, ref create.info.pos, ref create.info.orientation);
        mount = new Matrix3(create.info.orientation) * mount;
        create.info.pos = create.info.pos - mount;

        FLPACKET_LAUNCH launch = new();
        launch.ship = ship;
        launch.dockObject = dockObject;
        launch.dockIndex = (uint)dockIndex;
        launch.orientation = create.info.orientation;
        launch.position = create.info.pos;
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_LAUNCH(client, launch);

        if (!SinglePlayer())
        {
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_SHIP_GROUP(client, ship, create.info.groupID);

            uint affiliation = unchecked((uint)(-1));
            int reputation = player.reputation;
            Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false);
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_SHIP_AFFILIATION(client, ship, affiliation);
        }

        create.info.velocity = new Vector(0.0f, 0.0f, 0.0f);
        create.info.id = ship;
        create.info.ownerPlayer = client;
        create.info.angularVelocity = new Vector(0.0f, 0.0f, 0.0f);
        create.info.vibe = player.reputation;
        create.info.costume = player.commCostume;
        create.info.voiceID = CreateID(player.voice);
        create.info.hitPts = FloatToInt(player.get_relative_health() * archetype.hitPoints);
        create.info.equipment.CopyFrom(new EquipDescVector(player.get_equip_desc_list()));
        create.info.collisionGroups.Clear();
        create.info.collisionGroups.AddRange(player.get_collision_groups());

        uint rank = 0;
        Reputation.Vibe.GetRank(create.info.vibe, ref rank);
        create.info.rank = rank;

        Ship? newShip = system.create_ship(create);
        archetype.Release();

        if (dockObject != 0)
        {
            newShip.set_launch_invulnerable();
        }

        if (SinglePlayer())
        {
            newShip.CBase_state.cobj.beam_object(create.info.pos, new Matrix3(create.info.orientation), false);
        }

        player.ship = create.info.id;

        PlayerLaunchedMessage launched = new();
        launched.client = client;
        launched.system = system.get_id();
        launched.dockObject = dockObject;
        launched.dockIndex = dockIndex;
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_LAUNCHED, launched);
    }

    public override void Dock(uint @base, uint client)
    {
        GameObject? @object = null;
        StarSystem? system = null;
        if (!FindObject(ServerModule.Current.Players[client].ship, ref @object, ref system))
        {
            return;
        }

        Universe.IBase? ibase = Universe.get_base(@base);
        if (ibase == null)
        {
            return;
        }

        system.queue_dock(@object, null, @base, true);
        if (ibase.get_system() == ServerModule.Current.Players[client].system)
        {
            return;
        }

        system.update(0.2f);
        ServerModule.Current.Players[client].flush_visits();

        SystemExitMessage exit = new();
        exit.system = system.get_id();
        exit.client = client;
        exit.toSystem = ibase.get_system();
        SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, exit);

        ServerModule.Current.Players[client].system = exit.toSystem;

        SystemEnterMessage enter = new();
        enter.system = exit.toSystem;
        enter.client = client;
        enter.fromSystem = system.get_id();
        enter.gate = 0;
        SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_ENTER, enter);
    }

    public override void SPObjUpdate(SSPObjUpdateInfo info, uint client)
    {
        if (SinglePlayer())
        {
            return;
        }

        StarSystem? system = FindObjectSystem(info.objID);
        if (system != null && (!ServerModule.Current.Players.is_valid(client) || ServerModule.Current.Players[client].check_position(info.pos)))
        {
            system.update_object(info, client);
        }
    }

    public override void SPMunitionCollision(SSPMunitionCollisionInfo info, uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.ship & ID_MASK) == 0 || player.get_relative_health() <= 0.0001)
        {
            return;
        }

        StarSystem? system = FindObjectSystem(info.target);
        if (system != null)
        {
            system.munition_collision(info);
        }
    }

    public override void SPObjCollision(in SSPObjCollisionInfo info)
    {
        GameObject? @object = null;
        StarSystem? system = null;
        if (FindObject(info.target, ref @object, ref system) && system != null)
        {
            system.object_collision(info, @object);
        }
    }

    public override void SPBadLandsObjCollision(in SSPBadLandsObjCollisionInfo info)
    {
        StarSystem? system = FindObjectSystem(info.@object);
        if (system != null)
        {
            system.badlands_collision(info);
        }
    }

    public override void MineAsteroid(uint system_id, in Vector pos, uint crate_id, uint loot_id, uint count)
    {
        StarSystem? system = FindStarSystem(system_id);
        if (system != null)
        {
            system.spawn_loot(pos, crate_id, loot_id, count);
        }
    }

    public override void Hail(uint ship, uint target, uint system)
    {
        GameObject? @object = null;
        StarSystem? shipSystem = null;
        if (FindObject(ship, ref @object, ref shipSystem))
        {
            HailMessage message = new();
            message.ship = ship;
            message.target = target;
            message.system = system;
            SendControllerMessage((int)CONTROLLER_MSG_HAIL, message);
        }
    }

    public override void CommComplete(uint sender, uint receiver, uint line, CommResult result)
    {
        CommCompleteMessage message = new();
        StarSystem? system = FindObjectSystem(receiver);
        if (system == null)
        {
            system = FindObjectSystem(sender);
        }
        if (system != null)
        {
            message.system = system.get_id();
        }

        message.receiver = receiver;
        message.sender = sender;
        message.line = line;
        message.result = (int)result;
        SendControllerMessage((int)CONTROLLER_MSG_COMM_COMPLETE, message);
    }

    public override void RequestEvent(int type, uint ship, uint target, uint param, bool noTimeout)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object != null)
        {
            @object.request_event((uint)type, target, param, noTimeout, null);
        }
    }

    public override void RequestCancel(int type, uint ship, uint target, uint param)
    {
        GameObject? @object = FindGameObject(ship);
        if (@object != null)
        {
            @object.request_cancel((uint)type, target, param);
        }
    }

    public override void ActivateEquip(uint client, XActivateEquip info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship != null)
        {
            ship.toggle_item(info.id, info.activate, (int)client);
        }
    }

    public override void ActivateCruise(uint client, XActivateCruise info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship != null)
        {
            ship.toggle_cruise(info.activate, info.disrupted, (int)client);
        }
    }

    public override void ActivateThrusters(uint client, XActivateThrusters info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship != null)
        {
            ship.toggle_thrusters(info.activate, (int)client);
        }
    }

    public override void GoTradelane(uint client, XGoTradelane info)
    {
        if (info.ship != ServerModule.Current.Players[client].ship)
        {
            return;
        }

        StarSystem? system = FindObjectSystem(info.ship);
        if (system != null)
        {
            system.go_tradelane(info.ship, info.ring1, info.ring2, info.instant);
        }
    }

    public override void StopTradelane(uint client, uint ship, uint ring1, uint ring2)
    {
        if (ship != ServerModule.Current.Players[client].ship)
        {
            return;
        }

        StarSystem? system = FindObjectSystem(ship);
        if (system != null)
        {
            system.stop_tradelane(ship, ring1, ring2);
        }
    }

    public override void TractorObjects(uint client, XTractorObjects info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship == null)
        {
            return;
        }

        List<IObjRW> objects = [];
        foreach (uint id in info.objects)
        {
            GameObject? target = FindGameObject(id);
            if (target != null)
            {
                objects.Add(target);
            }
        }
        ship.tractor_objects(info.tractor, objects, (int)client);
    }

    public override void SetTarget(uint client, XSetTarget info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship == null)
        {
            return;
        }

        if (info.slot == SUBOBJ_ID_NONE)
        {
            ship.set_target(FindGameObject(info.target), info.subObjID, (int)client);
        }
        else
        {
            ship.set_gun_target(info.slot, FindGameObject(info.target), info.subObjID, (int)client);
        }
    }

    public override void JettisonCargo(uint client, XJettisonCargo info)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship != null)
        {
            ServerModule.Current.Players[client].terminate_trade();
            ship.jettison_cargo(info.slot, info.count, client);
        }
    }

    public override void FireWeapon(uint client, XFireWeaponInfo info)
    {
        GameObject? ship = LiveShip(info.@object);
        if (ship != null)
        {
            ServerModule.Current.Players[client].terminate_trade();
            ship.fire_weapons(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(info.hpIds), (uint)info.hpIds.Count, info.target, (int)client);
        }
    }

    public override void SPRequestUseItem(in SSPUseItem info, uint client)
    {
        GameObject? ship = LiveShip(info.ship);
        if (ship != null && ship.use_item(info.id, info.count, (int)client) == 0)
        {
            ServerModule.Current.Players[client].terminate_trade();
        }
    }

    public override void SPRequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client) || ServerModule.Current.Players[client].ship != ship)
        {
            return;
        }

        Invulnerability invulnerability = default;
        invulnerability.id = (uint)reason;
        invulnerability.invulnerable = enable;
        invulnerability.playerProof = enable;
        invulnerability.maxHitPtsLoss = enable ? 0.0f : 1.0f;

        if (enable)
        {
            if ((uint)reason == INVULNERABLE_DOCKING)
            {
                StarSystem? system = FindStarSystem(ServerModule.Current.Players[client].system);
                if (system == null)
                {
                    return;
                }

                global::System.Collections.Generic.List<IObjRW?> docks = new();
                system.find_docking(docks, 0);
                bool docking = false;
                foreach (IObjRW? dock in docks)
                {
                    if (((EqObj)dock).is_docking(ship))
                    {
                        docking = true;
                        break;
                    }
                }
                if (!docking)
                {
                    return;
                }
            }
            else if ((uint)reason != INVULNERABLE_OTHER)
            {
                return;
            }
        }

        GameObject? @object = LiveShip(ship);
        if (@object != null)
        {
            @object.set_invulnerability(invulnerability);
        }
    }

    public override void SetManeuver(uint client, in XSetManeuver info)
    {
        GameObject? @object = FindGameObject(info.ship);
        CEqObj? eqobj = @object != null ? CObjectCast<CEqObj>(@object) : null;
        if (eqobj == null)
        {
            return;
        }

        IBehaviorManager? behavior = eqobj.get_behavior_interface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.type = BEHAVIOR_MSG_MANEUVER;
            message.data = new ManeuverEvent { maneuver = info.maneuver };
            behavior.receive(message);
        }

        if (SinglePlayer())
        {
            ManeuverMessage maneuver = new();
            maneuver.ship = info.ship;
            maneuver.maneuver = info.maneuver;
            maneuver.client = client;
            SendControllerMessage((int)CONTROLLER_MSG_MANEUVER, maneuver);
        }
    }

    public override void SetWeaponGroup(uint client, string groups)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].set_weapon_groups(groups);
        }
    }

    public override void SetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        foreach (VisitEntry visit in visits)
        {
            ServerModule.Current.Players[client].set_visit(visit.id, visit.flags);
        }
    }

    public override void RequestBestPath(uint client, BestPath request)
    {
        if (!ServerModule.Current.Players.is_valid(client) || request.waypoints.Count < 2)
        {
            return;
        }

        BestPathMessage message = new();
        message.client = client;
        message.id = request.id;
        message.fromSystem = request.waypoints[0].system;
        message.toSystem = request.waypoints[1].system;
        message.from = request.waypoints[0].position;
        message.to = request.waypoints[1].position;
        SendControllerMessage((int)CONTROLLER_MSG_BEST_PATH, message);
    }

    public override void RequestPlayerStats(uint client)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            uint player = client;
            SendControllerMessage((int)CONTROLLER_MSG_PLAYER_STATS, player);
        }
    }

    public override void PopUpDialog(uint client, uint button)
    {
        PopUpDialogMessage message = default;
        message.client = client;
        message.button = button;
        SendControllerMessage((int)CONTROLLER_MSG_POPUP_DIALOG, message);
    }

    public override void RequestGroupPositions(uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        global::System.Collections.Generic.List<GroupPosition> positions = new();
        CPlayerGroup? group = ServerModule.Current.Players[client].group;
        if (group != null)
        {
            int count = (int)group.GetMemberCount();
            for (int i = 0; i < count; i++)
            {
                uint member = group.GetMember(i);
                if (member == client)
                {
                    continue;
                }

                PlayerData player = ServerModule.Current.Players[member];
                GroupPosition position = new();
                position.system = player.system;
                position.reputation = player.reputation;
                if (player.ship != 0)
                {
                    StarSystem? system = FindStarSystem(player.system);
                    GameObject? @object = system != null ? system.find(player.ship, OBJ_SHIPS) : null;
                    if (@object != null)
                    {
                        position.position = @object.get_position();
                    }
                }
                else
                {
                    position.@base = player.@base;
                }
                positions.Add(position);
            }
        }

        ServerModule.Current.pClient!.Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(client, positions);
    }

    public override void SetMissionLog(uint client, MissionLogData log)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].set_mission_log(log);
        }
    }

    public override void SetInterfaceState(uint client, int state)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].interfaceState = state;
        }
    }

    public override void RequestRankLevel(uint client)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.pClient!.Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(client, SinglePlayer() ? ServerModule.Current.Players[client].get_rank() : -1);
        }
    }

    public override void SPScanCargo(uint scanner, uint target)
    {
        ScanCargoMessage message = default;
        message.scanner = scanner;
        message.target = target;
        SendControllerMessage((int)CONTROLLER_MSG_SCAN_CARGO, message);
    }

    public override void InitiateTrade(uint client, uint target)
    {
        if (!ServerModule.Current.Players.is_valid(target) || ServerModule.Current.Players[target].tradePartner != client || client == target)
        {
            TerminateTrade(client, TradeResult.REFUSED);
            return;
        }

        if (ServerModule.Current.Players[client].tradeOffer != null)
        {
            TerminateTrade(client, TradeResult.ENDED);
        }

        if (ServerModule.Current.Players[target].tradeOffer != null)
        {
            ServerModule.Current.pClient!.PlayerTradeTarget(client, TradeResult.BUSY);
            return;
        }

        CPlayerTradeOffer offer = new();
        CPlayerTradeOffer other = new();
        offer.SetTargetPlayerID(target);
        offer.targetOffer = other;
        other.SetTargetPlayerID(client);
        other.targetOffer = offer;
        ServerModule.Current.Players[client].tradeOffer = offer;
        ServerModule.Current.Players[target].tradeOffer = other;

        StopTradeRequest(target);
        ServerModule.Current.pClient!.PlayerInitiateTrade(client, ServerModule.Current.Players[target].ship);
        ServerModule.Current.pClient!.PlayerInitiateTrade(target, ServerModule.Current.Players[client].ship);
    }

    public override void TerminateTrade(uint client, TradeResult result)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        CPlayerTradeOffer? offer = ServerModule.Current.Players[client].tradeOffer;
        if (offer != null)
        {
            ServerModule.Current.Players[client].tradeOffer = null;

            uint partner = offer.GetTargetPlayerID();
            CPlayerTradeOffer? other = partner != 0 ? offer.GetTargetOffer() : null;
            if (other != null)
            {
                ServerModule.Current.Players[partner].tradeOffer = null;
                other.Delete();
                ServerModule.Current.pClient!.PlayerTradeTarget(partner, result);
            }
            offer.Delete();
        }
        ServerModule.Current.pClient!.PlayerTradeTarget(client, result);
    }

    public override void AcceptTrade(uint client, bool accept)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        CPlayerTradeOffer? offer = ServerModule.Current.Players[client].tradeOffer;
        if (offer == null)
        {
            return;
        }

        offer.SetAccepted(accept);

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData partner = ServerModule.Current.Players[offer.GetTargetPlayerID()];
        ServerModule.Current.pClient!.PlayerAcceptTrade(offer.GetTargetPlayerID(), player.ship, accept);

        CPlayerTradeOffer? other = partner.tradeOffer;
        if (!other.GetAccepted() || !offer.GetAccepted())
        {
            return;
        }

        if (offer.GetMoneyOffered() > (uint)player.get_money() ||
            other.GetMoneyOffered() > (uint)partner.get_money())
        {
            TerminateTrade(client, TradeResult.MISSING);
            return;
        }

        GameObject? ship = FindGameObject(player.ship);
        GameObject? partnerShip = FindGameObject(partner.ship);
        CShip? cship = CObjectCast<CShip>(ship);
        CShip? partnerCShip = CObjectCast<CShip>(partnerShip);

        if (!HasOffered(player, offer) || !HasOffered(partner, other))
        {
            TerminateTrade(client, TradeResult.MISSING);
            return;
        }

        int offered = FloatToInt(offer.GetList().get_cargo_space_occupied());
        int received = FloatToInt(other.GetList().get_cargo_space_occupied());
        int capacity = FloatToInt(Archetype.GetShip(player.get_ship_archetype()).holdSize);
        int playerSpace = FloatToInt(capacity - player.get_equip_desc_list().get_cargo_space_occupied()) - received + offered;
        int partnerCapacity = FloatToInt(Archetype.GetShip(partner.get_ship_archetype()).holdSize);
        int partnerSpace = FloatToInt(partnerCapacity - partner.get_equip_desc_list().get_cargo_space_occupied()) - offered +
            received;
        if (playerSpace < 0 || partnerSpace < 0)
        {
            TerminateTrade(client, TradeResult.NO_ROOM);
            return;
        }

        player.adjust_cash((int)(other.GetMoneyOffered() - offer.GetMoneyOffered()), true);
        partner.adjust_cash((int)(offer.GetMoneyOffered() - other.GetMoneyOffered()), true);
        HandOver(player, partner, offer);
        HandOver(partner, player, other);

        cship.sync_cargo(player.get_equip_desc_list());
        partnerCShip.sync_cargo(partner.get_equip_desc_list());

        StarSystem? system = FindObjectSystem(cship.get_id());
        system.send_cargo(ship);
        system.send_cargo(partnerShip);
        TerminateTrade(client, TradeResult.DONE);
    }

    public override void SetTradeMoney(uint client, uint money)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        CPlayerTradeOffer? offer = ServerModule.Current.Players[client].tradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.REFUSED);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }
        offer.SetMoneyOffered(money);
        offer.SetAccepted(false);
        ServerModule.Current.pClient!.PlayerSetTradeMoney(client, ServerModule.Current.Players[client].ship, money);
        ServerModule.Current.pClient!.PlayerSetTradeMoney(offer.GetTargetPlayerID(), ServerModule.Current.Players[client].ship, money);
    }

    public override void AddTradeEquip(uint client, EquipDesc item)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        CPlayerTradeOffer? offer = ServerModule.Current.Players[client].tradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.REFUSED);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }
        offer.equipment.add_equipment_item(item, arch_is_combinable(item.get_arch_id()));
        offer.SetAccepted(false);
        ServerModule.Current.pClient!.PlayerAddTradeEquip(client, ServerModule.Current.Players[client].ship, item);
        ServerModule.Current.pClient!.PlayerAddTradeEquip(offer.GetTargetPlayerID(), ServerModule.Current.Players[client].ship, item);
    }

    public override void DelTradeEquip(uint client, EquipDesc item)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        CPlayerTradeOffer? offer = ServerModule.Current.Players[client].tradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.REFUSED);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }

        EquipDesc? cargo = offer.equipment.find_matching_cargo(item.get_arch_id(), item.get_count(), item.get_status());
        if (cargo != null)
        {
            offer.equipment.remove_equipment_item(cargo.get_id(), item.get_count());
        }
        offer.SetAccepted(false);
        ServerModule.Current.pClient!.PlayerRemoveTradeEquip(client, ServerModule.Current.Players[client].ship, item);
        ServerModule.Current.pClient!.PlayerRemoveTradeEquip(offer.GetTargetPlayerID(), ServerModule.Current.Players[client].ship, item);
    }

    public override void RequestTrade(uint client, uint target)
    {
        if (!ServerModule.Current.Players.is_valid(client) || !ServerModule.Current.Players.is_valid(target) || ServerModule.Current.Players[client].tradeOffer != null)
        {
            return;
        }

        if (ServerModule.Current.Players[target].tradePartner == client)
        {
            InitiateTrade(client, target);
        }
        else
        {
            ServerModule.Current.Players[client].request_trade(target);
        }
    }

    public override void StopTradeRequest(uint client)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.pClient!.PlayerTradeTarget(client, TradeResult.STOPPED);
            ServerModule.Current.Players[client].stop_trade_request(true);
        }
    }
}

internal static partial class IServerS_cpp
{

    internal static GameObject? LiveShip(uint id)
    {
        GameObject? @object = FindGameObject(id);
        return @object != null && !@object.is_dead() ? @object : null;
    }

    internal static bool HasOffered(PlayerData player, CPlayerTradeOffer? offer)
    {
        EquipDescList items = player.get_equip_desc_list().Clone();
        foreach (EquipDesc item in offer.GetList().equip)
        {
            EquipDesc? cargo = items.find_matching_cargo(item.get_arch_id(), item.get_count(), item.get_status());
            if (cargo == null)
            {
                return false;
            }
            items.remove_equipment_item(cargo.get_id(), item.get_count());
        }
        return true;
    }

    internal static void HandOver(PlayerData from, PlayerData to, CPlayerTradeOffer? offer)
    {
        foreach (EquipDesc item in offer.GetList().equip)
        {
            from.remove_cargo(item.get_arch_id(), item.get_count(), item.get_status(), true);
            to.add_cargo(item.get_arch_id(), item.get_count(), item.get_status(), false, true);
        }
    }
}
