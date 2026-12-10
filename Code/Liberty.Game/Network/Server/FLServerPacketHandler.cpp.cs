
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
            list.equip.push_back(new EquipDesc());
            GetEquipDesc(list.equip.back(), item);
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

    internal static void HandlePlayerTrade(CDAPPlayerTrade? p, uint client)
    {
        switch (p.kind)
        {
        case PLAYERTRADE_INITIATE:
            g_pServer.InitiateTrade(client, p.target);
            break;

        case PLAYERTRADE_TERMINATE:
            g_pServer.TerminateTrade(client, (int)p.reason);
            break;

        case PLAYERTRADE_ACCEPT:
            g_pServer.AcceptTrade(client, p.accept);
            break;

        case PLAYERTRADE_SET_MONEY:
            g_pServer.SetTradeMoney(client, p.money);
            break;

        case PLAYERTRADE_ADD_EQUIP:
            g_pServer.AddTradeEquip(client, GetTradeItem(p, true));
            break;

        case PLAYERTRADE_DEL_EQUIP:
            g_pServer.DelTradeEquip(client, GetTradeItem(p, false));
            break;

        case PLAYERTRADE_REQUEST:
            g_pServer.RequestTrade(client, p.target);
            break;

        case PLAYERTRADE_STOP_REQUEST:
            g_pServer.StopTradeRequest(p.target);
            break;
        }
    }

    internal static void HandleCommonPacket(CDAPacket? packet, uint client)
    {
        switch (packet.type)
        {
        case FLPACKET_COMMON_TRACTOROBJECTS:
            {
                CDAPTractorObjects p = (CDAPTractorObjects)packet;
                XTractorObjects info = new XTractorObjects();

                info.ship = p.ship;
                info.tractor = p.tractor;
                info.objects.CopyFrom(p.objects);
                g_pServer.TractorObjects(client, info);
            }
            break;

        case FLPACKET_COMMON_FIREWEAPON:
            {
                CDAPFireWeapon p = (CDAPFireWeapon)packet;
                XFireWeaponInfo info = new XFireWeaponInfo();

                info.@object = p.@object;
                info.target = new Vector(p.target.x, p.target.y, p.target.z);
                info.hpIds.CopyFrom(p.hpIds);
                g_pServer.FireWeapon(client, info);
            }
            break;

        case FLPACKET_COMMON_SET_WEAPON_GROUP:
            g_pServer.SetWeaponGroup(client, ((CDAPSetWeaponGroup)packet).groups);
            break;

        case FLPACKET_COMMON_SET_VISITED_STATE:
            g_pServer.SetVisitedState(client, ((CDAPSetVisitedState)packet).visits);
            break;

        case FLPACKET_COMMON_REQUEST_BEST_PATH:
            g_pServer.RequestBestPath(client, ((CDAPRequestBestPath)packet).path);
            break;

        case FLPACKET_COMMON_REQUEST_PLAYER_STATS:
            g_pServer.RequestPlayerStats(client);
            break;

        case FLPACKET_COMMON_POP_UP_DIALOG:
            g_pServer.PopUpDialog(client, ((CDAPPopUpDialog)packet).button);
            break;

        case FLPACKET_COMMON_REQUEST_GROUP_POSITIONS:
            g_pServer.RequestGroupPositions(client);
            break;

        case FLPACKET_COMMON_SET_MISSION_LOG:
            g_pServer.SetMissionLog(client, ((CDAPSetMissionLog)packet).log);
            break;

        case FLPACKET_COMMON_SET_INTERFACE_STATE:
            g_pServer.SetInterfaceState(client, ((CDAPSetInterfaceState)packet).state);
            break;

        case FLPACKET_COMMON_REQUEST_RANK_LEVEL:
            g_pServer.RequestRankLevel(client);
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
                g_pServer.SetTarget(client, info);
            }
            break;

        case FLPACKET_COMMON_CHATMSG:
            {
                CDAPChatMsg p = (CDAPChatMsg)packet;
                g_pChatServer.SubmitChat(new CHAT_ID(client), p.dataSize, p.data, p.to, -1);
            }
            break;

        case FLPACKET_COMMON_ACTIVATEEQUIP:
            {
                CDAPActivateEquip p = (CDAPActivateEquip)packet;
                XActivateEquip info = new XActivateEquip();

                info.ship = p.ship;
                info.activate = p.activate;
                info.id = p.id;
                g_pServer.ActivateEquip(client, info);
            }
            break;

        case FLPACKET_COMMON_ACTIVATECRUISE:
            {
                CDAPActivateCruise p = (CDAPActivateCruise)packet;
                XActivateCruise info = new XActivateCruise();

                info.ship = p.ship;
                info.activate = p.activate;
                info.disrupted = p.disrupted;
                g_pServer.ActivateCruise(client, info);
            }
            break;

        case FLPACKET_COMMON_ACTIVATETHRUSTERS:
            {
                CDAPActivateThrusters p = (CDAPActivateThrusters)packet;
                XActivateThrusters info = new XActivateThrusters();

                info.ship = p.ship;
                info.activate = p.activate;
                g_pServer.ActivateThrusters(client, info);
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
                g_pServer.GoTradelane(client, info);
            }
            break;

        case FLPACKET_COMMON_STOPTRADELANE:
            {
                CDAPStopTradelane p = (CDAPStopTradelane)packet;
                g_pServer.StopTradelane(client, p.ship, p.ring1, p.ring2);
            }
            break;

        case FLPACKET_COMMON_JETTISONCARGO:
            {
                CDAPJettisonCargo p = (CDAPJettisonCargo)packet;
                XJettisonCargo info = new XJettisonCargo();

                info.ship = p.ship;
                info.slot = p.slot;
                info.count = p.count;
                g_pServer.JettisonCargo(client, info);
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
                g_pServer.SPObjUpdate(info, client);
            }
            break;
        }
    }

    internal static void HandleClientPacket(CDAPacket? packet, uint client)
    {
        switch (packet.type)
        {
        case FLPACKET_CLIENT_COMMCOMPLETE:
            {
                CDAPCommComplete p = (CDAPCommComplete)packet;
                g_pServer.CommComplete(p.sender, p.receiver, p.line, (CommResult)p.result);
            }
            break;

        case FLPACKET_CLIENT_DOCK:
            g_pServer.Dock(((CDAPDock)packet).value, client);
            break;

        case FLPACKET_CLIENT_MINEASTEROID:
            {
                CDAPMineAsteroid p = (CDAPMineAsteroid)packet;
                g_pServer.MineAsteroid(p.systemID, new Vector(p.pos.x, p.pos.y, p.pos.z), p.crateID, p.lootID, p.count);
            }
            break;

        case FLPACKET_CLIENT_SETMANEUVER:
            {
                CDAPSetManeuver p = (CDAPSetManeuver)packet;
                XSetManeuver info = default;

                info.target = p.first;
                info.ship = p.second;
                info.maneuver = p.third;
                g_pServer.SetManeuver(client, info);
            }
            break;

        case FLPACKET_CLIENT_REQSHIPARCH:
            g_pServer.ReqShipArch(((CDAPReqShipArch)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQEQUIPMENT:
            {
                EquipDescList equipment = new EquipDescList();

                GetEquipment(equipment, (CDAPReqEquipment)packet);
                g_pServer.ReqEquipment(equipment, client);
            }
            break;

        case FLPACKET_CLIENT_REQADDITEM:
            {
                CDAPReqAddItem p = (CDAPReqAddItem)packet;
                g_pServer.ReqAddItem(p.goodID, HardpointText(p.hardpoint), p.count, p.status, p.mounted, client);
            }
            break;

        case FLPACKET_CLIENT_REQREMOVEITEM:
            {
                CDAPReqRemoveItem p = (CDAPReqRemoveItem)packet;
                g_pServer.ReqRemoveItem((ushort)p.first, (int)p.second, client);
            }
            break;

        case FLPACKET_CLIENT_REQMODIFYITEM:
            {
                CDAPReqModifyItem p = (CDAPReqModifyItem)packet;
                g_pServer.ReqModifyItem((ushort)p.slotID, HardpointText(p.hardpoint), p.count, p.status, p.mounted, client);
            }
            break;

        case FLPACKET_CLIENT_REQSETCASH:
            g_pServer.ReqSetCash((int)((CDAPReqSetCash)packet).value, client);
            break;

        case FLPACKET_CLIENT_SAVEGAME:
            {
                CDAPSaveGame p = (CDAPSaveGame)packet;
                string? description = null;
                if (p.description != null)
                {
                    description = Text.FromWide(p.description);
                }
                g_pServer.SaveGame(p.id, description, client);
            }
            break;

        case FLPACKET_CLIENT_MISSIONSAVEB:
            g_pServer.MissionSaveB(client, ((CDAPMissionSaveB)packet).value);
            break;

        case FLPACKET_CLIENT_REQCHANGECASH:
            g_pServer.ReqChangeCash((int)((CDAPReqChangeCash)packet).value, client);
            break;

        case FLPACKET_CLIENT_LOGIN:
            {
                ref readonly SLoginData data = ref ((CDAPLogin)packet).data;
                SLoginInfo info = new SLoginInfo();

                wcsncpy(info.account, data.account, 40);
                info.newAccount = data.newAccount;
                info.account[39] = 0;
                g_pServer.Login(info, client);
            }
            break;

        case FLPACKET_CLIENT_REQUESTCHARINFO:
            g_pServer.CharacterInfoReq(client, false);
            break;

        case FLPACKET_CLIENT_SKIP_AUTOSAVE:
            g_pServer.CharacterSkipAutosave(client);
            break;

        case FLPACKET_CLIENT_SELECTCHARACTER:
            g_pServer.CharacterSelect(((CDAPSelectCharacter)packet).id, client);
            break;

        case FLPACKET_CLIENT_CREATENEWCHAR:
            g_pServer.CreateNewCharacter(((CDAPCreateNewChar)packet).data, client);
            break;

        case FLPACKET_CLIENT_DESTROYCHAR:
            g_pServer.DestroyCharacter(((CDAPDestroyChar)packet).id, client);
            break;

        case FLPACKET_CLIENT_ENTERBASE:
            g_pServer.BaseEnter(((CDAPEnterBase)packet).value, client);
            break;

        case FLPACKET_CLIENT_MUNCOLLISION:
            {
                CDAPMunCollision p = (CDAPMunCollision)packet;
                SSPMunitionCollisionInfo info = new SSPMunitionCollisionInfo();

                info.munition = p.munition;
                info.attacker = p.attacker;
                info.target = p.target;
                info.targetSubObj = p.subObj;
                g_pServer.SPMunitionCollision(info, client);
            }
            break;

        case FLPACKET_CLIENT_MISSIONRESPONSE:
            {
                CDAPMissionResponse p = (CDAPMissionResponse)packet;
                g_pServer.MissionResponse(p.id, p.kind, p.accepted, client);
            }
            break;

        case FLPACKET_CLIENT_GFSELECTOBJECT:
            g_pServer.GFObjSelect(((CDAPGFSelectObject)packet).value, client);
            break;

        case FLPACKET_CLIENT_BADLANDSOBJCOLLISION:
            {
                CDAPBadLandsObjCollision p = (CDAPBadLandsObjCollision)packet;
                SSPBadLandsObjCollisionInfo info = default;

                info.mine = p.killer;
                info.@object = p.@object;
                g_pServer.SPBadLandsObjCollision(info);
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
                g_pServer.SPObjCollision(info);
            }
            break;

        case FLPACKET_CLIENT_EXITBASE:
            g_pServer.BaseExit(((CDAPExitBase)packet).value, client);
            break;

        case FLPACKET_CLIENT_ENTERLOCATION:
            g_pServer.LocationEnter(((CDAPEnterLocation)packet).value, client);
            break;

        case FLPACKET_CLIENT_EXITLOCATION:
            g_pServer.LocationExit(((CDAPExitLocation)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTBASEINFO:
            {
                CDAPRequestBaseInfo p = (CDAPRequestBaseInfo)packet;
                g_pServer.BaseInfoRequest(p.id, client, p.enter);
            }
            break;

        case FLPACKET_CLIENT_REQUESTLOCATIONINFO:
            {
                CDAPRequestLocationInfo p = (CDAPRequestLocationInfo)packet;
                g_pServer.LocationInfoRequest(p.id, client, p.enter);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_EVENT:
            {
                CDAPRequestEvent p = (CDAPRequestEvent)packet;
                g_pServer.RequestEvent(p.requestType, p.ship, p.target, p.param, (uint)p.noTimeout);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_CANCEL:
            {
                CDAPRequestCancel p = (CDAPRequestCancel)packet;
                g_pServer.RequestCancel(p.requestType, p.ship, p.target, (uint)p.param);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_USE_ITEM:
            {
                CDAPRequestUseItem p = (CDAPRequestUseItem)packet;
                SSPUseItem info = default;

                info.ship = p.ship;
                info.id = p.id;
                info.count = p.count;
                g_pServer.SPRequestUseItem(info, client);
            }
            break;

        case FLPACKET_CLIENT_REQINVINCIBILITY:
            {
                CDAPReqInvincibility p = (CDAPReqInvincibility)packet;
                g_pServer.SPRequestInvincibility(p.ship, p.enable, (InvincibilityReason)p.reason, client);
            }
            break;

        case FLPACKET_CLIENT_CARGOSCAN:
            {
                CDAPCargoScan p = (CDAPCargoScan)packet;
                g_pServer.SPScanCargo(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE:
            g_pServer.SystemSwitchOutComplete(((CDAPSystemSwitchOutComplete)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTLAUNCH:
            g_pServer.PlayerLaunch(((CDAPRequestLaunch)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQUESTCREATESHIP:
            g_pServer.RequestCreateShip(client);
            break;

        case FLPACKET_CLIENT_RTCDONE:
            g_pServer.RTCDone(((CDAPRTCDone)packet).value);
            break;

        case FLPACKET_CLIENT_ABORT_MISSION:
            g_pServer.AbortMission(client);
            break;

        case FLPACKET_CLIENT_LAUNCHCOMPLETE:
            {
                CDAPLaunchComplete p = (CDAPLaunchComplete)packet;
                g_pServer.LaunchComplete(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_JUMPINCOMPLETE:
            {
                CDAPJumpInComplete p = (CDAPJumpInComplete)packet;
                g_pServer.JumpInComplete(p.first, p.second);
            }
            break;

        case FLPACKET_CLIENT_HAIL:
            {
                CDAPHail p = (CDAPHail)packet;
                g_pServer.Hail(p.first, p.second, p.third);
            }
            break;

        case FLPACKET_CLIENT_REQCOLLISIONGROUPS:
            g_pServer.ReqCollisionGroups(((CDAPReqCollisionGroups)packet).GetGroups(), client);
            break;

        case FLPACKET_CLIENT_REQHULLSTATUS:
            g_pServer.ReqHullStatus(((CDAPReqHullStatus)packet).value, client);
            break;

        case FLPACKET_CLIENT_REQDIFFICULTYSCALE:
            g_pServer.ReqDifficultyScale(((CDAPReqDifficultyScale)packet).value, client);
            break;
        }
    }

    private static void wcsncpy(global::System.Span<ushort> destination, global::System.ReadOnlySpan<ushort> source, int count)
    {
        int copied = 0;
        while (copied < count && source[copied] != 0)
        {
            destination[copied] = source[copied];
            copied++;
        }
        destination.Slice(copied, count - copied).Clear();
    }

    private static string? HardpointText(byte[]? hardpoint)
    {
        return hardpoint != null ? CRuntime.FromAnsi(hardpoint) : null;
    }
}
