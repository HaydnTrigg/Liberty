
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

        packet.Release();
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

        item.set_arch_id(p.unknown34);
        item.set_count((int)p.unknown38);
        if (status)
        {
            item.set_status(p.unknown3C);
        }
        item.set_id(p.unknown40);
        return item;
    }

    internal static void HandlePlayerTrade(CDAPPlayerTrade? p, uint client)
    {
        switch (p.unknown20)
        {
        case 0x01:
            g_pServer.InitiateTrade(client, p.unknown28);
            break;

        case 0x02:
            g_pServer.TerminateTrade(client, (int)p.unknown24);
            break;

        case 0x40:
            g_pServer.AcceptTrade(client, p.unknown30);
            break;

        case 0x04:
            g_pServer.SetTradeMoney(client, p.unknown2C);
            break;

        case 0x08:
            g_pServer.AddTradeEquip(client, GetTradeItem(p, true));
            break;

        case 0x10:
            g_pServer.DelTradeEquip(client, GetTradeItem(p, false));
            break;

        case 0x20:
            g_pServer.RequestTrade(client, p.unknown28);
            break;

        case 0x80:
            g_pServer.StopTradeRequest(p.unknown28);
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
                info.unknown04 = p.unknown24;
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
                info.unknown05 = p.unknown25;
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
                g_pServer.CommComplete(p.unknown20, p.unknown24, p.unknown28, (CommResult)p.unknown2C);
            }
            break;

        case FLPACKET_CLIENT_DBGDESTROYOBJECT:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 278,
                "FLPACKET_CLIENT_DBGDESTROYOBJECT encountered in Final Release mode");
            break;

        case FLPACKET_CLIENT_DBGRELOCATE_SHIP:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 282,
                "FLPACKET_CLIENT_DBGRELOCATE_SHIP encountered in Final Release mode");
            break;

        case FLPACKET_CLIENT_DBGCONSOLE:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 286,
                "FLPACKET_CLIENT_DBGCONSOLE encountered in release mode");
            break;

        case FLPACKET_CLIENT_DBGLOADSYSTEM:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 290,
                "FLPACKET_CLIENT_DBGLOADSYSTEM encountered in release mode");
            break;

        case FLPACKET_CLIENT_DBGFREESYSTEM:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 294,
                "FLPACKET_CLIENT_DBGFREESYSTEM encountered in release mode");
            break;

        case FLPACKET_CLIENT_DBGCREATESHIP:
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Network/Server/FLServerPacketHandler.cpp", 298,
                "FLPACKET_CLIENT_DBGCREATESHIP encountered in release mode");
            break;

        case FLPACKET_CLIENT_DOCK:
            g_pServer.Dock(((CDAPDock)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_MINEASTEROID:
            {
                CDAPMineAsteroid p = (CDAPMineAsteroid)packet;
                g_pServer.MineAsteroid(p.systemID, new Vector(p.pos.x, p.pos.y, p.pos.z), p.crateID, p.lootID, p.count, client);
            }
            break;

        case FLPACKET_CLIENT_SETMANEUVER:
            {
                CDAPSetManeuver p = (CDAPSetManeuver)packet;
                XSetManeuver info = default;

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown08 = p.unknown28;
                g_pServer.SetManeuver(client, info);
            }
            break;

        case FLPACKET_CLIENT_REQSHIPARCH:
            g_pServer.ReqShipArch(((CDAPReqShipArch)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_REQEQUIPMENT:
            {
                EquipDescList equipment = new EquipDescList();

                GetEquipment(equipment, (CDAPReqEquipment)packet);
                g_pServer.ReqEquipment(equipment, client);
            }
            break;

        case FLPACKET_CLIENT_REQCARGO:
            {
                EquipDescList cargo = new EquipDescList();

                GetEquipment(cargo, (CDAPReqCargo)packet);
                g_pServer.ReqCargo(cargo, client);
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
                g_pServer.ReqRemoveItem((ushort)p.unknown20, (int)p.unknown24, client);
            }
            break;

        case FLPACKET_CLIENT_REQMODIFYITEM:
            {
                CDAPReqModifyItem p = (CDAPReqModifyItem)packet;
                g_pServer.ReqModifyItem((ushort)p.slotID, HardpointText(p.hardpoint), p.count, p.status, p.mounted, client);
            }
            break;

        case FLPACKET_CLIENT_REQSETCASH:
            g_pServer.ReqSetCash((int)((CDAPReqSetCash)packet).unknown20, client);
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
            g_pServer.MissionSaveB(client, ((CDAPMissionSaveB)packet).unknown20);
            break;

        case FLPACKET_CLIENT_REQCHANGECASH:
            g_pServer.ReqChangeCash((int)((CDAPReqChangeCash)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_LOGIN:
            {
                ref readonly SLoginData data = ref ((CDAPLogin)packet).data;
                SLoginInfo info = new SLoginInfo();

                wcsncpy(info.account, data.account, 40);
                wcsncpy(info.unknownA0, data.unknown200, 16);
                info.unknownC0 = data.unknown400;
                info.account[39] = 0;
                info.unknownA0[15] = 0;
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

        case FLPACKET_CLIENT_REQUESTNEWCHARINFO:
            g_pServer.NewCharacterInfoReq(client);
            break;

        case FLPACKET_CLIENT_CREATENEWCHAR:
            g_pServer.CreateNewCharacter(((CDAPCreateNewChar)packet).data, client);
            break;

        case FLPACKET_CLIENT_DESTROYCHAR:
            g_pServer.DestroyCharacter(((CDAPDestroyChar)packet).id, client);
            break;

        case FLPACKET_CLIENT_ENTERBASE:
            g_pServer.BaseEnter(((CDAPEnterBase)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_MUNCOLLISION:
            {
                CDAPMunCollision p = (CDAPMunCollision)packet;
                SSPMunitionCollisionInfo info = new SSPMunitionCollisionInfo();

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown08 = p.unknown28;
                info.unknown0C = p.unknown2C;
                info.pos = new Vector(p.pos.x, p.pos.y, p.pos.z);
                g_pServer.SPMunitionCollision(info, client);
            }
            break;

        case FLPACKET_CLIENT_GFGOODBUY:
            {
                CDAPGFGoodBuy p = (CDAPGFGoodBuy)packet;
                SGFGoodBuyInfo info = default;

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown08 = p.unknown28;
                info.unknown0C = p.unknown2C;
                g_pServer.GFGoodBuy(info, client);
            }
            break;

        case FLPACKET_CLIENT_MISSIONRESPONSE:
            {
                CDAPMissionResponse p = (CDAPMissionResponse)packet;
                g_pServer.MissionResponse(p.unknown20, p.unknown24, p.unknown28, client);
            }
            break;

        case FLPACKET_CLIENT_GFGOODSELL:
            {
                CDAPGFGoodSell p = (CDAPGFGoodSell)packet;
                SGFGoodSellInfo info = default;

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown08 = p.unknown28;
                g_pServer.GFGoodSell(info, client);
            }
            break;

        case FLPACKET_CLIENT_GFGOODVAPORIZED:
            {
                CDAPGFGoodVaporized p = (CDAPGFGoodVaporized)packet;
                SGFGoodVaporizedInfo info = default;

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown08 = p.unknown28;
                g_pServer.GFGoodVaporized(info, client);
            }
            break;

        case FLPACKET_CLIENT_GFSELECTOBJECT:
            g_pServer.GFObjSelect(((CDAPGFSelectObject)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_BADLANDSOBJCOLLISION:
            {
                CDAPBadLandsObjCollision p = (CDAPBadLandsObjCollision)packet;
                SSPBadLandsObjCollisionInfo info = default;

                info.unknown00 = p.unknown28;
                info.unknown04 = p.unknown20;
                info.unknown08 = p.unknown24;
                g_pServer.SPBadLandsObjCollision(info, client);
            }
            break;

        case FLPACKET_CLIENT_OBJCOLLISION:
            {
                CDAPObjCollision p = (CDAPObjCollision)packet;
                SSPObjCollisionInfo info = default;

                info.unknown00 = p.unknown28;
                info.unknown04 = p.unknown2C;
                info.unknown08 = p.unknown20;
                info.unknown0C = p.unknown24;
                info.unknown10 = p.unknown30;
                g_pServer.SPObjCollision(info, client);
            }
            break;

        case FLPACKET_CLIENT_EXITBASE:
            g_pServer.BaseExit(((CDAPExitBase)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_ENTERLOCATION:
            g_pServer.LocationEnter(((CDAPEnterLocation)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_EXITLOCATION:
            g_pServer.LocationExit(((CDAPExitLocation)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_REQUESTBASEINFO:
            {
                CDAPRequestBaseInfo p = (CDAPRequestBaseInfo)packet;
                g_pServer.BaseInfoRequest(p.unknown20, client, p.unknown24);
            }
            break;

        case FLPACKET_CLIENT_REQUESTLOCATIONINFO:
            {
                CDAPRequestLocationInfo p = (CDAPRequestLocationInfo)packet;
                g_pServer.LocationInfoRequest(p.unknown20, client, p.unknown24);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_EVENT:
            {
                CDAPRequestEvent p = (CDAPRequestEvent)packet;
                g_pServer.RequestEvent(p.unknown20, p.unknown24, p.unknown28, p.unknown2C, (uint)p.unknown30, client);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_CANCEL:
            {
                CDAPRequestCancel p = (CDAPRequestCancel)packet;
                g_pServer.RequestCancel(p.unknown20, p.unknown24, p.unknown28, (uint)p.unknown2C, client);
            }
            break;

        case FLPACKET_CLIENT_REQUEST_USE_ITEM:
            {
                CDAPRequestUseItem p = (CDAPRequestUseItem)packet;
                SSPUseItem info = default;

                info.unknown00 = p.unknown20;
                info.unknown04 = p.unknown24;
                info.unknown06 = p.unknown26;
                g_pServer.SPRequestUseItem(info, client);
            }
            break;

        case FLPACKET_CLIENT_REQINVINCIBILITY:
            {
                CDAPReqInvincibility p = (CDAPReqInvincibility)packet;
                g_pServer.SPRequestInvincibility(p.unknown20, p.unknown25, (InvincibilityReason)p.unknown24, client);
            }
            break;

        case FLPACKET_CLIENT_CARGOSCAN:
            {
                CDAPCargoScan p = (CDAPCargoScan)packet;
                g_pServer.SPScanCargo(p.unknown20, p.unknown24, client);
            }
            break;

        case FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE:
            g_pServer.SystemSwitchOutComplete(((CDAPSystemSwitchOutComplete)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_REQUESTLAUNCH:
            g_pServer.PlayerLaunch(((CDAPRequestLaunch)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_REQUESTCREATESHIP:
            g_pServer.RequestCreateShip(client);
            break;

        case FLPACKET_CLIENT_INTERFACEITEMUSED:
            g_pServer.InterfaceItemUsed(client, ((CDAPInterfaceItemUsed)packet).unknown20);
            break;

        case FLPACKET_CLIENT_RTCDONE:
            g_pServer.RTCDone(client, ((CDAPRTCDone)packet).unknown20);
            break;

        case FLPACKET_CLIENT_ABORT_MISSION:
            g_pServer.AbortMission(client, ((CDAPAbortMission)packet).unknown20);
            break;

        case FLPACKET_CLIENT_LAUNCHCOMPLETE:
            {
                CDAPLaunchComplete p = (CDAPLaunchComplete)packet;
                g_pServer.LaunchComplete(p.unknown20, p.unknown24);
            }
            break;

        case FLPACKET_CLIENT_JUMPINCOMPLETE:
            {
                CDAPJumpInComplete p = (CDAPJumpInComplete)packet;
                g_pServer.JumpInComplete(p.unknown20, p.unknown24);
            }
            break;

        case FLPACKET_CLIENT_HAIL:
            {
                CDAPHail p = (CDAPHail)packet;
                g_pServer.Hail(p.unknown20, p.unknown24, p.unknown28);
            }
            break;

        case FLPACKET_CLIENT_REQCOLLISIONGROUPS:
            g_pServer.ReqCollisionGroups(((CDAPReqCollisionGroups)packet).GetGroups(), client);
            break;

        case FLPACKET_CLIENT_REQHULLSTATUS:
            g_pServer.ReqHullStatus(((CDAPReqHullStatus)packet).unknown20, client);
            break;

        case FLPACKET_CLIENT_REQDIFFICULTYSCALE:
            g_pServer.ReqDifficultyScale(((CDAPReqDifficultyScale)packet).unknown20, client);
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
