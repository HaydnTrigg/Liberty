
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

    public override void FireWeapon(uint client, XFireWeaponInfo info)
    {
        if (NewPacket<CDAPFireWeapon>(factory, FLPACKET_COMMON_FIREWEAPON) is CDAPFireWeapon packet)
        {
            packet.@object = info.@object;
            packet.target = new PacketVector(info.target.X, info.target.Y, info.target.Z);
            packet.hpIds.CopyFrom(info.hpIds);
            PushToServer(packet);
        }
    }

    public override void ActivateEquip(uint client, XActivateEquip info)
    {
        if (NewPacket<CDAPActivateEquip>(factory, FLPACKET_COMMON_ACTIVATEEQUIP) is CDAPActivateEquip packet)
        {
            packet.ship = info.ship;
            packet.id = info.id;
            packet.activate = info.activate;
            PushToServer(packet);
        }
    }

    public override void ActivateCruise(uint client, XActivateCruise info)
    {
        if (NewPacket<CDAPActivateCruise>(factory, FLPACKET_COMMON_ACTIVATECRUISE) is CDAPActivateCruise packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            packet.disrupted = info.disrupted;
            PushToServer(packet);
        }
    }

    public override void ActivateThrusters(uint client, XActivateThrusters info)
    {
        if (NewPacket<CDAPActivateThrusters>(factory, FLPACKET_COMMON_ACTIVATETHRUSTERS) is CDAPActivateThrusters packet)
        {
            packet.ship = info.ship;
            packet.activate = info.activate;
            PushToServer(packet);
        }
    }

    public override void SetTarget(uint client, XSetTarget info)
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

    public override void TractorObjects(uint client, XTractorObjects info)
    {
        if (NewPacket<CDAPTractorObjects>(factory, FLPACKET_COMMON_TRACTOROBJECTS) is CDAPTractorObjects packet)
        {
            packet.ship = info.ship;
            packet.tractor = info.tractor;
            packet.objects.CopyFrom(info.objects);
            PushToServer(packet);
        }
    }

    public override void GoTradelane(uint client, XGoTradelane info)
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

    public override void StopTradelane(uint client, uint ship, uint ring1, uint ring2)
    {
        if (NewPacket<CDAPStopTradelane>(factory, FLPACKET_COMMON_STOPTRADELANE) is CDAPStopTradelane packet)
        {
            packet.ship = ship;
            packet.ring1 = ring1;
            packet.ring2 = ring2;
            PushToServer(packet);
        }
    }

    public override void JettisonCargo(uint client, XJettisonCargo info)
    {
        if (NewPacket<CDAPJettisonCargo>(factory, FLPACKET_COMMON_JETTISONCARGO) is CDAPJettisonCargo packet)
        {
            packet.ship = info.ship;
            packet.slot = info.slot;
            packet.count = info.count;
            PushToServer(packet);
        }
    }

    public override void SetManeuver(uint client, in XSetManeuver info)
    {
        if (NewPacket<CDAPSetManeuver>(factory, FLPACKET_CLIENT_SETMANEUVER) is CDAPSetManeuver packet)
        {
            packet.first = info.target;
            packet.second = info.ship;
            packet.third = info.maneuver;
            PushToServer(packet);
        }
    }

    public override void SPObjUpdate(SSPObjUpdateInfo info, uint client)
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

    public override void SPMunitionCollision(SSPMunitionCollisionInfo info, uint client)
    {
        if (NewPacket<CDAPMunCollision>(factory, FLPACKET_CLIENT_MUNCOLLISION) is CDAPMunCollision packet)
        {
            packet.munition = info.munition;
            packet.attacker = info.attacker;
            packet.target = info.target;
            packet.subObj = info.targetSubObj;
            PushToServer(packet);
        }
    }

    public override void SPBadLandsObjCollision(in SSPBadLandsObjCollisionInfo info)
    {
        if (NewPacket<CDAPBadLandsObjCollision>(factory, FLPACKET_CLIENT_BADLANDSOBJCOLLISION) is CDAPBadLandsObjCollision packet)
        {
            packet.killer = info.mine;
            packet.@object = info.@object;
            PushToServer(packet);
        }
    }

    public override void SPObjCollision(in SSPObjCollisionInfo info)
    {
        if (NewPacket<CDAPObjCollision>(factory, FLPACKET_CLIENT_OBJCOLLISION) is CDAPObjCollision packet)
        {
            packet.attacker = info.attacker;
            packet.target = info.target;
            packet.subObj = info.targetSubObj;
            packet.damage = info.damage;
            PushToServer(packet);
        }
    }

    public override void SPRequestUseItem(in SSPUseItem info, uint client)
    {
        if (NewPacket<CDAPRequestUseItem>(factory, FLPACKET_CLIENT_REQUEST_USE_ITEM) is CDAPRequestUseItem packet)
        {
            packet.ship = info.ship;
            packet.id = info.id;
            packet.count = info.count;
            PushToServer(packet);
        }
    }

    public override void SPRequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client)
    {
        if (NewPacket<CDAPReqInvincibility>(factory, FLPACKET_CLIENT_REQINVINCIBILITY) is CDAPReqInvincibility packet)
        {
            packet.ship = ship;
            packet.reason = (byte)reason;
            packet.enable = enable;
            PushToServer(packet);
        }
    }

    public override void SPScanCargo(uint scanner, uint target)
    {
        if (NewPacket<CDAPCargoScan>(factory, FLPACKET_CLIENT_CARGOSCAN) is CDAPCargoScan packet)
        {
            packet.first = scanner;
            packet.second = target;
            PushToServer(packet);
        }
    }

    public override void MineAsteroid(uint system_id, in Vector pos, uint crate_id, uint loot_id, uint count)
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

    public override void ReqHullStatus(float status, uint client)
    {
        if (NewPacket<CDAPReqHullStatus>(factory, FLPACKET_CLIENT_REQHULLSTATUS) is CDAPReqHullStatus packet)
        {
            packet.value = status;
            PushToServer(packet);
        }
    }

    public override void ReqCollisionGroups(StdList<CollisionGroupDesc> groups, uint client)
    {
        if (NewPacket<CDAPReqCollisionGroups>(factory, FLPACKET_CLIENT_REQCOLLISIONGROUPS) is CDAPReqCollisionGroups packet)
        {
            packet.SetGroups(groups);
            PushToServer(packet);
        }
    }

    public override void ReqDifficultyScale(float scale, uint client)
    {
        if (NewPacket<CDAPReqDifficultyScale>(factory, FLPACKET_CLIENT_REQDIFFICULTYSCALE) is CDAPReqDifficultyScale packet)
        {
            packet.value = scale;
            PushToServer(packet);
        }
    }

    public override void Login(SLoginInfo info, uint client)
    {
        if (NewPacket<CDAPLogin>(factory, FLPACKET_CLIENT_LOGIN) is CDAPLogin packet)
        {
            CopyString(packet.data.account, info.account);
            packet.data.newAccount = info.newAccount;
            PushToServer(packet);
        }
    }

    public override void CharacterInfoReq(uint client, bool noCharacters)
    {
        if (NewPacket<CDAPRequestCharInfo>(factory, FLPACKET_CLIENT_REQUESTCHARINFO) is CDAPRequestCharInfo packet)
        {
            PushToServer(packet);
        }
    }

    public override void CharacterSelect(in CHARACTER_ID id, uint client)
    {
        if (NewPacket<CDAPSelectCharacter>(factory, FLPACKET_CLIENT_SELECTCHARACTER) is CDAPSelectCharacter packet)
        {
            packet.id = id;
            PushToServer(packet);
        }
    }

    public override void CreateNewCharacter(in SCreateCharacterInfo info, uint client)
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

    public override void DestroyCharacter(in CHARACTER_ID id, uint client)
    {
        if (NewPacket<CDAPDestroyChar>(factory, FLPACKET_CLIENT_DESTROYCHAR) is CDAPDestroyChar packet)
        {
            packet.id = id;
            PushToServer(packet);
        }
    }

    public override void CharacterSkipAutosave(uint client)
    {
        if (NewPacket<CDAPSkipAutosave>(factory, FLPACKET_CLIENT_SKIP_AUTOSAVE) is CDAPSkipAutosave packet)
        {
            PushToServer(packet);
        }
    }

    public override void SaveGame(in CHARACTER_ID id, string? description, uint client)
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

    public override void MissionSaveB(uint client, uint slot)
    {
        if (NewPacket<CDAPMissionSaveB>(factory, FLPACKET_CLIENT_MISSIONSAVEB) is CDAPMissionSaveB packet)
        {
            packet.value = slot;
            PushToServer(packet);
        }
    }

    public override void ReqShipArch(uint arch_id, uint client)
    {
        if (NewPacket<CDAPReqShipArch>(factory, FLPACKET_CLIENT_REQSHIPARCH) is CDAPReqShipArch packet)
        {
            packet.value = arch_id;
            PushToServer(packet);
        }
    }

    public override void ReqEquipment(EquipDescList equipment, uint client)
    {
        if (NewPacket<CDAPReqEquipment>(factory, FLPACKET_CLIENT_REQEQUIPMENT) is CDAPReqEquipment packet)
        {
            GetPacketItems(equipment, packet.equipment);
            PushToServer(packet);
        }
    }

    public override void ReqAddItem(uint good_id, string? hardpoint, int count, float status, bool mounted, uint client)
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

    public override void ReqRemoveItem(ushort slot_id, int count, uint client)
    {
        if (NewPacket<CDAPReqRemoveItem>(factory, FLPACKET_CLIENT_REQREMOVEITEM) is CDAPReqRemoveItem packet)
        {
            packet.first = slot_id;
            packet.second = (uint)count;
            PushToServer(packet);
        }
    }

    public override void ReqModifyItem(ushort slot_id, string? hardpoint, int count, float status, bool mounted, uint client)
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

    public override void ReqSetCash(int cash, uint client)
    {
        if (NewPacket<CDAPReqSetCash>(factory, FLPACKET_CLIENT_REQSETCASH) is CDAPReqSetCash packet)
        {
            packet.value = (uint)cash;
            PushToServer(packet);
        }
    }

    public override void ReqChangeCash(int delta, uint client)
    {
        if (NewPacket<CDAPReqChangeCash>(factory, FLPACKET_CLIENT_REQCHANGECASH) is CDAPReqChangeCash packet)
        {
            packet.value = (uint)delta;
            PushToServer(packet);
        }
    }

    public override void BaseEnter(uint base_id, uint client)
    {
        if (NewPacket<CDAPEnterBase>(factory, FLPACKET_CLIENT_ENTERBASE) is CDAPEnterBase packet)
        {
            packet.value = base_id;
            PushToServer(packet);
        }
    }

    public override void BaseExit(uint base_id, uint client)
    {
        if (NewPacket<CDAPExitBase>(factory, FLPACKET_CLIENT_EXITBASE) is CDAPExitBase packet)
        {
            packet.value = base_id;
            PushToServer(packet);
        }
    }

    public override void LocationEnter(uint location_id, uint client)
    {
        if (NewPacket<CDAPEnterLocation>(factory, FLPACKET_CLIENT_ENTERLOCATION) is CDAPEnterLocation packet)
        {
            packet.value = location_id;
            PushToServer(packet);
        }
    }

    public override void LocationExit(uint location_id, uint client)
    {
        if (NewPacket<CDAPExitLocation>(factory, FLPACKET_CLIENT_EXITLOCATION) is CDAPExitLocation packet)
        {
            packet.value = location_id;
            PushToServer(packet);
        }
    }

    public override void BaseInfoRequest(uint base_id, uint client, bool enter)
    {
        if (NewPacket<CDAPRequestBaseInfo>(factory, FLPACKET_CLIENT_REQUESTBASEINFO) is CDAPRequestBaseInfo packet)
        {
            packet.id = base_id;
            packet.enter = enter;
            PushToServer(packet);
        }
    }

    public override void LocationInfoRequest(uint location_id, uint client, bool enter)
    {
        if (NewPacket<CDAPRequestLocationInfo>(factory, FLPACKET_CLIENT_REQUESTLOCATIONINFO) is CDAPRequestLocationInfo packet)
        {
            packet.id = location_id;
            packet.enter = enter;
            PushToServer(packet);
        }
    }

    public override void Dock(uint @base, uint client)
    {
        if (NewPacket<CDAPDock>(factory, FLPACKET_CLIENT_DOCK) is CDAPDock packet)
        {
            packet.value = @base;
            PushToServer(packet);
        }
    }

    public override void RequestCreateShip(uint client)
    {
        if (NewPacket<CDAPRequestCreateShip>(factory, FLPACKET_CLIENT_REQUESTCREATESHIP) is CDAPRequestCreateShip packet)
        {
            PushToServer(packet);
        }
    }

    public override void PlayerLaunch(uint ship, uint client)
    {
        if (NewPacket<CDAPRequestLaunch>(factory, FLPACKET_CLIENT_REQUESTLAUNCH) is CDAPRequestLaunch packet)
        {
            packet.value = ship;
            PushToServer(packet);
        }
    }

    public override void LaunchComplete(uint base_id, uint ship)
    {
        if (NewPacket<CDAPLaunchComplete>(factory, FLPACKET_CLIENT_LAUNCHCOMPLETE) is CDAPLaunchComplete packet)
        {
            packet.first = base_id;
            packet.second = ship;
            PushToServer(packet);
        }
    }

    public override void SystemSwitchOutComplete(uint ship, uint client)
    {
        if (NewPacket<CDAPSystemSwitchOutComplete>(factory, FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE) is CDAPSystemSwitchOutComplete packet)
        {
            packet.value = ship;
            PushToServer(packet);
        }
    }

    public override void JumpInComplete(uint system_id, uint ship)
    {
        if (NewPacket<CDAPJumpInComplete>(factory, FLPACKET_CLIENT_JUMPINCOMPLETE) is CDAPJumpInComplete packet)
        {
            packet.first = system_id;
            packet.second = ship;
            PushToServer(packet);
        }
    }

    public override void GFObjSelect(uint @object, uint client)
    {
        if (NewPacket<CDAPGFSelectObject>(factory, FLPACKET_CLIENT_GFSELECTOBJECT) is CDAPGFSelectObject packet)
        {
            packet.value = @object;
            PushToServer(packet);
        }
    }

    public override void MissionResponse(uint id, uint type, bool accepted, uint client)
    {
        if (NewPacket<CDAPMissionResponse>(factory, FLPACKET_CLIENT_MISSIONRESPONSE) is CDAPMissionResponse packet)
        {
            packet.id = id;
            packet.kind = type;
            packet.accepted = accepted;
            PushToServer(packet);
        }
    }

    public override void AbortMission(uint client)
    {
        if (NewPacket<CDAPAbortMission>(factory, FLPACKET_CLIENT_ABORT_MISSION) is CDAPAbortMission packet)
        {
            PushToServer(packet);
        }
    }

    public override void RequestEvent(int type, uint ship, uint target, uint param, uint noTimeout)
    {
        if (NewPacket<CDAPRequestEvent>(factory, FLPACKET_CLIENT_REQUEST_EVENT) is CDAPRequestEvent packet)
        {
            packet.requestType = (byte)type;
            packet.ship = ship;
            packet.target = target;
            packet.param = param;
            packet.noTimeout = (sbyte)noTimeout;
            PushToServer(packet);
        }
    }

    public override void RequestCancel(int type, uint ship, uint target, uint param)
    {
        if (NewPacket<CDAPRequestCancel>(factory, FLPACKET_CLIENT_REQUEST_CANCEL) is CDAPRequestCancel packet)
        {
            packet.requestType = (byte)type;
            packet.ship = ship;
            packet.target = target;
            packet.param = (sbyte)param;
            PushToServer(packet);
        }
    }

    public override void Hail(uint ship, uint target, uint system)
    {
        if (NewPacket<CDAPHail>(factory, FLPACKET_CLIENT_HAIL) is CDAPHail packet)
        {
            packet.first = ship;
            packet.second = target;
            packet.third = system;
            PushToServer(packet);
        }
    }

    public override void CommComplete(uint sender, uint receiver, uint line, CommResult result)
    {
        if (NewPacket<CDAPCommComplete>(factory, FLPACKET_CLIENT_COMMCOMPLETE) is CDAPCommComplete packet)
        {
            packet.sender = sender;
            packet.receiver = receiver;
            packet.line = line;
            packet.result = (uint)result;
            PushToServer(packet);
        }
    }

    public override void RTCDone(uint rtc)
    {
        if (NewPacket<CDAPRTCDone>(factory, FLPACKET_CLIENT_RTCDONE) is CDAPRTCDone packet)
        {
            packet.value = rtc;
            PushToServer(packet);
        }
    }

    public override void PopUpDialog(uint client, uint button)
    {
        if (NewPacket<CDAPPopUpDialog>(factory, FLPACKET_COMMON_POP_UP_DIALOG) is CDAPPopUpDialog packet)
        {
            packet.button = button;
            PushToServer(packet);
        }
    }

    public override void SetWeaponGroup(uint client, string groups)
    {
        if (NewPacket<CDAPSetWeaponGroup>(factory, FLPACKET_COMMON_SET_WEAPON_GROUP) is CDAPSetWeaponGroup packet)
        {
            packet.groups = groups;
            PushToServer(packet);
        }
    }

    public override void SetVisitedState(uint client, StdVector<VisitEntry> visits)
    {
        if (NewPacket<CDAPSetVisitedState>(factory, FLPACKET_COMMON_SET_VISITED_STATE) is CDAPSetVisitedState packet)
        {
            packet.visits.CopyFrom(visits);
            PushToServer(packet);
        }
    }

    public override void RequestBestPath(uint client, BestPath request)
    {
        if (NewPacket<CDAPRequestBestPath>(factory, FLPACKET_COMMON_REQUEST_BEST_PATH) is CDAPRequestBestPath packet)
        {
            packet.path.CopyFrom(request);
            PushToServer(packet);
        }
    }

    public override void RequestPlayerStats(uint client)
    {
        if (NewPacket<CDAPRequestPlayerStats>(factory, FLPACKET_COMMON_REQUEST_PLAYER_STATS) is CDAPRequestPlayerStats packet)
        {
            PushToServer(packet);
        }
    }

    public override void RequestGroupPositions(uint client)
    {
        if (NewPacket<CDAPRequestGroupPositions>(factory, FLPACKET_COMMON_REQUEST_GROUP_POSITIONS) is CDAPRequestGroupPositions packet)
        {
            PushToServer(packet);
        }
    }

    public override void SetMissionLog(uint client, MissionLogData log)
    {
        if (NewPacket<CDAPSetMissionLog>(factory, FLPACKET_COMMON_SET_MISSION_LOG) is CDAPSetMissionLog packet)
        {
            packet.log.CopyFrom(log);
            PushToServer(packet);
        }
    }

    public override void SetInterfaceState(uint client, int state)
    {
        if (NewPacket<CDAPSetInterfaceState>(factory, FLPACKET_COMMON_SET_INTERFACE_STATE) is CDAPSetInterfaceState packet)
        {
            packet.state = state;
            PushToServer(packet);
        }
    }

    public override void RequestRankLevel(uint client)
    {
        if (NewPacket<CDAPRequestRankLevel>(factory, FLPACKET_COMMON_REQUEST_RANK_LEVEL) is CDAPRequestRankLevel packet)
        {
            PushToServer(packet);
        }
    }

    public override void InitiateTrade(uint client, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_INITIATE;
            packet.target = target;
            PushToServer(packet);
        }
    }

    public override void TerminateTrade(uint client, int accepted)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_TERMINATE;
            packet.reason = (uint)accepted;
            PushToServer(packet);
        }
    }

    public override void AcceptTrade(uint client, bool accept)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_ACCEPT;
            packet.accept = accept;
            PushToServer(packet);
        }
    }

    public override void SetTradeMoney(uint client, uint money)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_SET_MONEY;
            packet.money = money;
            PushToServer(packet);
        }
    }

    public override void AddTradeEquip(uint client, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_ADD_EQUIP;
            packet.archID = item.get_arch_id();
            packet.count = (uint)item.get_count();
            packet.status = item.status;
            packet.id = item.get_id();
            PushToServer(packet);
        }
    }

    public override void DelTradeEquip(uint client, EquipDesc item)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_DEL_EQUIP;
            packet.archID = item.get_arch_id();
            packet.count = (uint)item.get_count();
            packet.id = item.get_id();
            PushToServer(packet);
        }
    }

    public override void RequestTrade(uint client, uint target)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_REQUEST;
            packet.target = target;
            PushToServer(packet);
        }
    }

    public override void StopTradeRequest(uint client)
    {
        if (NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE) is CDAPPlayerTrade packet)
        {
            packet.kind = PLAYERTRADE_STOP_REQUEST;
            packet.target = client;
            PushToServer(packet);
        }
    }

    public virtual void SubmitChat(CHAT_ID from, uint size, object? rdl, CHAT_ID to, int system)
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
