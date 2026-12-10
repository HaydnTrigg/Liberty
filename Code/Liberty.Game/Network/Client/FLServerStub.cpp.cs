
namespace Liberty.Game.Network.Client;
using static Liberty.Game.Network.Client.FLServerStub_cpp;

public partial class IServerImpl
{
    public override uint GetServerID()
    {
        return 0;
    }

    public override string? GetServerSig()
    {
        return "";
    }

    public void GetServerStats(ServerStats arg0)
    {
    }

    public override void FireWeapon(uint arg0, XFireWeaponInfo info)
    {
        if (NewPacket<CDAPFireWeapon>(factory, FLPACKET_COMMON_FIREWEAPON) is CDAPFireWeapon packet)
        {
            packet.@object = info.@object;
            packet.target = new PacketVector(info.target.X, info.target.Y, info.target.Z);
            packet.hpIds.CopyFrom(info.hpIds);
            PushToServer(packet);
        }
    }

    public override void ActivateEquip(uint arg0, XActivateEquip info)
    {
        if (NewPacket<CDAPActivateEquip>(factory, FLPACKET_COMMON_ACTIVATEEQUIP) is CDAPActivateEquip packet)
        {
            packet.ship = info.ship;
            packet.id = info.id;
            packet.activate = info.activate;
            PushToServer(packet);
        }
    }

    public override void ActivateCruise(uint arg0, XActivateCruise info)
    {
        if (NewPacket<CDAPActivateCruise>(factory, FLPACKET_COMMON_ACTIVATECRUISE) is CDAPActivateCruise packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            packet.unknown25 = info.unknown05;
            PushToServer(packet);
        }
    }

    public override void ActivateThrusters(uint arg0, XActivateThrusters info)
    {
        if (NewPacket<CDAPActivateThrusters>(factory, FLPACKET_COMMON_ACTIVATETHRUSTERS) is CDAPActivateThrusters packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            PushToServer(packet);
        }
    }

    public override void SetTarget(uint arg0, XSetTarget info)
    {
        if (NewPacket<CDAPSetTarget>(factory, FLPACKET_COMMON_SETTARGET) is CDAPSetTarget packet)
        {
            packet.ship = info.ship;
            packet.target = info.target;
            packet.slot = info.slot;
            packet.subObjID = info.subObjID;
            PushToServer(packet);
        }
    }

    public override void TractorObjects(uint arg0, XTractorObjects info)
    {
        if (NewPacket<CDAPTractorObjects>(factory, FLPACKET_COMMON_TRACTOROBJECTS) is CDAPTractorObjects packet)
        {
            packet.ship = info.ship;
            packet.unknown24 = info.unknown04;
            packet.objects.CopyFrom(info.objects);
            PushToServer(packet);
        }
    }

    public override void GoTradelane(uint arg0, XGoTradelane info)
    {
        if (NewPacket<CDAPGoTradelane>(factory, FLPACKET_COMMON_GOTRADELANE) is CDAPGoTradelane packet)
        {
            packet.ship = info.ship;
            packet.ring1 = info.ring1;
            packet.ring2 = info.ring2;
            packet.instant = info.instant;
            PushToServer(packet);
        }
    }

    public override void StopTradelane(uint arg0, uint ship, uint ring1, uint ring2)
    {
        if (NewPacket<CDAPStopTradelane>(factory, FLPACKET_COMMON_STOPTRADELANE) is CDAPStopTradelane packet)
        {
            packet.ship = ship;
            packet.ring1 = ring1;
            packet.ring2 = ring2;
            PushToServer(packet);
        }
    }

    public override void JettisonCargo(uint arg0, XJettisonCargo info)
    {
        if (NewPacket<CDAPJettisonCargo>(factory, FLPACKET_COMMON_JETTISONCARGO) is CDAPJettisonCargo packet)
        {
            packet.ship = info.ship;
            packet.slot = info.slot;
            packet.count = info.count;
            PushToServer(packet);
        }
    }

    public override void SetManeuver(uint arg0, in XSetManeuver info)
    {
        if (NewPacket<CDAPSetManeuver>(factory, FLPACKET_CLIENT_SETMANEUVER) is CDAPSetManeuver packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            PushToServer(packet);
        }
    }

    public override void SPObjUpdate(SSPObjUpdateInfo info, uint arg1)
    {
        if (NewPacket<CDAPUpdateObject>(factory, FLPACKET_COMMON_UPDATEOBJECT) is CDAPUpdateObject packet)
        {
            packet.data.state = info.state;
            packet.data.objID = info.objID;
            packet.data.pos = new PacketVector(info.pos.X, info.pos.Y, info.pos.Z);
            packet.data.dir = new PacketQuaternion(info.dir.W, info.dir.X, info.dir.Y, info.dir.Z);
            packet.data.timestamp = (float)info.timestamp;
            packet.data.throttle = info.throttle;
            PushToServer(packet);
        }
    }

    public override void SPMunitionCollision(SSPMunitionCollisionInfo info, uint arg1)
    {
        if (NewPacket<CDAPMunCollision>(factory, FLPACKET_CLIENT_MUNCOLLISION) is CDAPMunCollision packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            packet.unknown2C = info.unknown0C;
            packet.pos = new PacketVector(info.pos.X, info.pos.Y, info.pos.Z);
            PushToServer(packet);
        }
    }

    public override void SPBadLandsObjCollision(in SSPBadLandsObjCollisionInfo info, uint arg1)
    {
        if (NewPacket<CDAPBadLandsObjCollision>(factory, FLPACKET_CLIENT_BADLANDSOBJCOLLISION) is CDAPBadLandsObjCollision packet)
        {
            packet.unknown28 = info.unknown00;
            packet.unknown20 = info.unknown04;
            packet.unknown24 = info.unknown08;
            PushToServer(packet);
        }
    }

    public override void SPObjCollision(in SSPObjCollisionInfo info, uint arg1)
    {
        if (NewPacket<CDAPObjCollision>(factory, FLPACKET_CLIENT_OBJCOLLISION) is CDAPObjCollision packet)
        {
            packet.unknown28 = info.unknown00;
            packet.unknown2C = (ushort)info.unknown04;
            packet.unknown20 = info.unknown08;
            packet.unknown24 = info.unknown0C;
            packet.unknown30 = info.unknown10;
            PushToServer(packet);
        }
    }

    public override void SPRequestUseItem(in SSPUseItem info, uint arg1)
    {
        if (NewPacket<CDAPRequestUseItem>(factory, FLPACKET_CLIENT_REQUEST_USE_ITEM) is CDAPRequestUseItem packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown26 = info.unknown06;
            PushToServer(packet);
        }
    }

    public override void SPRequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint arg3)
    {
        if (NewPacket<CDAPReqInvincibility>(factory, FLPACKET_CLIENT_REQINVINCIBILITY) is CDAPReqInvincibility packet)
        {
            packet.unknown20 = ship;
            packet.unknown24 = (byte)reason;
            packet.unknown25 = enable;
            PushToServer(packet);
        }
    }

    public override void SPScanCargo(uint value1, uint value2, uint arg2)
    {
        if (NewPacket<CDAPCargoScan>(factory, FLPACKET_CLIENT_CARGOSCAN) is CDAPCargoScan packet)
        {
            packet.unknown20 = value1;
            packet.unknown24 = value2;
            PushToServer(packet);
        }
    }

    public override void MineAsteroid(uint system_id, in Vector pos, uint crate_id, uint loot_id, uint count, uint arg5)
    {
        if (NewPacket<CDAPMineAsteroid>(factory, FLPACKET_CLIENT_MINEASTEROID) is CDAPMineAsteroid packet)
        {
            packet.systemID = system_id;
            packet.pos = new PacketVector(pos.X, pos.Y, pos.Z);
            packet.crateID = crate_id;
            packet.lootID = loot_id;
            packet.count = count;
            PushToServer(packet);
        }
    }

    public override void ReqHullStatus(float status, uint arg1)
    {
        if (NewPacket<CDAPReqHullStatus>(factory, FLPACKET_CLIENT_REQHULLSTATUS) is CDAPReqHullStatus packet)
        {
            packet.unknown20 = status;
            PushToServer(packet);
        }
    }

    public override void ReqCollisionGroups(StdList<CollisionGroupDesc> groups, uint arg1)
    {
        if (NewPacket<CDAPReqCollisionGroups>(factory, FLPACKET_CLIENT_REQCOLLISIONGROUPS) is CDAPReqCollisionGroups packet)
        {
            packet.SetGroups(groups);
            PushToServer(packet);
        }
    }

    public override void ReqDifficultyScale(float scale, uint arg1)
    {
        if (NewPacket<CDAPReqDifficultyScale>(factory, FLPACKET_CLIENT_REQDIFFICULTYSCALE) is CDAPReqDifficultyScale packet)
        {
            packet.unknown20 = scale;
            PushToServer(packet);
        }
    }

    public override void Login(SLoginInfo info, uint arg1)
    {
        if (NewPacket<CDAPLogin>(factory, FLPACKET_CLIENT_LOGIN) is CDAPLogin packet)
        {
            CopyString(packet.data.account, info.account);
            CopyString(packet.data.unknown200, info.unknownA0);
            packet.data.unknown400 = info.unknownC0;
            PushToServer(packet);
        }
    }

    public override void CharacterInfoReq(uint arg0, bool arg1)
    {
        if (NewPacket<CDAPRequestCharInfo>(factory, FLPACKET_CLIENT_REQUESTCHARINFO) is CDAPRequestCharInfo packet)
        {
            PushToServer(packet);
        }
    }

    public override void CharacterSelect(in CHARACTER_ID id, uint arg1)
    {
        if (NewPacket<CDAPSelectCharacter>(factory, FLPACKET_CLIENT_SELECTCHARACTER) is CDAPSelectCharacter packet)
        {
            packet.id = id;
            PushToServer(packet);
        }
    }

    public override void NewCharacterInfoReq(uint arg0)
    {
        if (NewPacket<CDAPRequestNewCharInfo>(factory, FLPACKET_CLIENT_REQUESTNEWCHARINFO) is CDAPRequestNewCharInfo packet)
        {
            PushToServer(packet);
        }
    }

    public override void CreateNewCharacter(in SCreateCharacterInfo info, uint arg1)
    {
        if (NewPacket<CDAPCreateNewChar>(factory, FLPACKET_CLIENT_CREATENEWCHAR) is CDAPCreateNewChar packet)
        {
            packet.data.nickName = info.nickName;
            packet.data.@base = info.@base;
            packet.data.package = info.package;
            packet.data.pilot = info.pilot;
            CopyString(packet.data.name, info.name);
            PushToServer(packet);
        }
    }

    public override void DestroyCharacter(in CHARACTER_ID id, uint arg1)
    {
        if (NewPacket<CDAPDestroyChar>(factory, FLPACKET_CLIENT_DESTROYCHAR) is CDAPDestroyChar packet)
        {
            packet.id = id;
            PushToServer(packet);
        }
    }

    public override void CharacterSkipAutosave(uint arg0)
    {
        if (NewPacket<CDAPSkipAutosave>(factory, FLPACKET_CLIENT_SKIP_AUTOSAVE) is CDAPSkipAutosave packet)
        {
            PushToServer(packet);
        }
    }

    public override void SaveGame(in CHARACTER_ID id, string? description, uint arg2)
    {
        if (NewPacket<CDAPSaveGame>(factory, FLPACKET_CLIENT_SAVEGAME) is CDAPSaveGame packet)
        {
            packet.id = id;
            if (description != null)
            {
                packet.SetDescription(description, (uint)(description.Length + 1));
            }
            PushToServer(packet);
        }
    }

    public override void MissionSaveB(uint arg0, uint value)
    {
        if (NewPacket<CDAPMissionSaveB>(factory, FLPACKET_CLIENT_MISSIONSAVEB) is CDAPMissionSaveB packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void ReqShipArch(uint arch_id, uint arg1)
    {
        if (NewPacket<CDAPReqShipArch>(factory, FLPACKET_CLIENT_REQSHIPARCH) is CDAPReqShipArch packet)
        {
            packet.unknown20 = arch_id;
            PushToServer(packet);
        }
    }

    public override void ReqEquipment(EquipDescList equipment, uint arg1)
    {
        if (NewPacket<CDAPReqEquipment>(factory, FLPACKET_CLIENT_REQEQUIPMENT) is CDAPReqEquipment packet)
        {
            GetPacketItems(equipment, packet.equipment);
            PushToServer(packet);
        }
    }

    public override void ReqCargo(EquipDescList cargo, uint arg1)
    {
        if (NewPacket<CDAPReqCargo>(factory, FLPACKET_CLIENT_REQCARGO) is CDAPReqCargo packet)
        {
            GetPacketItems(cargo, packet.equipment);
            PushToServer(packet);
        }
    }

    public override void ReqAddItem(uint good_id, string? hardpoint, int count, float status, bool mounted, uint arg5)
    {
        if (NewPacket<CDAPReqAddItem>(factory, FLPACKET_CLIENT_REQADDITEM) is CDAPReqAddItem packet)
        {
            packet.goodID = good_id;
            packet.count = count;
            packet.status = status;
            packet.mounted = mounted;
            if (hardpoint != null)
            {
                packet.SetHardpoint(hardpoint, (uint)(hardpoint.Length + 1));
            }
            PushToServer(packet);
        }
    }

    public override void ReqRemoveItem(ushort slot_id, int count, uint arg2)
    {
        if (NewPacket<CDAPReqRemoveItem>(factory, FLPACKET_CLIENT_REQREMOVEITEM) is CDAPReqRemoveItem packet)
        {
            packet.unknown20 = slot_id;
            packet.unknown24 = (uint)count;
            PushToServer(packet);
        }
    }

    public override void ReqModifyItem(ushort slot_id, string? hardpoint, int count, float status, bool mounted, uint arg5)
    {
        if (NewPacket<CDAPReqModifyItem>(factory, FLPACKET_CLIENT_REQMODIFYITEM) is CDAPReqModifyItem packet)
        {
            packet.slotID = slot_id;
            packet.count = count;
            packet.status = status;
            packet.mounted = mounted;
            if (hardpoint != null)
            {
                packet.SetHardpoint(hardpoint, (uint)(hardpoint.Length + 1));
            }
            PushToServer(packet);
        }
    }

    public override void ReqSetCash(int cash, uint arg1)
    {
        if (NewPacket<CDAPReqSetCash>(factory, FLPACKET_CLIENT_REQSETCASH) is CDAPReqSetCash packet)
        {
            packet.unknown20 = (uint)cash;
            PushToServer(packet);
        }
    }

    public override void ReqChangeCash(int delta, uint arg1)
    {
        if (NewPacket<CDAPReqChangeCash>(factory, FLPACKET_CLIENT_REQCHANGECASH) is CDAPReqChangeCash packet)
        {
            packet.unknown20 = (uint)delta;
            PushToServer(packet);
        }
    }

    public override void BaseEnter(uint base_id, uint arg1)
    {
        if (NewPacket<CDAPEnterBase>(factory, FLPACKET_CLIENT_ENTERBASE) is CDAPEnterBase packet)
        {
            packet.unknown20 = base_id;
            PushToServer(packet);
        }
    }

    public override void BaseExit(uint base_id, uint arg1)
    {
        if (NewPacket<CDAPExitBase>(factory, FLPACKET_CLIENT_EXITBASE) is CDAPExitBase packet)
        {
            packet.unknown20 = base_id;
            PushToServer(packet);
        }
    }

    public override void LocationEnter(uint location_id, uint arg1)
    {
        if (NewPacket<CDAPEnterLocation>(factory, FLPACKET_CLIENT_ENTERLOCATION) is CDAPEnterLocation packet)
        {
            packet.unknown20 = location_id;
            PushToServer(packet);
        }
    }

    public override void LocationExit(uint location_id, uint arg1)
    {
        if (NewPacket<CDAPExitLocation>(factory, FLPACKET_CLIENT_EXITLOCATION) is CDAPExitLocation packet)
        {
            packet.unknown20 = location_id;
            PushToServer(packet);
        }
    }

    public override void BaseInfoRequest(uint base_id, uint arg1, bool value)
    {
        if (NewPacket<CDAPRequestBaseInfo>(factory, FLPACKET_CLIENT_REQUESTBASEINFO) is CDAPRequestBaseInfo packet)
        {
            packet.unknown20 = base_id;
            packet.unknown24 = value;
            PushToServer(packet);
        }
    }

    public override void LocationInfoRequest(uint location_id, uint arg1, bool value)
    {
        if (NewPacket<CDAPRequestLocationInfo>(factory, FLPACKET_CLIENT_REQUESTLOCATIONINFO) is CDAPRequestLocationInfo packet)
        {
            packet.unknown20 = location_id;
            packet.unknown24 = value;
            PushToServer(packet);
        }
    }

    public override void Dock(uint value, uint arg1)
    {
        if (NewPacket<CDAPDock>(factory, FLPACKET_CLIENT_DOCK) is CDAPDock packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void RequestCreateShip(uint arg0)
    {
        if (NewPacket<CDAPRequestCreateShip>(factory, FLPACKET_CLIENT_REQUESTCREATESHIP) is CDAPRequestCreateShip packet)
        {
            PushToServer(packet);
        }
    }

    public override void PlayerLaunch(uint ship, uint arg1)
    {
        if (NewPacket<CDAPRequestLaunch>(factory, FLPACKET_CLIENT_REQUESTLAUNCH) is CDAPRequestLaunch packet)
        {
            packet.unknown20 = ship;
            PushToServer(packet);
        }
    }

    public override void LaunchComplete(uint base_id, uint ship)
    {
        if (NewPacket<CDAPLaunchComplete>(factory, FLPACKET_CLIENT_LAUNCHCOMPLETE) is CDAPLaunchComplete packet)
        {
            packet.unknown20 = base_id;
            packet.unknown24 = ship;
            PushToServer(packet);
        }
    }

    public override void SystemSwitchOutComplete(uint ship, uint arg1)
    {
        if (NewPacket<CDAPSystemSwitchOutComplete>(factory, FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE) is CDAPSystemSwitchOutComplete packet)
        {
            packet.unknown20 = ship;
            PushToServer(packet);
        }
    }

    public override void JumpInComplete(uint system_id, uint ship)
    {
        if (NewPacket<CDAPJumpInComplete>(factory, FLPACKET_CLIENT_JUMPINCOMPLETE) is CDAPJumpInComplete packet)
        {
            packet.unknown20 = system_id;
            packet.unknown24 = ship;
            PushToServer(packet);
        }
    }

    public override void GFObjSelect(uint value, uint arg1)
    {
        if (NewPacket<CDAPGFSelectObject>(factory, FLPACKET_CLIENT_GFSELECTOBJECT) is CDAPGFSelectObject packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void GFGoodBuy(in SGFGoodBuyInfo info, uint arg1)
    {
        if (NewPacket<CDAPGFGoodBuy>(factory, FLPACKET_CLIENT_GFGOODBUY) is CDAPGFGoodBuy packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            packet.unknown2C = info.unknown0C;
            PushToServer(packet);
        }
    }

    public override void GFGoodSell(in SGFGoodSellInfo info, uint arg1)
    {
        if (NewPacket<CDAPGFGoodSell>(factory, FLPACKET_CLIENT_GFGOODSELL) is CDAPGFGoodSell packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            PushToServer(packet);
        }
    }

    public override void GFGoodVaporized(in SGFGoodVaporizedInfo info, uint arg1)
    {
        if (NewPacket<CDAPGFGoodVaporized>(factory, FLPACKET_CLIENT_GFGOODVAPORIZED) is CDAPGFGoodVaporized packet)
        {
            packet.unknown20 = info.unknown00;
            packet.unknown24 = info.unknown04;
            packet.unknown28 = info.unknown08;
            PushToServer(packet);
        }
    }

    public override void MissionResponse(uint value1, uint value2, bool value3, uint arg3)
    {
        if (NewPacket<CDAPMissionResponse>(factory, FLPACKET_CLIENT_MISSIONRESPONSE) is CDAPMissionResponse packet)
        {
            packet.unknown20 = value1;
            packet.unknown24 = value2;
            packet.unknown28 = value3;
            PushToServer(packet);
        }
    }

    public override void AbortMission(uint arg0, uint value)
    {
        if (NewPacket<CDAPAbortMission>(factory, FLPACKET_CLIENT_ABORT_MISSION) is CDAPAbortMission packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void RequestEvent(int type, uint ship, uint target, uint value1, uint value2, uint arg5)
    {
        if (NewPacket<CDAPRequestEvent>(factory, FLPACKET_CLIENT_REQUEST_EVENT) is CDAPRequestEvent packet)
        {
            packet.unknown20 = (byte)type;
            packet.unknown24 = ship;
            packet.unknown28 = target;
            packet.unknown2C = value1;
            packet.unknown30 = (sbyte)value2;
            PushToServer(packet);
        }
    }

    public override void RequestCancel(int type, uint ship, uint value1, uint value2, uint arg4)
    {
        if (NewPacket<CDAPRequestCancel>(factory, FLPACKET_CLIENT_REQUEST_CANCEL) is CDAPRequestCancel packet)
        {
            packet.unknown20 = (byte)type;
            packet.unknown24 = ship;
            packet.unknown28 = value1;
            packet.unknown2C = (sbyte)value2;
            PushToServer(packet);
        }
    }

    public override void Hail(uint value1, uint value2, uint value3)
    {
        if (NewPacket<CDAPHail>(factory, FLPACKET_CLIENT_HAIL) is CDAPHail packet)
        {
            packet.unknown20 = value1;
            packet.unknown24 = value2;
            packet.unknown28 = value3;
            PushToServer(packet);
        }
    }

    public override void CommComplete(uint value1, uint value2, uint value3, CommResult result)
    {
        if (NewPacket<CDAPCommComplete>(factory, FLPACKET_CLIENT_COMMCOMPLETE) is CDAPCommComplete packet)
        {
            packet.unknown20 = value1;
            packet.unknown24 = value2;
            packet.unknown28 = value3;
            packet.unknown2C = (uint)result;
            PushToServer(packet);
        }
    }

    public override void InterfaceItemUsed(uint arg0, uint value)
    {
        if (NewPacket<CDAPInterfaceItemUsed>(factory, FLPACKET_CLIENT_INTERFACEITEMUSED) is CDAPInterfaceItemUsed packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void RTCDone(uint arg0, uint value)
    {
        if (NewPacket<CDAPRTCDone>(factory, FLPACKET_CLIENT_RTCDONE) is CDAPRTCDone packet)
        {
            packet.unknown20 = value;
            PushToServer(packet);
        }
    }

    public override void PopUpDialog(uint arg0, uint button)
    {
        if (NewPacket<CDAPPopUpDialog>(factory, FLPACKET_COMMON_POP_UP_DIALOG) is CDAPPopUpDialog packet)
        {
            packet.button = button;
            PushToServer(packet);
        }
    }

    public override void SetWeaponGroup(uint arg0, string groups)
    {
        if (NewPacket<CDAPSetWeaponGroup>(factory, FLPACKET_COMMON_SET_WEAPON_GROUP) is CDAPSetWeaponGroup packet)
        {
            packet.groups = groups;
            PushToServer(packet);
        }
    }

    public override void SetVisitedState(uint arg0, StdVector<VisitEntry> visits)
    {
        if (NewPacket<CDAPSetVisitedState>(factory, FLPACKET_COMMON_SET_VISITED_STATE) is CDAPSetVisitedState packet)
        {
            packet.visits.CopyFrom(visits);
            PushToServer(packet);
        }
    }

    public override void RequestBestPath(uint arg0, BestPath request)
    {
        if (NewPacket<CDAPRequestBestPath>(factory, FLPACKET_COMMON_REQUEST_BEST_PATH) is CDAPRequestBestPath packet)
        {
            packet.path.CopyFrom(request);
            PushToServer(packet);
        }
    }

    public override void RequestPlayerStats(uint arg0)
    {
        if (NewPacket<CDAPRequestPlayerStats>(factory, FLPACKET_COMMON_REQUEST_PLAYER_STATS) is CDAPRequestPlayerStats packet)
        {
            PushToServer(packet);
        }
    }

    public override void RequestGroupPositions(uint arg0)
    {
        if (NewPacket<CDAPRequestGroupPositions>(factory, FLPACKET_COMMON_REQUEST_GROUP_POSITIONS) is CDAPRequestGroupPositions packet)
        {
            PushToServer(packet);
        }
    }

    public override void SetMissionLog(uint arg0, MissionLogData log)
    {
        if (NewPacket<CDAPSetMissionLog>(factory, FLPACKET_COMMON_SET_MISSION_LOG) is CDAPSetMissionLog packet)
        {
            packet.log.CopyFrom(log);
            PushToServer(packet);
        }
    }

    public override void SetInterfaceState(uint arg0, int state)
    {
        if (NewPacket<CDAPSetInterfaceState>(factory, FLPACKET_COMMON_SET_INTERFACE_STATE) is CDAPSetInterfaceState packet)
        {
            packet.state = state;
            PushToServer(packet);
        }
    }

    public override void RequestRankLevel(uint arg0)
    {
        if (NewPacket<CDAPRequestRankLevel>(factory, FLPACKET_COMMON_REQUEST_RANK_LEVEL) is CDAPRequestRankLevel packet)
        {
            PushToServer(packet);
        }
    }

    public override void InitiateTrade(uint arg0, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_INITIATE;
            packet.unknown28 = target;
            PushToServer(packet);
        }
    }

    public override void TerminateTrade(uint arg0, int accepted)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_TERMINATE;
            packet.unknown24 = (uint)accepted;
            PushToServer(packet);
        }
    }

    public override void AcceptTrade(uint arg0, bool accept)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_ACCEPT;
            packet.unknown30 = accept;
            PushToServer(packet);
        }
    }

    public override void SetTradeMoney(uint arg0, uint money)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_SET_MONEY;
            packet.unknown2C = money;
            PushToServer(packet);
        }
    }

    public override void AddTradeEquip(uint arg0, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_ADD_EQUIP;
            packet.unknown34 = item.get_arch_id();
            packet.unknown38 = (uint)item.get_count();
            packet.unknown3C = item.status;
            packet.unknown40 = item.get_id();
            PushToServer(packet);
        }
    }

    public override void DelTradeEquip(uint arg0, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_DEL_EQUIP;
            packet.unknown34 = item.get_arch_id();
            packet.unknown38 = (uint)item.get_count();
            packet.unknown40 = item.get_id();
            PushToServer(packet);
        }
    }

    public override void RequestTrade(uint arg0, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_REQUEST;
            packet.unknown28 = target;
            PushToServer(packet);
        }
    }

    public override void StopTradeRequest(uint client)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.unknown20 = PLAYERTRADE_STOP_REQUEST;
            packet.unknown28 = client;
            PushToServer(packet);
        }
    }

    public virtual void SubmitChat(CHAT_ID arg0, uint size, object? rdl, CHAT_ID to, int arg4)
    {
        if (NewPacket<CDAPChatMsg>(factory, FLPACKET_COMMON_CHATMSG) is CDAPChatMsg packet)
        {
            packet.SetData((byte[]?)rdl, size);
            packet.to = to;
            PushToServer(packet);
        }
    }
}

internal static partial class FLServerStub_cpp
{
    internal static void CopyString(global::System.Span<ushort> to, global::System.ReadOnlySpan<ushort> from)
    {
        global::System.Diagnostics.Debug.Assert(to.Length >= from.Length);
        int i = 0;
        for (; i < from.Length - 1 && from[i] != 0; i++)
        {
            to[i] = from[i];
        }
        to[i] = 0;
    }

    internal static void GetPacketItems(EquipDescList list, PacketEquipList items)
    {
        foreach (EquipDesc desc in list.equip)
        {
            items.Add(NewPacketEquipItem(desc));
        }
    }
}
