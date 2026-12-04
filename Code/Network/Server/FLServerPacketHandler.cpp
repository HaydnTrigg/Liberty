#include "IClientImpl.h"

#include <DACOM.h>

#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Network/EquipItemConvert.h>
#include <Network/FLPacketClient.h>
#include <Network/FLPacketCommon.h>

/*
 * FLServerPacketHandler.cpp
 *
 * The packets a client sends, executed on the server: HandlePacket turns each
 * one back into the IServer (or IChatServer) call it stands for. The name of
 * the file is the shipped one.
 *
 * The client's debugging packets are refused with an error message, as the
 * release builds of the game did. A packet type the switch does not know
 * (FLPACKET_CLIENT_GFREQUESTSHIPINFO, and every server packet) is released
 * without a call.
 */

// The game's list of the items of a packet.
static void GetEquipment(EquipDescList& list, const CDAPEquipListPacket* packet)
{
	for (const PacketEquipItem* item : packet->equipment.GetItems())
	{
		list.equip.push_back(EquipDesc());
		GetEquipDesc(list.equip.back(), *item);
	}
}

// One item of the trade window: archetype, count, health and sub-object id
// (the server does not look at the health of an item that is taken out).
static EquipDesc GetTradeItem(const CDAPPlayerTrade* p, bool status)
{
	EquipDesc item;

	item.set_arch_id(p->unknown34);
	item.set_count(p->unknown38);
	if (status)
	{
		item.set_status(p->unknown3C);
	}
	item.set_id(p->unknown40);
	return item;
}

static void HandlePlayerTrade(const CDAPPlayerTrade* p, unsigned int client)
{
	switch (p->unknown20)
	{
	case 0x01:
		g_pServer->InitiateTrade(client, p->unknown28);
		break;

	case 0x02:
		g_pServer->TerminateTrade(client, p->unknown24);
		break;

	case 0x40:
		g_pServer->AcceptTrade(client, p->unknown30);
		break;

	case 0x04:
		g_pServer->SetTradeMoney(client, p->unknown2C);
		break;

	case 0x08:
		g_pServer->AddTradeEquip(client, GetTradeItem(p, true));
		break;

	case 0x10:
		g_pServer->DelTradeEquip(client, GetTradeItem(p, false));
		break;

	case 0x20:
		g_pServer->RequestTrade(client, p->unknown28);
		break;

	case 0x80:
		// As shipped: the server is given the other player, not the one
		// that stops asking.
		g_pServer->StopTradeRequest(p->unknown28);
		break;
	}
}

static void HandleCommonPacket(CDAPacket* packet, unsigned int client)
{
	switch (packet->type)
	{
	case FLPACKET_COMMON_TRACTOROBJECTS:
		{
			const CDAPTractorObjects* p = static_cast<CDAPTractorObjects*>(packet);
			XTractorObjects info;

			info.ship = p->ship;
			info.unknown04 = p->unknown24;
			info.objects = p->objects;
			g_pServer->TractorObjects(client, info);
		}
		break;

	case FLPACKET_COMMON_FIREWEAPON:
		{
			const CDAPFireWeapon* p = static_cast<CDAPFireWeapon*>(packet);
			XFireWeaponInfo info;

			info.object = p->object;
			info.target = Vector(p->target.x, p->target.y, p->target.z);
			info.hpIds = p->hpIds;
			g_pServer->FireWeapon(client, info);
		}
		break;

	case FLPACKET_COMMON_SET_WEAPON_GROUP:
		g_pServer->SetWeaponGroup(client, static_cast<CDAPSetWeaponGroup*>(packet)->groups);
		break;

	case FLPACKET_COMMON_SET_VISITED_STATE:
		g_pServer->SetVisitedState(client, static_cast<CDAPSetVisitedState*>(packet)->visits);
		break;

	case FLPACKET_COMMON_REQUEST_BEST_PATH:
		g_pServer->RequestBestPath(client, static_cast<CDAPRequestBestPath*>(packet)->path);
		break;

	case FLPACKET_COMMON_REQUEST_PLAYER_STATS:
		g_pServer->RequestPlayerStats(client);
		break;

	case FLPACKET_COMMON_POP_UP_DIALOG:
		g_pServer->PopUpDialog(client, static_cast<CDAPPopUpDialog*>(packet)->button);
		break;

	case FLPACKET_COMMON_REQUEST_GROUP_POSITIONS:
		g_pServer->RequestGroupPositions(client);
		break;

	case FLPACKET_COMMON_SET_MISSION_LOG:
		g_pServer->SetMissionLog(client, static_cast<CDAPSetMissionLog*>(packet)->log);
		break;

	case FLPACKET_COMMON_SET_INTERFACE_STATE:
		g_pServer->SetInterfaceState(client, static_cast<CDAPSetInterfaceState*>(packet)->state);
		break;

	case FLPACKET_COMMON_REQUEST_RANK_LEVEL:
		g_pServer->RequestRankLevel(client);
		break;

	case FLPACKET_COMMON_PLAYER_TRADE:
		HandlePlayerTrade(static_cast<CDAPPlayerTrade*>(packet), client);
		break;

	case FLPACKET_COMMON_SETTARGET:
		{
			const CDAPSetTarget* p = static_cast<CDAPSetTarget*>(packet);
			XSetTarget info;

			info.ship = p->ship;
			info.target = p->target;
			info.slot = p->slot;
			info.subObjID = p->subObjID;
			g_pServer->SetTarget(client, info);
		}
		break;

	case FLPACKET_COMMON_CHATMSG:
		{
			// The sender is always the client the message came from.
			const CDAPChatMsg* p = static_cast<CDAPChatMsg*>(packet);
			g_pChatServer->SubmitChat(CHAT_ID(client), p->dataSize, p->data, p->to, -1);
		}
		break;

	case FLPACKET_COMMON_ACTIVATEEQUIP:
		{
			const CDAPActivateEquip* p = static_cast<CDAPActivateEquip*>(packet);
			XActivateEquip info;

			info.ship = p->ship;
			info.activate = p->activate;
			info.id = p->id;
			g_pServer->ActivateEquip(client, info);
		}
		break;

	case FLPACKET_COMMON_ACTIVATECRUISE:
		{
			const CDAPActivateCruise* p = static_cast<CDAPActivateCruise*>(packet);
			XActivateCruise info;

			info.ship = p->ship;
			info.activate = p->activate;
			info.unknown05 = p->unknown25;
			g_pServer->ActivateCruise(client, info);
		}
		break;

	case FLPACKET_COMMON_ACTIVATETHRUSTERS:
		{
			const CDAPActivateThrusters* p = static_cast<CDAPActivateThrusters*>(packet);
			XActivateThrusters info;

			info.ship = p->ship;
			info.activate = p->activate;
			g_pServer->ActivateThrusters(client, info);
		}
		break;

	case FLPACKET_COMMON_GOTRADELANE:
		{
			const CDAPGoTradelane* p = static_cast<CDAPGoTradelane*>(packet);
			XGoTradelane info;

			info.ship = p->ship;
			info.ring1 = p->ring1;
			info.ring2 = p->ring2;
			info.instant = p->instant;
			g_pServer->GoTradelane(client, info);
		}
		break;

	case FLPACKET_COMMON_STOPTRADELANE:
		{
			const CDAPStopTradelane* p = static_cast<CDAPStopTradelane*>(packet);
			g_pServer->StopTradelane(client, p->ship, p->ring1, p->ring2);
		}
		break;

	case FLPACKET_COMMON_JETTISONCARGO:
		{
			const CDAPJettisonCargo* p = static_cast<CDAPJettisonCargo*>(packet);
			XJettisonCargo info;

			info.ship = p->ship;
			info.slot = p->slot;
			info.count = p->count;
			g_pServer->JettisonCargo(client, info);
		}
		break;

	case FLPACKET_COMMON_UPDATEOBJECT:
		{
			const UpdateObjectData& data = static_cast<CDAPUpdateObject*>(packet)->data;
			SSPObjUpdateInfo info;

			info.pos = Vector(data.pos.x, data.pos.y, data.pos.z);
			info.dir.w = data.dir.w;
			info.dir.x = data.dir.x;
			info.dir.y = data.dir.y;
			info.dir.z = data.dir.z;
			info.objID = data.objID;
			info.state = data.state;
			info.timestamp = data.timestamp;
			info.throttle = data.throttle;
			g_pServer->SPObjUpdate(info, client);
		}
		break;
	}
}

static void HandleClientPacket(CDAPacket* packet, unsigned int client)
{
	switch (packet->type)
	{
	case FLPACKET_CLIENT_COMMCOMPLETE:
		{
			const CDAPCommComplete* p = static_cast<CDAPCommComplete*>(packet);
			g_pServer->CommComplete(p->unknown20, p->unknown24, p->unknown28, static_cast<CommResult>(p->unknown2C));
		}
		break;

	case FLPACKET_CLIENT_DBGDESTROYOBJECT:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGDESTROYOBJECT encountered in Final Release mode");
		break;

	case FLPACKET_CLIENT_DBGRELOCATE_SHIP:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGRELOCATE_SHIP encountered in Final Release mode");
		break;

	case FLPACKET_CLIENT_DBGCONSOLE:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGCONSOLE encountered in release mode");
		break;

	case FLPACKET_CLIENT_DBGLOADSYSTEM:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGLOADSYSTEM encountered in release mode");
		break;

	case FLPACKET_CLIENT_DBGFREESYSTEM:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGFREESYSTEM encountered in release mode");
		break;

	case FLPACKET_CLIENT_DBGCREATESHIP:
		GENERAL_ERROR("FLPACKET_CLIENT_DBGCREATESHIP encountered in release mode");
		break;

	case FLPACKET_CLIENT_DOCK:
		g_pServer->Dock(static_cast<CDAPDock*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_MINEASTEROID:
		{
			const CDAPMineAsteroid* p = static_cast<CDAPMineAsteroid*>(packet);
			g_pServer->MineAsteroid(p->systemID, Vector(p->pos.x, p->pos.y, p->pos.z), p->crateID, p->lootID, p->count, client);
		}
		break;

	case FLPACKET_CLIENT_SETMANEUVER:
		{
			const CDAPSetManeuver* p = static_cast<CDAPSetManeuver*>(packet);
			XSetManeuver info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			g_pServer->SetManeuver(client, info);
		}
		break;

	case FLPACKET_CLIENT_REQSHIPARCH:
		g_pServer->ReqShipArch(static_cast<CDAPReqShipArch*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_REQEQUIPMENT:
		{
			EquipDescList equipment;

			GetEquipment(equipment, static_cast<CDAPReqEquipment*>(packet));
			g_pServer->ReqEquipment(equipment, client);
		}
		break;

	case FLPACKET_CLIENT_REQCARGO:
		{
			EquipDescList cargo;

			GetEquipment(cargo, static_cast<CDAPReqCargo*>(packet));
			g_pServer->ReqCargo(cargo, client);
		}
		break;

	case FLPACKET_CLIENT_REQADDITEM:
		{
			const CDAPReqAddItem* p = static_cast<CDAPReqAddItem*>(packet);
			g_pServer->ReqAddItem(p->goodID, p->hardpoint, p->count, p->status, p->mounted, client);
		}
		break;

	case FLPACKET_CLIENT_REQREMOVEITEM:
		{
			const CDAPReqRemoveItem* p = static_cast<CDAPReqRemoveItem*>(packet);
			g_pServer->ReqRemoveItem(static_cast<unsigned short>(p->unknown20), p->unknown24, client);
		}
		break;

	case FLPACKET_CLIENT_REQMODIFYITEM:
		{
			const CDAPReqModifyItem* p = static_cast<CDAPReqModifyItem*>(packet);
			g_pServer->ReqModifyItem(static_cast<unsigned short>(p->slotID), p->hardpoint, p->count, p->status, p->mounted, client);
		}
		break;

	case FLPACKET_CLIENT_REQSETCASH:
		g_pServer->ReqSetCash(static_cast<CDAPReqSetCash*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_SAVEGAME:
		{
			const CDAPSaveGame* p = static_cast<CDAPSaveGame*>(packet);
			g_pServer->SaveGame(p->id, p->description, client);
		}
		break;

	case FLPACKET_CLIENT_MISSIONSAVEB:
		g_pServer->MissionSaveB(client, static_cast<CDAPMissionSaveB*>(packet)->unknown20);
		break;

	case FLPACKET_CLIENT_REQCHANGECASH:
		g_pServer->ReqChangeCash(static_cast<CDAPReqChangeCash*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_LOGIN:
		{
			// The server takes the first 39 characters of the account and the
			// first 15 of the second string.
			const SLoginData& data = static_cast<CDAPLogin*>(packet)->data;
			SLoginInfo info = {};

			wcsncpy(reinterpret_cast<wchar_t*>(info.account), AsWide(data.account), 40);
			wcsncpy(reinterpret_cast<wchar_t*>(info.unknownA0), AsWide(data.unknown200), 16);
			info.unknownC0 = data.unknown400;
			info.account[39] = 0;
			info.unknownA0[15] = 0;
			g_pServer->Login(info, client);
		}
		break;

	case FLPACKET_CLIENT_REQUESTCHARINFO:
		g_pServer->CharacterInfoReq(client, false);
		break;

	case FLPACKET_CLIENT_SKIP_AUTOSAVE:
		g_pServer->CharacterSkipAutosave(client);
		break;

	case FLPACKET_CLIENT_SELECTCHARACTER:
		g_pServer->CharacterSelect(static_cast<CDAPSelectCharacter*>(packet)->id, client);
		break;

	case FLPACKET_CLIENT_REQUESTNEWCHARINFO:
		g_pServer->NewCharacterInfoReq(client);
		break;

	case FLPACKET_CLIENT_CREATENEWCHAR:
		g_pServer->CreateNewCharacter(static_cast<CDAPCreateNewChar*>(packet)->data, client);
		break;

	case FLPACKET_CLIENT_DESTROYCHAR:
		g_pServer->DestroyCharacter(static_cast<CDAPDestroyChar*>(packet)->id, client);
		break;

	case FLPACKET_CLIENT_ENTERBASE:
		g_pServer->BaseEnter(static_cast<CDAPEnterBase*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_MUNCOLLISION:
		{
			const CDAPMunCollision* p = static_cast<CDAPMunCollision*>(packet);
			SSPMunitionCollisionInfo info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			info.unknown0C = p->unknown2C;
			info.pos = Vector(p->pos.x, p->pos.y, p->pos.z);
			g_pServer->SPMunitionCollision(info, client);
		}
		break;

	case FLPACKET_CLIENT_GFGOODBUY:
		{
			const CDAPGFGoodBuy* p = static_cast<CDAPGFGoodBuy*>(packet);
			SGFGoodBuyInfo info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			info.unknown0C = p->unknown2C;
			g_pServer->GFGoodBuy(info, client);
		}
		break;

	case FLPACKET_CLIENT_MISSIONRESPONSE:
		{
			const CDAPMissionResponse* p = static_cast<CDAPMissionResponse*>(packet);
			g_pServer->MissionResponse(p->unknown20, p->unknown24, p->unknown28, client);
		}
		break;

	case FLPACKET_CLIENT_GFGOODSELL:
		{
			const CDAPGFGoodSell* p = static_cast<CDAPGFGoodSell*>(packet);
			SGFGoodSellInfo info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			g_pServer->GFGoodSell(info, client);
		}
		break;

	case FLPACKET_CLIENT_GFGOODVAPORIZED:
		{
			const CDAPGFGoodVaporized* p = static_cast<CDAPGFGoodVaporized*>(packet);
			SGFGoodVaporizedInfo info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			g_pServer->GFGoodVaporized(info, client);
		}
		break;

	case FLPACKET_CLIENT_GFSELECTOBJECT:
		g_pServer->GFObjSelect(static_cast<CDAPGFSelectObject*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_BADLANDSOBJCOLLISION:
		{
			const CDAPBadLandsObjCollision* p = static_cast<CDAPBadLandsObjCollision*>(packet);
			SSPBadLandsObjCollisionInfo info;

			info.unknown00 = p->unknown28;
			info.unknown04 = p->unknown20;
			info.unknown08 = p->unknown24;
			g_pServer->SPBadLandsObjCollision(info, client);
		}
		break;

	case FLPACKET_CLIENT_OBJCOLLISION:
		{
			const CDAPObjCollision* p = static_cast<CDAPObjCollision*>(packet);
			SSPObjCollisionInfo info;

			info.unknown00 = p->unknown28;
			info.unknown04 = p->unknown2C;
			info.unknown08 = p->unknown20;
			info.unknown0C = p->unknown24;
			info.unknown10 = p->unknown30;
			g_pServer->SPObjCollision(info, client);
		}
		break;

	case FLPACKET_CLIENT_EXITBASE:
		g_pServer->BaseExit(static_cast<CDAPExitBase*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_ENTERLOCATION:
		g_pServer->LocationEnter(static_cast<CDAPEnterLocation*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_EXITLOCATION:
		g_pServer->LocationExit(static_cast<CDAPExitLocation*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_REQUESTBASEINFO:
		{
			const CDAPRequestBaseInfo* p = static_cast<CDAPRequestBaseInfo*>(packet);
			g_pServer->BaseInfoRequest(p->unknown20, client, p->unknown24);
		}
		break;

	case FLPACKET_CLIENT_REQUESTLOCATIONINFO:
		{
			const CDAPRequestLocationInfo* p = static_cast<CDAPRequestLocationInfo*>(packet);
			g_pServer->LocationInfoRequest(p->unknown20, client, p->unknown24);
		}
		break;

	case FLPACKET_CLIENT_REQUEST_EVENT:
		{
			const CDAPRequestEvent* p = static_cast<CDAPRequestEvent*>(packet);
			g_pServer->RequestEvent(p->unknown20, p->unknown24, p->unknown28, p->unknown2C, p->unknown30, client);
		}
		break;

	case FLPACKET_CLIENT_REQUEST_CANCEL:
		{
			const CDAPRequestCancel* p = static_cast<CDAPRequestCancel*>(packet);
			g_pServer->RequestCancel(p->unknown20, p->unknown24, p->unknown28, p->unknown2C, client);
		}
		break;

	case FLPACKET_CLIENT_REQUEST_USE_ITEM:
		{
			const CDAPRequestUseItem* p = static_cast<CDAPRequestUseItem*>(packet);
			SSPUseItem info;

			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown06 = p->unknown26;
			g_pServer->SPRequestUseItem(info, client);
		}
		break;

	case FLPACKET_CLIENT_REQINVINCIBILITY:
		{
			const CDAPReqInvincibility* p = static_cast<CDAPReqInvincibility*>(packet);
			g_pServer->SPRequestInvincibility(p->unknown20, p->unknown25, static_cast<InvincibilityReason>(p->unknown24), client);
		}
		break;

	case FLPACKET_CLIENT_CARGOSCAN:
		{
			const CDAPCargoScan* p = static_cast<CDAPCargoScan*>(packet);
			g_pServer->SPScanCargo(p->unknown20, p->unknown24, client);
		}
		break;

	case FLPACKET_CLIENT_SYSTEM_SWITCH_OUT_COMPLETE:
		g_pServer->SystemSwitchOutComplete(static_cast<CDAPSystemSwitchOutComplete*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_REQUESTLAUNCH:
		g_pServer->PlayerLaunch(static_cast<CDAPRequestLaunch*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_REQUESTCREATESHIP:
		g_pServer->RequestCreateShip(client);
		break;

	case FLPACKET_CLIENT_INTERFACEITEMUSED:
		g_pServer->InterfaceItemUsed(client, static_cast<CDAPInterfaceItemUsed*>(packet)->unknown20);
		break;

	case FLPACKET_CLIENT_RTCDONE:
		g_pServer->RTCDone(client, static_cast<CDAPRTCDone*>(packet)->unknown20);
		break;

	case FLPACKET_CLIENT_ABORT_MISSION:
		g_pServer->AbortMission(client, static_cast<CDAPAbortMission*>(packet)->unknown20);
		break;

	case FLPACKET_CLIENT_LAUNCHCOMPLETE:
		{
			const CDAPLaunchComplete* p = static_cast<CDAPLaunchComplete*>(packet);
			g_pServer->LaunchComplete(p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_CLIENT_JUMPINCOMPLETE:
		{
			const CDAPJumpInComplete* p = static_cast<CDAPJumpInComplete*>(packet);
			g_pServer->JumpInComplete(p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_CLIENT_HAIL:
		{
			const CDAPHail* p = static_cast<CDAPHail*>(packet);
			g_pServer->Hail(p->unknown20, p->unknown24, p->unknown28);
		}
		break;

	case FLPACKET_CLIENT_REQCOLLISIONGROUPS:
		g_pServer->ReqCollisionGroups(static_cast<CDAPReqCollisionGroups*>(packet)->GetGroups(), client);
		break;

	case FLPACKET_CLIENT_REQHULLSTATUS:
		g_pServer->ReqHullStatus(static_cast<CDAPReqHullStatus*>(packet)->unknown20, client);
		break;

	case FLPACKET_CLIENT_REQDIFFICULTYSCALE:
		g_pServer->ReqDifficultyScale(static_cast<CDAPReqDifficultyScale*>(packet)->unknown20, client);
		break;
	}
}

void IClientImpl::HandlePacket(unsigned int client, CDAPacket* packet)
{
	switch (packet->type >> 16)
	{
	case PACKET_COMMON:
		HandleCommonPacket(packet, client);
		break;

	case PACKET_CLIENT:
		HandleClientPacket(packet, client);
		break;
	}

	packet->Release();
}
