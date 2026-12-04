#include "ServerStub.h"

#include <string.h>
#include <wchar.h>

#include <Network/DAPacketFactory.h>
#include <Network/EquipItemConvert.h>
#include <Network/FLPacketClient.h>
#include <Network/FLPacketCommon.h>

/*
 * FLServerStub.cpp
 *
 * IServerImpl, the client's stand-in for the server: every IServer call is
 * put into a packet and handed to PushToServer, which the transport
 * implements. The client id the calls carry is not sent: the transport
 * knows which client it is.
 *
 * Where this differs from the shipped stubs:
 *   - SetWeaponGroup sends a copy of the text; the shipped packet points at
 *     the caller's buffer.
 *   - Strings are copied within the bounds of the members they come from and
 *     go to, and a null hardpoint or description is sent as none (the
 *     shipped code passes it to strlen / wcslen).
 */

// Copies a string from one array into another at least as large: up to the
// terminator or the end of the source array; the copy is always terminated.
template <size_t N, size_t M>
static void CopyString(unsigned short (&to)[N], const unsigned short (&from)[M])
{
	static_assert(N >= M);
	size_t i = 0;
	for (; i < M - 1 && from[i] != 0; i++)
	{
		to[i] = from[i];
	}
	to[i] = 0;
}

// The items of an equipment list as the packets carry them.
static void GetPacketItems(const EquipDescList& list, PacketEquipList& items)
{
	for (const EquipDesc& desc : list.equip)
	{
		items.Add(NewPacketEquipItem(desc));
	}
}

// The single player server's id and signature; a remote server has none.
unsigned int IServerImpl::GetServerID()
{
	return 0;
}

const char* IServerImpl::GetServerSig()
{
	return "";
}

// The counters are kept by the server itself.
void IServerImpl::GetServerStats(ServerStats&)
{
}

//--------------------------------------------------------------------------//
// Ships in space
//--------------------------------------------------------------------------//

void IServerImpl::FireWeapon(unsigned int, const XFireWeaponInfo& info)
{
	if (CDAPFireWeapon* const packet = NewPacket<CDAPFireWeapon>(factory, FLPACKET_COMMON_FIREWEAPON))
	{
		packet->object = info.object;
		packet->target = PacketVector(info.target.x, info.target.y, info.target.z);
		packet->hpIds = info.hpIds;
		PushToServer(packet);
	}
}

void IServerImpl::ActivateEquip(unsigned int, const XActivateEquip& info)
{
	if (CDAPActivateEquip* const packet = NewPacket<CDAPActivateEquip>(factory, FLPACKET_COMMON_ACTIVATEEQUIP))
	{
		packet->ship = info.ship;
		packet->id = info.id;
		packet->activate = info.activate;
		PushToServer(packet);
	}
}

void IServerImpl::ActivateCruise(unsigned int, const XActivateCruise& info)
{
	if (CDAPActivateCruise* const packet = NewPacket<CDAPActivateCruise>(factory, FLPACKET_COMMON_ACTIVATECRUISE))
	{
		packet->ship = info.ship;
		packet->activate = info.activate;
		packet->unknown25 = info.unknown05;
		PushToServer(packet);
	}
}

void IServerImpl::ActivateThrusters(unsigned int, const XActivateThrusters& info)
{
	if (CDAPActivateThrusters* const packet = NewPacket<CDAPActivateThrusters>(factory, FLPACKET_COMMON_ACTIVATETHRUSTERS))
	{
		packet->ship = info.ship;
		packet->activate = info.activate;
		PushToServer(packet);
	}
}

void IServerImpl::SetTarget(unsigned int, const XSetTarget& info)
{
	if (CDAPSetTarget* const packet = NewPacket<CDAPSetTarget>(factory, FLPACKET_COMMON_SETTARGET))
	{
		packet->ship = info.ship;
		packet->target = info.target;
		packet->slot = info.slot;
		packet->subObjID = info.subObjID;
		PushToServer(packet);
	}
}

void IServerImpl::TractorObjects(unsigned int, const XTractorObjects& info)
{
	if (CDAPTractorObjects* const packet = NewPacket<CDAPTractorObjects>(factory, FLPACKET_COMMON_TRACTOROBJECTS))
	{
		packet->ship = info.ship;
		packet->unknown24 = info.unknown04;
		packet->objects = info.objects;
		PushToServer(packet);
	}
}

void IServerImpl::GoTradelane(unsigned int, const XGoTradelane& info)
{
	if (CDAPGoTradelane* const packet = NewPacket<CDAPGoTradelane>(factory, FLPACKET_COMMON_GOTRADELANE))
	{
		packet->ship = info.ship;
		packet->ring1 = info.ring1;
		packet->ring2 = info.ring2;
		packet->instant = info.instant;
		PushToServer(packet);
	}
}

void IServerImpl::StopTradelane(unsigned int, unsigned int ship, unsigned int ring1, unsigned int ring2)
{
	if (CDAPStopTradelane* const packet = NewPacket<CDAPStopTradelane>(factory, FLPACKET_COMMON_STOPTRADELANE))
	{
		packet->ship = ship;
		packet->ring1 = ring1;
		packet->ring2 = ring2;
		PushToServer(packet);
	}
}

void IServerImpl::JettisonCargo(unsigned int, const XJettisonCargo& info)
{
	if (CDAPJettisonCargo* const packet = NewPacket<CDAPJettisonCargo>(factory, FLPACKET_COMMON_JETTISONCARGO))
	{
		packet->ship = info.ship;
		packet->slot = info.slot;
		packet->count = info.count;
		PushToServer(packet);
	}
}

void IServerImpl::SetManeuver(unsigned int, const XSetManeuver& info)
{
	if (CDAPSetManeuver* const packet = NewPacket<CDAPSetManeuver>(factory, FLPACKET_CLIENT_SETMANEUVER))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		PushToServer(packet);
	}
}

void IServerImpl::SPObjUpdate(const SSPObjUpdateInfo& info, unsigned int)
{
	if (CDAPUpdateObject* const packet = NewPacket<CDAPUpdateObject>(factory, FLPACKET_COMMON_UPDATEOBJECT))
	{
		packet->data.state = info.state;
		packet->data.objID = info.objID;
		packet->data.pos = PacketVector(info.pos.x, info.pos.y, info.pos.z);
		packet->data.dir = PacketQuaternion(info.dir.w, info.dir.x, info.dir.y, info.dir.z);
		packet->data.timestamp = static_cast<float>(info.timestamp);
		packet->data.throttle = info.throttle;
		PushToServer(packet);
	}
}

void IServerImpl::SPMunitionCollision(const SSPMunitionCollisionInfo& info, unsigned int)
{
	if (CDAPMunCollision* const packet = NewPacket<CDAPMunCollision>(factory, FLPACKET_CLIENT_MUNCOLLISION))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		packet->unknown2C = info.unknown0C;
		packet->pos = PacketVector(info.pos.x, info.pos.y, info.pos.z);
		PushToServer(packet);
	}
}

void IServerImpl::SPBadLandsObjCollision(const SSPBadLandsObjCollisionInfo& info, unsigned int)
{
	if (CDAPBadLandsObjCollision* const packet = NewPacket<CDAPBadLandsObjCollision>(factory, FLPACKET_CLIENT_BADLANDSOBJCOLLISION))
	{
		packet->unknown28 = info.unknown00;
		packet->unknown20 = info.unknown04;
		packet->unknown24 = info.unknown08;
		PushToServer(packet);
	}
}

void IServerImpl::SPObjCollision(const SSPObjCollisionInfo& info, unsigned int)
{
	if (CDAPObjCollision* const packet = NewPacket<CDAPObjCollision>(factory, FLPACKET_CLIENT_OBJCOLLISION))
	{
		packet->unknown28 = info.unknown00;
		packet->unknown2C = static_cast<unsigned short>(info.unknown04);
		packet->unknown20 = info.unknown08;
		packet->unknown24 = info.unknown0C;
		packet->unknown30 = info.unknown10;
		PushToServer(packet);
	}
}

void IServerImpl::SPRequestUseItem(const SSPUseItem& info, unsigned int)
{
	if (CDAPRequestUseItem* const packet = NewPacket<CDAPRequestUseItem>(factory, FLPACKET_CLIENT_REQUEST_USE_ITEM))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown26 = info.unknown06;
		PushToServer(packet);
	}
}

void IServerImpl::SPRequestInvincibility(unsigned int ship, bool enable, InvincibilityReason reason, unsigned int)
{
	if (CDAPReqInvincibility* const packet = NewPacket<CDAPReqInvincibility>(factory, FLPACKET_CLIENT_REQINVINCIBILITY))
	{
		packet->unknown20 = ship;
		packet->unknown24 = static_cast<unsigned char>(reason);
		packet->unknown25 = enable;
		PushToServer(packet);
	}
}

void IServerImpl::SPScanCargo(const unsigned int& value1, const unsigned int& value2, unsigned int)
{
	if (CDAPCargoScan* const packet = NewPacket<CDAPCargoScan>(factory, FLPACKET_CLIENT_CARGOSCAN))
	{
		packet->unknown20 = value1;
		packet->unknown24 = value2;
		PushToServer(packet);
	}
}

void IServerImpl::MineAsteroid(unsigned int system_id, const Vector& pos, unsigned int crate_id, unsigned int loot_id, unsigned int count, unsigned int)
{
	if (CDAPMineAsteroid* const packet = NewPacket<CDAPMineAsteroid>(factory, FLPACKET_CLIENT_MINEASTEROID))
	{
		packet->systemID = system_id;
		packet->pos = PacketVector(pos.x, pos.y, pos.z);
		packet->crateID = crate_id;
		packet->lootID = loot_id;
		packet->count = count;
		PushToServer(packet);
	}
}

void IServerImpl::ReqHullStatus(float status, unsigned int)
{
	if (CDAPReqHullStatus* const packet = NewPacket<CDAPReqHullStatus>(factory, FLPACKET_CLIENT_REQHULLSTATUS))
	{
		packet->unknown20 = status;
		PushToServer(packet);
	}
}

void IServerImpl::ReqCollisionGroups(const std::list<CollisionGroupDesc>& groups, unsigned int)
{
	if (CDAPReqCollisionGroups* const packet = NewPacket<CDAPReqCollisionGroups>(factory, FLPACKET_CLIENT_REQCOLLISIONGROUPS))
	{
		packet->SetGroups(groups);
		PushToServer(packet);
	}
}

void IServerImpl::ReqDifficultyScale(float scale, unsigned int)
{
	if (CDAPReqDifficultyScale* const packet = NewPacket<CDAPReqDifficultyScale>(factory, FLPACKET_CLIENT_REQDIFFICULTYSCALE))
	{
		packet->unknown20 = scale;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

void IServerImpl::Login(const SLoginInfo& info, unsigned int)
{
	if (CDAPLogin* const packet = NewPacket<CDAPLogin>(factory, FLPACKET_CLIENT_LOGIN))
	{
		CopyString(packet->data.account, info.account);
		CopyString(packet->data.unknown200, info.unknownA0);
		packet->data.unknown400 = info.unknownC0;
		PushToServer(packet);
	}
}

void IServerImpl::CharacterInfoReq(unsigned int, bool)
{
	if (CDAPRequestCharInfo* const packet = NewPacket<CDAPRequestCharInfo>(factory, FLPACKET_CLIENT_REQUESTCHARINFO))
	{
		PushToServer(packet);
	}
}

void IServerImpl::CharacterSelect(const CHARACTER_ID& id, unsigned int)
{
	if (CDAPSelectCharacter* const packet = NewPacket<CDAPSelectCharacter>(factory, FLPACKET_CLIENT_SELECTCHARACTER))
	{
		packet->id = id;
		PushToServer(packet);
	}
}

void IServerImpl::NewCharacterInfoReq(unsigned int)
{
	if (CDAPRequestNewCharInfo* const packet = NewPacket<CDAPRequestNewCharInfo>(factory, FLPACKET_CLIENT_REQUESTNEWCHARINFO))
	{
		PushToServer(packet);
	}
}

void IServerImpl::CreateNewCharacter(const SCreateCharacterInfo& info, unsigned int)
{
	if (CDAPCreateNewChar* const packet = NewPacket<CDAPCreateNewChar>(factory, FLPACKET_CLIENT_CREATENEWCHAR))
	{
		packet->data.nickName = info.nickName;
		packet->data.base = info.base;
		packet->data.package = info.package;
		packet->data.pilot = info.pilot;
		CopyString(packet->data.name, info.name);
		PushToServer(packet);
	}
}

void IServerImpl::DestroyCharacter(const CHARACTER_ID& id, unsigned int)
{
	if (CDAPDestroyChar* const packet = NewPacket<CDAPDestroyChar>(factory, FLPACKET_CLIENT_DESTROYCHAR))
	{
		packet->id = id;
		PushToServer(packet);
	}
}

void IServerImpl::CharacterSkipAutosave(unsigned int)
{
	if (CDAPSkipAutosave* const packet = NewPacket<CDAPSkipAutosave>(factory, FLPACKET_CLIENT_SKIP_AUTOSAVE))
	{
		PushToServer(packet);
	}
}

// The character id is not sent: the server saves the character the player
// plays.
void IServerImpl::SaveGame(const CHARACTER_ID& id, const unsigned short* description, unsigned int)
{
	if (CDAPSaveGame* const packet = NewPacket<CDAPSaveGame>(factory, FLPACKET_CLIENT_SAVEGAME))
	{
		packet->id = id;
		if (description != nullptr)
		{
			packet->SetDescription(description, static_cast<unsigned int>(wcslen(AsWide(description)) + 1));
		}
		PushToServer(packet);
	}
}

void IServerImpl::MissionSaveB(unsigned int, unsigned long value)
{
	if (CDAPMissionSaveB* const packet = NewPacket<CDAPMissionSaveB>(factory, FLPACKET_CLIENT_MISSIONSAVEB))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Ship, equipment, cargo, money
//--------------------------------------------------------------------------//

void IServerImpl::ReqShipArch(unsigned int arch_id, unsigned int)
{
	if (CDAPReqShipArch* const packet = NewPacket<CDAPReqShipArch>(factory, FLPACKET_CLIENT_REQSHIPARCH))
	{
		packet->unknown20 = arch_id;
		PushToServer(packet);
	}
}

void IServerImpl::ReqEquipment(const EquipDescList& equipment, unsigned int)
{
	if (CDAPReqEquipment* const packet = NewPacket<CDAPReqEquipment>(factory, FLPACKET_CLIENT_REQEQUIPMENT))
	{
		GetPacketItems(equipment, packet->equipment);
		PushToServer(packet);
	}
}

void IServerImpl::ReqCargo(const EquipDescList& cargo, unsigned int)
{
	if (CDAPReqCargo* const packet = NewPacket<CDAPReqCargo>(factory, FLPACKET_CLIENT_REQCARGO))
	{
		GetPacketItems(cargo, packet->equipment);
		PushToServer(packet);
	}
}

void IServerImpl::ReqAddItem(unsigned int good_id, const char* hardpoint, int count, float status, bool mounted, unsigned int)
{
	if (CDAPReqAddItem* const packet = NewPacket<CDAPReqAddItem>(factory, FLPACKET_CLIENT_REQADDITEM))
	{
		packet->goodID = good_id;
		packet->count = count;
		packet->status = status;
		packet->mounted = mounted;
		if (hardpoint != nullptr)
		{
			packet->SetHardpoint(hardpoint, static_cast<unsigned int>(strlen(hardpoint) + 1));
		}
		PushToServer(packet);
	}
}

void IServerImpl::ReqRemoveItem(unsigned short slot_id, int count, unsigned int)
{
	if (CDAPReqRemoveItem* const packet = NewPacket<CDAPReqRemoveItem>(factory, FLPACKET_CLIENT_REQREMOVEITEM))
	{
		packet->unknown20 = slot_id;
		packet->unknown24 = count;
		PushToServer(packet);
	}
}

void IServerImpl::ReqModifyItem(unsigned short slot_id, const char* hardpoint, int count, float status, bool mounted, unsigned int)
{
	if (CDAPReqModifyItem* const packet = NewPacket<CDAPReqModifyItem>(factory, FLPACKET_CLIENT_REQMODIFYITEM))
	{
		packet->slotID = slot_id;
		packet->count = count;
		packet->status = status;
		packet->mounted = mounted;
		if (hardpoint != nullptr)
		{
			packet->SetHardpoint(hardpoint, static_cast<unsigned int>(strlen(hardpoint) + 1));
		}
		PushToServer(packet);
	}
}

void IServerImpl::ReqSetCash(int cash, unsigned int)
{
	if (CDAPReqSetCash* const packet = NewPacket<CDAPReqSetCash>(factory, FLPACKET_CLIENT_REQSETCASH))
	{
		packet->unknown20 = cash;
		PushToServer(packet);
	}
}

void IServerImpl::ReqChangeCash(int delta, unsigned int)
{
	if (CDAPReqChangeCash* const packet = NewPacket<CDAPReqChangeCash>(factory, FLPACKET_CLIENT_REQCHANGECASH))
	{
		packet->unknown20 = delta;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Bases, locations, launching, jumping
//--------------------------------------------------------------------------//

void IServerImpl::BaseEnter(unsigned int base_id, unsigned int)
{
	if (CDAPEnterBase* const packet = NewPacket<CDAPEnterBase>(factory, FLPACKET_CLIENT_ENTERBASE))
	{
		packet->unknown20 = base_id;
		PushToServer(packet);
	}
}

void IServerImpl::BaseExit(unsigned int base_id, unsigned int)
{
	if (CDAPExitBase* const packet = NewPacket<CDAPExitBase>(factory, FLPACKET_CLIENT_EXITBASE))
	{
		packet->unknown20 = base_id;
		PushToServer(packet);
	}
}

void IServerImpl::LocationEnter(unsigned int location_id, unsigned int)
{
	if (CDAPEnterLocation* const packet = NewPacket<CDAPEnterLocation>(factory, FLPACKET_CLIENT_ENTERLOCATION))
	{
		packet->unknown20 = location_id;
		PushToServer(packet);
	}
}

void IServerImpl::LocationExit(unsigned int location_id, unsigned int)
{
	if (CDAPExitLocation* const packet = NewPacket<CDAPExitLocation>(factory, FLPACKET_CLIENT_EXITLOCATION))
	{
		packet->unknown20 = location_id;
		PushToServer(packet);
	}
}

void IServerImpl::BaseInfoRequest(unsigned int base_id, unsigned int, bool value)
{
	if (CDAPRequestBaseInfo* const packet = NewPacket<CDAPRequestBaseInfo>(factory, FLPACKET_CLIENT_REQUESTBASEINFO))
	{
		packet->unknown20 = base_id;
		packet->unknown24 = value;
		PushToServer(packet);
	}
}

void IServerImpl::LocationInfoRequest(unsigned int location_id, unsigned int, bool value)
{
	if (CDAPRequestLocationInfo* const packet = NewPacket<CDAPRequestLocationInfo>(factory, FLPACKET_CLIENT_REQUESTLOCATIONINFO))
	{
		packet->unknown20 = location_id;
		packet->unknown24 = value;
		PushToServer(packet);
	}
}

void IServerImpl::Dock(const unsigned int& value, const unsigned int&)
{
	if (CDAPDock* const packet = NewPacket<CDAPDock>(factory, FLPACKET_CLIENT_DOCK))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

void IServerImpl::RequestCreateShip(unsigned int)
{
	if (CDAPRequestCreateShip* const packet = NewPacket<CDAPRequestCreateShip>(factory, FLPACKET_CLIENT_REQUESTCREATESHIP))
	{
		PushToServer(packet);
	}
}

void IServerImpl::PlayerLaunch(unsigned int ship, unsigned int)
{
	if (CDAPRequestLaunch* const packet = NewPacket<CDAPRequestLaunch>(factory, FLPACKET_CLIENT_REQUESTLAUNCH))
	{
		packet->unknown20 = ship;
		PushToServer(packet);
	}
}

void IServerImpl::LaunchComplete(unsigned int base_id, unsigned int ship)
{
	if (CDAPLaunchComplete* const packet = NewPacket<CDAPLaunchComplete>(factory, FLPACKET_CLIENT_LAUNCHCOMPLETE))
	{
		packet->unknown20 = base_id;
		packet->unknown24 = ship;
		PushToServer(packet);
	}
}

void IServerImpl::SystemSwitchOutComplete(unsigned int ship, unsigned int)
{
	if (CDAPSystemSwitchOutComplete* const packet = NewPacket<CDAPSystemSwitchOutComplete>(factory, FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE))
	{
		packet->unknown20 = ship;
		PushToServer(packet);
	}
}

void IServerImpl::JumpInComplete(unsigned int system_id, unsigned int ship)
{
	if (CDAPJumpInComplete* const packet = NewPacket<CDAPJumpInComplete>(factory, FLPACKET_CLIENT_JUMPINCOMPLETE))
	{
		packet->unknown20 = system_id;
		packet->unknown24 = ship;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Trading on bases (GF)
//--------------------------------------------------------------------------//

void IServerImpl::GFObjSelect(unsigned int value, unsigned int)
{
	if (CDAPGFSelectObject* const packet = NewPacket<CDAPGFSelectObject>(factory, FLPACKET_CLIENT_GFSELECTOBJECT))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

void IServerImpl::GFGoodBuy(const SGFGoodBuyInfo& info, unsigned int)
{
	if (CDAPGFGoodBuy* const packet = NewPacket<CDAPGFGoodBuy>(factory, FLPACKET_CLIENT_GFGOODBUY))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		packet->unknown2C = info.unknown0C;
		PushToServer(packet);
	}
}

void IServerImpl::GFGoodSell(const SGFGoodSellInfo& info, unsigned int)
{
	if (CDAPGFGoodSell* const packet = NewPacket<CDAPGFGoodSell>(factory, FLPACKET_CLIENT_GFGOODSELL))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		PushToServer(packet);
	}
}

void IServerImpl::GFGoodVaporized(const SGFGoodVaporizedInfo& info, unsigned int)
{
	if (CDAPGFGoodVaporized* const packet = NewPacket<CDAPGFGoodVaporized>(factory, FLPACKET_CLIENT_GFGOODVAPORIZED))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Missions, comms, the interface
//--------------------------------------------------------------------------//

void IServerImpl::MissionResponse(unsigned int value1, unsigned long value2, bool value3, unsigned int)
{
	if (CDAPMissionResponse* const packet = NewPacket<CDAPMissionResponse>(factory, FLPACKET_CLIENT_MISSIONRESPONSE))
	{
		packet->unknown20 = value1;
		packet->unknown24 = value2;
		packet->unknown28 = value3;
		PushToServer(packet);
	}
}

void IServerImpl::AbortMission(unsigned int, unsigned int value)
{
	if (CDAPAbortMission* const packet = NewPacket<CDAPAbortMission>(factory, FLPACKET_CLIENT_ABORT_MISSION))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

void IServerImpl::RequestEvent(int type, unsigned int ship, unsigned int target, unsigned int value1, unsigned long value2, unsigned int)
{
	if (CDAPRequestEvent* const packet = NewPacket<CDAPRequestEvent>(factory, FLPACKET_CLIENT_REQUEST_EVENT))
	{
		packet->unknown20 = static_cast<unsigned char>(type);
		packet->unknown24 = ship;
		packet->unknown28 = target;
		packet->unknown2C = value1;
		packet->unknown30 = static_cast<char>(value2);
		PushToServer(packet);
	}
}

void IServerImpl::RequestCancel(int type, unsigned int ship, unsigned int value1, unsigned long value2, unsigned int)
{
	if (CDAPRequestCancel* const packet = NewPacket<CDAPRequestCancel>(factory, FLPACKET_CLIENT_REQUEST_CANCEL))
	{
		packet->unknown20 = static_cast<unsigned char>(type);
		packet->unknown24 = ship;
		packet->unknown28 = value1;
		packet->unknown2C = static_cast<char>(value2);
		PushToServer(packet);
	}
}

void IServerImpl::Hail(unsigned int value1, unsigned int value2, unsigned int value3)
{
	if (CDAPHail* const packet = NewPacket<CDAPHail>(factory, FLPACKET_CLIENT_HAIL))
	{
		packet->unknown20 = value1;
		packet->unknown24 = value2;
		packet->unknown28 = value3;
		PushToServer(packet);
	}
}

void IServerImpl::CommComplete(unsigned int value1, unsigned int value2, unsigned int value3, CommResult result)
{
	if (CDAPCommComplete* const packet = NewPacket<CDAPCommComplete>(factory, FLPACKET_CLIENT_COMMCOMPLETE))
	{
		packet->unknown20 = value1;
		packet->unknown24 = value2;
		packet->unknown28 = value3;
		packet->unknown2C = static_cast<unsigned int>(result);
		PushToServer(packet);
	}
}

void IServerImpl::InterfaceItemUsed(unsigned int, unsigned int value)
{
	if (CDAPInterfaceItemUsed* const packet = NewPacket<CDAPInterfaceItemUsed>(factory, FLPACKET_CLIENT_INTERFACEITEMUSED))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

void IServerImpl::RTCDone(unsigned int, unsigned int value)
{
	if (CDAPRTCDone* const packet = NewPacket<CDAPRTCDone>(factory, FLPACKET_CLIENT_RTCDONE))
	{
		packet->unknown20 = value;
		PushToServer(packet);
	}
}

// The dialog's texts stay empty: the server knows them.
void IServerImpl::PopUpDialog(unsigned int, unsigned int button)
{
	if (CDAPPopUpDialog* const packet = NewPacket<CDAPPopUpDialog>(factory, FLPACKET_COMMON_POP_UP_DIALOG))
	{
		packet->button = button;
		PushToServer(packet);
	}
}

void IServerImpl::SetWeaponGroup(unsigned int, const std::string& groups)
{
	if (CDAPSetWeaponGroup* const packet = NewPacket<CDAPSetWeaponGroup>(factory, FLPACKET_COMMON_SET_WEAPON_GROUP))
	{
		packet->groups = groups;
		PushToServer(packet);
	}
}

void IServerImpl::SetVisitedState(unsigned int, const std::vector<VisitEntry>& visits)
{
	if (CDAPSetVisitedState* const packet = NewPacket<CDAPSetVisitedState>(factory, FLPACKET_COMMON_SET_VISITED_STATE))
	{
		packet->visits = visits;
		PushToServer(packet);
	}
}

void IServerImpl::RequestBestPath(unsigned int, const BestPath& request)
{
	if (CDAPRequestBestPath* const packet = NewPacket<CDAPRequestBestPath>(factory, FLPACKET_COMMON_REQUEST_BEST_PATH))
	{
		packet->path = request;
		PushToServer(packet);
	}
}

void IServerImpl::RequestPlayerStats(unsigned int)
{
	if (CDAPRequestPlayerStats* const packet = NewPacket<CDAPRequestPlayerStats>(factory, FLPACKET_COMMON_REQUEST_PLAYER_STATS))
	{
		PushToServer(packet);
	}
}

void IServerImpl::RequestGroupPositions(unsigned int)
{
	if (CDAPRequestGroupPositions* const packet = NewPacket<CDAPRequestGroupPositions>(factory, FLPACKET_COMMON_REQUEST_GROUP_POSITIONS))
	{
		PushToServer(packet);
	}
}

void IServerImpl::SetMissionLog(unsigned int, const MissionLogData& log)
{
	if (CDAPSetMissionLog* const packet = NewPacket<CDAPSetMissionLog>(factory, FLPACKET_COMMON_SET_MISSION_LOG))
	{
		packet->log = log;
		PushToServer(packet);
	}
}

void IServerImpl::SetInterfaceState(unsigned int, int state)
{
	if (CDAPSetInterfaceState* const packet = NewPacket<CDAPSetInterfaceState>(factory, FLPACKET_COMMON_SET_INTERFACE_STATE))
	{
		packet->state = state;
		PushToServer(packet);
	}
}

void IServerImpl::RequestRankLevel(unsigned int)
{
	if (CDAPRequestRankLevel* const packet = NewPacket<CDAPRequestRankLevel>(factory, FLPACKET_COMMON_REQUEST_RANK_LEVEL))
	{
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// Trading between players: one packet type, the event says which call
//--------------------------------------------------------------------------//

void IServerImpl::InitiateTrade(unsigned int, unsigned int target)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_INITIATE;
		packet->unknown28 = target;
		PushToServer(packet);
	}
}

void IServerImpl::TerminateTrade(unsigned int, int accepted)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_TERMINATE;
		packet->unknown24 = static_cast<unsigned int>(accepted);
		PushToServer(packet);
	}
}

void IServerImpl::AcceptTrade(unsigned int, bool accept)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_ACCEPT;
		packet->unknown30 = accept;
		PushToServer(packet);
	}
}

void IServerImpl::SetTradeMoney(unsigned int, unsigned long money)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_SET_MONEY;
		packet->unknown2C = money;
		PushToServer(packet);
	}
}

void IServerImpl::AddTradeEquip(unsigned int, const EquipDesc& item)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_ADD_EQUIP;
		packet->unknown34 = item.get_arch_id();
		packet->unknown38 = static_cast<unsigned int>(item.get_count());
		packet->unknown3C = item.get_status();
		packet->unknown40 = item.get_id();
		PushToServer(packet);
	}
}

void IServerImpl::DelTradeEquip(unsigned int, const EquipDesc& item)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_DEL_EQUIP;
		packet->unknown34 = item.get_arch_id();
		packet->unknown38 = static_cast<unsigned int>(item.get_count());
		packet->unknown40 = item.get_id();
		PushToServer(packet);
	}
}

void IServerImpl::RequestTrade(unsigned int, unsigned int target)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_REQUEST;
		packet->unknown28 = target;
		PushToServer(packet);
	}
}

void IServerImpl::StopTradeRequest(unsigned int client)
{
	if (CDAPPlayerTrade* const packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = PLAYERTRADE_STOP_REQUEST;
		packet->unknown28 = client;
		PushToServer(packet);
	}
}

//--------------------------------------------------------------------------//
// IChatServer
//--------------------------------------------------------------------------//

// As shipped: the sender is not filled in (the server knows it).
void IServerImpl::SubmitChat(CHAT_ID, unsigned long size, const void* rdl, CHAT_ID to, int)
{
	if (CDAPChatMsg* const packet = NewPacket<CDAPChatMsg>(factory, FLPACKET_COMMON_CHATMSG))
	{
		packet->SetData(rdl, size);
		packet->to = to;
		PushToServer(packet);
	}
}
