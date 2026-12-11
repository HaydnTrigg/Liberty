using System.Collections.Generic;

namespace Liberty.Game.Network;
using static Liberty.Game.Network.FLServerPacketHandler_cpp;

public partial class IClientImpl
{
    public void HandlePacket(uint client, CDAPacket? packet)
    {
        switch (packet.type >> 16)
        {
        case PACKET_COMMON:
            HandleCommonPacket(packet, client);
            break;

        case PACKET_CLIENT:
            HandleClientPacket(packet, client);
            break;
        }
    }
}

internal static partial class FLServerPacketHandler_cpp
{
    internal static void GetEquipment(EquipDescList list, CDAPEquipListPacket? packet)
    {
        foreach (PacketEquipItem? item in packet.equipment.GetItems())
        {
            list.equip.Add(new EquipDesc());
            GetEquipDesc(list.equip[^1], item);
        }
    }

    internal static EquipDesc GetTradeItem(CDAPPlayerTrade? p, bool status)
    {
        EquipDesc item = new EquipDesc();

        item.set_arch_id(p.archID);
        item.set_count((int)p.count);
        if (status)
        {
            item.set_status(p.status);
        }
        item.set_id(p.id);
        return item;
    }
}

public partial class IClientImpl
{
    private void HandlePlayerTrade(CDAPPlayerTrade? p, uint client)
    {
        switch (p.kind)
        {
        case PlayerTradeEvent.Initiate:
            gameServer.InitiateTrade(client, p.target);
            break;

        case PlayerTradeEvent.Terminate:
            gameServer.TerminateTrade(client, (TradeResult)p.reason);
            break;

        case PlayerTradeEvent.Accept:
            gameServer.AcceptTrade(client, p.accept);
            break;

        case PlayerTradeEvent.SetMoney:
            gameServer.SetTradeMoney(client, p.money);
            break;

        case PlayerTradeEvent.AddEquip:
            gameServer.AddTradeEquip(client, GetTradeItem(p, true));
            break;

        case PlayerTradeEvent.DelEquip:
            gameServer.DelTradeEquip(client, GetTradeItem(p, false));
            break;

        case PlayerTradeEvent.Request:
            gameServer.RequestTrade(client, p.target);
            break;

        case PlayerTradeEvent.StopRequest:
            gameServer.StopTradeRequest(p.target);
            break;
        }
    }

    private void HandleCommonPacket(CDAPacket? packet, uint client)
    {
        switch (packet.type)
        {
        case FLPACKET_COMMON_TRACTOROBJECTS:
            {
                CDAPTractorObjects p = (CDAPTractorObjects)packet;
                XTractorObjects info = new XTractorObjects();

                info.ship = p.ship;
                info.tractor = p.tractor;
                info.objects = p.objects;
                gameServer.TractorObjects(client, info);
            }
            break;

        case FLPACKET_COMMON_FIREWEAPON:
            {
                CDAPFireWeapon p = (CDAPFireWeapon)packet;
                XFireWeaponInfo info = new XFireWeaponInfo();

                info.@object = p.@object;
                info.target = new Vector(p.target.x, p.target.y, p.target.z);
                info.hpIds = p.hpIds;
                gameServer.FireWeapon(client, info);
            }
            break;

        case FLPACKET_COMMON_SET_WEAPON_GROUP:
            gameServer.SetWeaponGroup(client, ((CDAPSetWeaponGroup)packet).groups);
            break;

        case FLPACKET_COMMON_SET_VISITED_STATE:
            gameServer.SetVisitedState(client, ((CDAPSetVisitedState)packet).visits);
            break;

        case FLPACKET_COMMON_REQUEST_BEST_PATH:
            gameServer.RequestBestPath(client, ((CDAPRequestBestPath)packet).path);
            break;

        case FLPACKET_COMMON_REQUEST_PLAYER_STATS:
            gameServer.RequestPlayerStats(client);
            break;

        case FLPACKET_COMMON_POP_UP_DIALOG:
            gameServer.PopUpDialog(client, ((CDAPPopUpDialog)packet).button);
            break;

        case FLPACKET_COMMON_REQUEST_GROUP_POSITIONS:
            gameServer.RequestGroupPositions(client);
            break;

        case FLPACKET_COMMON_SET_MISSION_LOG:
            gameServer.SetMissionLog(client, ((CDAPSetMissionLog)packet).log);
            break;

        case FLPACKET_COMMON_SET_INTERFACE_STATE:
            gameServer.SetInterfaceState(client, ((CDAPSetInterfaceState)packet).state);
            break;

        case FLPACKET_COMMON_REQUEST_RANK_LEVEL:
            gameServer.RequestRankLevel(client);
            break;

        case FLPACKET_COMMON_PLAYER_TRADE:
            HandlePlayerTrade((CDAPPlayerTrade)packet, client);
            break;

        case FLPACKET_COMMON_SETTARGET:
            {
                CDAPSetTarget p = (CDAPSetTarget)packet;
                XSetTarget info = new XSetTarget();

                info.ship = p.ship;
                info.target = p.target;
                info.slot = p.slot;
                info.subObjID = p.subObjID;
                gameServer.SetTarget(client, info);
            }
            break;

        case FLPACKET_COMMON_CHATMSG:
            {
                CDAPChatMsg p = (CDAPChatMsg)packet;
                gameChatServer.SubmitChat(new CHAT_ID(client), p.dataSize, p.data, p.to, -1);
            }
            break;

        case FLPACKET_COMMON_ACTIVATEEQUIP:
            {
                CDAPActivateEquip p = (CDAPActivateEquip)packet;
                XActivateEquip info = new XActivateEquip();

                info.ship = p.ship;
                info.activate = p.activate;
                info.id = p.id;
                gameServer.ActivateEquip(client, info);
            }
            break;

        case FLPACKET_COMMON_ACTIVATECRUISE:
            {
                CDAPActivateCruise p = (CDAPActivateCruise)packet;
                XActivateCruise info = new XActivateCruise();

                info.ship = p.ship;
                info.activate = p.activate;
                info.disrupted = p.disrupted;
                gameServer.ActivateCruise(client, info);
            }
            break;

        case FLPACKET_COMMON_ACTIVATETHRUSTERS:
            {
                CDAPActivateThrusters p = (CDAPActivateThrusters)packet;
                XActivateThrusters info = new XActivateThrusters();

                info.ship = p.ship;
                info.activate = p.activate;
                gameServer.ActivateThrusters(client, info);
            }
            break;

        case FLPACKET_COMMON_GOTRADELANE:
            {
                CDAPGoTradelane p = (CDAPGoTradelane)packet;
                XGoTradelane info = new XGoTradelane();

                info.ship = p.ship;
                info.ring1 = p.ring1;
                info.ring2 = p.ring2;
                info.instant = p.instant;
                gameServer.GoTradelane(client, info);
            }
            break;

        case FLPACKET_COMMON_STOPTRADELANE:
            {
                CDAPStopTradelane p = (CDAPStopTradelane)packet;
                gameServer.StopTradelane(client, p.ship, p.ring1, p.ring2);
            }
            break;

        case FLPACKET_COMMON_JETTISONCARGO:
            {
                CDAPJettisonCargo p = (CDAPJettisonCargo)packet;
                XJettisonCargo info = new XJettisonCargo();

                info.ship = p.ship;
                info.slot = p.slot;
                info.count = p.count;
                gameServer.JettisonCargo(client, info);
            }
            break;

        case FLPACKET_COMMON_UPDATEOBJECT:
            {
                ref readonly UpdateObjectData data = ref ((CDAPUpdateObject)packet).data;
                SSPObjUpdateInfo info = new SSPObjUpdateInfo();

                info.pos = new Vector(data.pos.x, data.pos.y, data.pos.z);
                info.dir.W = data.dir.w;
                info.dir.X = data.dir.x;
                info.dir.Y = data.dir.y;
                info.dir.Z = data.dir.z;
                info.objID = data.objID;
                info.state = data.state;
                info.timestamp = data.timestamp;
                info.throttle = data.throttle;
                gameServer.SPObjUpdate(info, client);
            }
            break;
        }
    }

    private void HandleClientPacket(CDAPacket? packet, uint client)
    {
        switch (packet.type)
        {
        case FLPACKET_CLIENT_COMMCOMPLETE:
            {
                CDAPCommComplete p = (CDAPCommComplete)packet;
                gameServer.CommComplete(p.sender, p.receiver, p.line, (CommResult)p.result);
            }
            break;

        case FLPACKET_CLIENT_DOCK:
            gameServer.Dock(((CDAPDock)packet).value, client);
            break;

        case FLPACKET_CLIENT_MINEASTEROID:
            {
                CDAPMineAsteroid p = (CDAPMineAsteroid)packet;
                gameServer.MineAsteroid(p.systemID, new Vector(p.pos.x, p.pos.y, p.pos.z), p.crateID, p.lootID, p.count);
            }
            break;

        case FLPACKET_CLIENT_SETMANEUVER:
            {
                CDAPSetManeuver p = (CDAPSetManeuver)packet;
                XSetManeuver info = default;

                info.target = p.first;
                info.ship = p.second;
                info.maneuver = p.third;
                gameServer.SetManeuver(client, info);
            }
            break;

        case FLPACKET_CLIENT_REQSHIPARCH:
            gameServer.ReqShipArch(((CDAPReqShipArch)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQEQUIPMENT:
            {
                EquipDescList equipment = new EquipDescList();

                GetEquipment(equipment, (CDAPReqEquipment)packet);
                gameServer.ReqEquipment(equipment, client);
            }
            break;

        case FLPACKET_CLIENT_REQADDITEM:
            {
                CDAPReqAddItem p = (CDAPReqAddItem)packet;
                gameServer.ReqAddItem(p.goodID, p.hardpoint, p.count, p.status, p.mounted, client);
            }
            break;

        case FLPACKET_CLIENT_REQREMOVEITEM:
            {
                CDAPReqRemoveItem p = (CDAPReqRemoveItem)packet;
                gameServer.ReqRemoveItem((ushort)p.first, (int)p.second, client);
            }
            break;

        case FLPACKET_CLIENT_REQMODIFYITEM:
            {
                CDAPReqModifyItem p = (CDAPReqModifyItem)packet;
                gameServer.ReqModifyItem((ushort)p.slotID, p.hardpoint, p.count, p.status, p.mounted, client);
            }
            break;

        case FLPACKET_CLIENT_REQSETCASH:
            gameServer.ReqSetCash((int)((CDAPReqSetCash)packet).value, client);
            break;

        case FLPACKET_CLIENT_SAVEGAME:
            {
                CDAPSaveGame p = (CDAPSaveGame)packet;
                gameServer.SaveGame(p.id, p.description, client);
            }
            break;

        case FLPACKET_CLIENT_MISSIONSAVEB:
            gameServer.MissionSaveB(client, ((CDAPMissionSaveB)packet).value);
            break;

        case FLPACKET_CLIENT_REQCHANGECASH:
            gameServer.ReqChangeCash((int)((CDAPReqChangeCash)packet).value, client);
            break;

        case FLPACKET_CLIENT_LOGIN:
            {
                SLoginInfo data = ((CDAPLogin)packet).data;
                gameServer.Login(new SLoginInfo { account = FieldText(data.account, SLoginInfo.ACCOUNT_CHARS), newAccount = data.newAccount }, client);
            }
            break;

        case FLPACKET_CLIENT_REQUESTCHARINFO:
            gameServer.CharacterInfoReq(client, false);
            break;

        case FLPACKET_CLIENT_SKIP_AUTOSAVE:
            gameServer.CharacterSkipAutosave(client);
            break;

        case FLPACKET_CLIENT_SELECTCHARACTER:
            gameServer.CharacterSelect(((CDAPSelectCharacter)packet).id, client);
            break;

        case FLPACKET_CLIENT_CREATENEWCHAR:
            gameServer.CreateNewCharacter(((CDAPCreateNewChar)packet).data, client);
            break;

        case FLPACKET_CLIENT_DESTROYCHAR:
            gameServer.DestroyCharacter(((CDAPDestroyChar)packet).id, client);
            break;

        case FLPACKET_CLIENT_ENTERBASE:
            gameServer.BaseEnter(((CDAPEnterBase)packet).value, client);
            break;

        case FLPACKET_CLIENT_MUNCOLLISION:
            {
                CDAPMunCollision p = (CDAPMunCollision)packet;
                SSPMunitionCollisionInfo info = new SSPMunitionCollisionInfo();

                info.munition = p.munition;
                info.attacker = p.attacker;
                info.target = p.target;
                info.targetSubObj = p.subObj;
                gameServer.SPMunitionCollision(info, client);
            }
            break;

        case FLPACKET_CLIENT_MISSIONRESPONSE:
            {
                CDAPMissionResponse p = (CDAPMissionResponse)packet;
                gameServer.MissionResponse(p.id, p.kind, p.accepted, client);
            }
            break;

        case FLPACKET_CLIENT_GFSELECTOBJECT:
            gameServer.GFObjSelect(((CDAPGFSelectObject)packet).value, client);
            break;

        case FLPACKET_CLIENT_BADLANDSOBJCOLLISION:
            {
                CDAPBadLandsObjCollision p = (CDAPBadLandsObjCollision)packet;
                SSPBadLandsObjCollisionInfo info = default;

                info.mine = p.killer;
                info.@object = p.@object;
                gameServer.SPBadLandsObjCollision(info);
            }
            break;

        case FLPACKET_CLIENT_OBJCOLLISION:
            {
                CDAPObjCollision p = (CDAPObjCollision)packet;
                SSPObjCollisionInfo info = default;

                info.attacker = p.attacker;
                info.target = p.target;
                info.targetSubObj = p.subObj;
                info.damage = p.damage;
                gameServer.SPObjCollision(info);
            }
            break;

        case FLPACKET_CLIENT_EXITBASE:
            gameServer.BaseExit(((CDAPExitBase)packet).value, client);
            break;

        case FLPACKET_CLIENT_ENTERLOCATION:
            gameServer.LocationEnter(((CDAPEnterLocation)packet).value, client);
            break;

        case FLPACKET_CLIENT_EXITLOCATION:
            gameServer.LocationExit(((CDAPExitLocation)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTBASEINFO:
            {
                CDAPRequestBaseInfo p = (CDAPRequestBaseInfo)packet;
                gameServer.BaseInfoRequest(p.id, client, p.enter);
            }
            break;

        case FLPACKET_CLIENT_REQUESTLOCATIONINFO:
            {
                CDAPRequestLocationInfo p = (CDAPRequestLocationInfo)packet;
                gameServer.LocationInfoRequest(p.id, client, p.enter);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_EVENT:
            {
                CDAPRequestEvent p = (CDAPRequestEvent)packet;
                gameServer.RequestEvent(p.requestType, p.ship, p.target, p.param, p.noTimeout);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_CANCEL:
            {
                CDAPRequestCancel p = (CDAPRequestCancel)packet;
                gameServer.RequestCancel(p.requestType, p.ship, p.target, (uint)p.param);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_USE_ITEM:
            {
                CDAPRequestUseItem p = (CDAPRequestUseItem)packet;
                SSPUseItem info = default;

                info.ship = p.ship;
                info.id = p.id;
                info.count = p.count;
                gameServer.SPRequestUseItem(info, client);
            }
            break;

        case FLPACKET_CLIENT_REQINVINCIBILITY:
            {
                CDAPReqInvincibility p = (CDAPReqInvincibility)packet;
                gameServer.SPRequestInvincibility(p.ship, p.enable, (InvincibilityReason)p.reason, client);
            }
            break;

        case FLPACKET_CLIENT_CARGOSCAN:
            {
                CDAPCargoScan p = (CDAPCargoScan)packet;
                gameServer.SPScanCargo(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE:
            gameServer.SystemSwitchOutComplete(((CDAPSystemSwitchOutComplete)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTLAUNCH:
            gameServer.PlayerLaunch(((CDAPRequestLaunch)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTCREATESHIP:
            gameServer.RequestCreateShip(client);
            break;

        case FLPACKET_CLIENT_RTCDONE:
            gameServer.RTCDone(((CDAPRTCDone)packet).value);
            break;

        case FLPACKET_CLIENT_ABORT_MISSION:
            gameServer.AbortMission(client);
            break;

        case FLPACKET_CLIENT_LAUNCHCOMPLETE:
            {
                CDAPLaunchComplete p = (CDAPLaunchComplete)packet;
                gameServer.LaunchComplete(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_JUMPINCOMPLETE:
            {
                CDAPJumpInComplete p = (CDAPJumpInComplete)packet;
                gameServer.JumpInComplete(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_HAIL:
            {
                CDAPHail p = (CDAPHail)packet;
                gameServer.Hail(p.first, p.second, p.third);
            }
            break;

        case FLPACKET_CLIENT_REQCOLLISIONGROUPS:
            gameServer.ReqCollisionGroups(((CDAPReqCollisionGroups)packet).groups, client);
            break;

        case FLPACKET_CLIENT_REQHULLSTATUS:
            gameServer.ReqHullStatus(((CDAPReqHullStatus)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQDIFFICULTYSCALE:
            gameServer.ReqDifficultyScale(((CDAPReqDifficultyScale)packet).value, client);
            break;
        }
    }
}
