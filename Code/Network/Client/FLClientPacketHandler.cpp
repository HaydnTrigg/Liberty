#include "ServerStub.h"

#include <string.h>

#include <algorithm>
#include <iterator>
#include <type_traits>
#include <vector>

#include <Common/Common.h>
#include <Common/Reputation.h>
#include <Network/EquipItemConvert.h>
#include <Network/FLPacketCommon.h>
#include <Network/FLPacketServer.h>

/*
 * FLClientPacketHandler.cpp
 *
 * IServerImpl::HandlePacket, the client's end of what the server sends: a
 * packet is turned back into the structure of the IClient call it stands
 * for, the call is made on g_pClient (g_pChatClient for chat) with the client
 * id 1, and the packet is released.
 *
 * What the handler allocates for a call (the arrays behind pointer members,
 * the character list, the costume hint) it frees after the call; the client
 * copies what it keeps.
 *
 * Where this differs from the shipped handler:
 *   - A costume takes at most the 8 accessories it has room for; the shipped
 *     handler copies as many as the packet has, past the end of it.
 *   - Names and scripts are copied within the size of the member they go to:
 *     SETREPUTATION's name (23 characters, as many as Common keeps of it),
 *     SETGROUPFEELINGS' name (15 characters, which is all the client reads of
 *     it), REQUESTSPACESCRIPT's script (259 characters); each is terminated.
 *     The shipped handler copies the whole string.
 *   - Members the shipped handler leaves uninitialised are zero (the rank of
 *     SETREPUTATION, the script of a REQUESTSPACESCRIPT without one, ...), and
 *     an empty array is passed as a null pointer.
 *   - The relations of SETGROUPFEELINGS are freed after the call; the shipped
 *     handler leaks them.
 */

// A costume has room for this many accessories.
constexpr unsigned int COSTUME_ACCESSORIES = std::extent_v<decltype(Costume::accessory)>;

// The game's costume from the packet's.
static void GetCostume(Costume& costume, const PacketCostume& from)
{
	costume.head = from.head;
	costume.body = from.body;
	costume.leftHand = from.leftHand;
	costume.rightHand = from.rightHand;
	costume.accessories = static_cast<int>((std::min)(from.accessories, COSTUME_ACCESSORIES));
	for (int i = 0; i < costume.accessories; i++)
	{
		costume.accessory[i] = from.accessory[i];
	}
}

// The packet's list of equipment as the game's.
static void GetEquipDescs(const PacketEquipList& list, EquipDescVector& equipment)
{
	const PacketEquipItems& items = list.GetItems();
	equipment.equip.reserve(items.size());
	for (const PacketEquipItem* item : items)
	{
		if (item != nullptr)
		{
			EquipDesc desc;
			GetEquipDesc(desc, *item);
			equipment.equip.push_back(desc);
		}
	}
}

// What the packets of a new ship and of a new solar have in common.
static void GetCreateObject(const CDAPCreateObjectPacket* packet, CEqObjCreateInfo& info)
{
	info.id = packet->id;
	info.archID = packet->archID;
	info.base = packet->unknown28;
	info.vibe = packet->rep;
	GetCostume(info.costume, packet->costume);
	info.voiceID = packet->voiceID;
	info.hitPts = packet->hitPoints;
	info.unknown6C = packet->unknown6C;
	info.pos.set(packet->pos.x, packet->pos.y, packet->pos.z);
	info.orientation.set(packet->dir.w, packet->dir.x, packet->dir.y, packet->dir.z);
	for (const PacketEquipItem* item : packet->equipment.GetItems())
	{
		EquipDesc desc;
		GetEquipDesc(desc, *item);
		info.equipment.equip.push_back(desc);
	}
	info.collisionGroups = packet->groups;
	info.damage = packet->damage;
}

// In multiplayer the client learns the name, affiliation and attitude of a
// ship or solar with the object; in single player it shares the server's
// reputation database.
static void SetReputation(int vibe, const FmtStr& firstName, const FmtStr& secondName, const unsigned short* name,
	unsigned int affiliation, float attitude)
{
	Reputation::Vibe::EnsureExists(vibe);
	Reputation::Vibe::SetName(vibe, firstName, secondName, name);
	Reputation::Vibe::SetAffiliation(vibe, affiliation, false);
	Reputation::Vibe::SetAttitudeTowardsPlayer(vibe, attitude);
}

// The relations of a packet as the array the interface structures point at.
static std::vector<FLPACKET_REPRELATION> GetRelations(const std::list<FLPACKET_REPRELATION*>& list)
{
	std::vector<FLPACKET_REPRELATION> relations;
	relations.reserve(list.size());
	for (const FLPACKET_REPRELATION* relation : list)
	{
		if (relation != nullptr)
		{
			relations.push_back(*relation);
		}
	}
	return relations;
}

//--------------------------------------------------------------------------//
// The cases with more to do than copy a few values
//--------------------------------------------------------------------------//

static void HandlePlayerTrade(const CDAPPlayerTrade* p)
{
	switch (p->unknown20)
	{
	case PLAYERTRADE_INITIATE:
		g_pClient->PlayerInitiateTrade(1, p->unknown28);
		break;

	case PLAYERTRADE_TERMINATE:
		g_pClient->PlayerTradeTarget(1, p->unknown24);
		break;

	case PLAYERTRADE_ACCEPT:
		g_pClient->PlayerAcceptTrade(1, p->unknown28, p->unknown30);
		break;

	case PLAYERTRADE_SET_MONEY:
		g_pClient->PlayerSetTradeMoney(1, p->unknown28, p->unknown2C);
		break;

	case PLAYERTRADE_ADD_EQUIP:
		{
			EquipDesc item;
			item.set_arch_id(p->unknown34);
			item.set_count(static_cast<int>(p->unknown38));
			item.set_status(p->unknown3C);
			item.set_id(p->unknown40);
			g_pClient->PlayerAddTradeEquip(1, p->unknown28, item);
		}
		break;

	case PLAYERTRADE_DEL_EQUIP:
		{
			EquipDesc item;
			item.set_arch_id(p->unknown34);
			item.set_count(static_cast<int>(p->unknown38));
			item.set_id(p->unknown40);
			g_pClient->PlayerRemoveTradeEquip(1, p->unknown28, item);
		}
		break;

	case PLAYERTRADE_REQUEST:
		g_pClient->PlayerRequestTrade(1, p->unknown28);
		break;

	case PLAYERTRADE_STOP_REQUEST:
		g_pClient->PlayerStopTradeRequest(1, p->unknown28);
		break;
	}
}

static void HandleCreateLoot(const CDAPCreateLoot* p)
{
	if (p->items.empty())
	{
		return;
	}

	std::vector<FLPACKET_CREATELOOT_ITEM> items(p->items.size());
	auto out = items.begin();
	for (const CDAPCreateLoot::Item& item : p->items)
	{
		out->id = item.unknown00;
		out->contentsArchID = item.unknown04;
		out->contentsHitPts = item.unknown08;
		out->units = item.unknown0C;
		out->archID = item.unknown10;
		out->hitPts = item.unknown14;
		out->name = item.unknown18;
		out->position.set(item.unknown1C.x, item.unknown1C.y, item.unknown1C.z);
		out->velocity.set(item.unknown28.x, item.unknown28.y, item.unknown28.z);
		out->orientation.set(item.unknown34.w, item.unknown34.x, item.unknown34.y, item.unknown34.z);
		out->flagged = item.unknown44;
		out->temporary = item.unknown45;
		++out;
	}

	FLPACKET_CREATELOOT info;
	info.ownerID = p->unknown20;
	info.unknown04 = p->unknown24;
	info.count = static_cast<unsigned char>(items.size());
	info.items = items.data();
	g_pClient->Send_FLPACKET_SERVER_CREATELOOT(1, info);
}

static void HandleSetReputation(const CDAPSetReputation* p)
{
	FLPACKET_SETREPUTATION info;
	info.vibe = static_cast<int>(p->target);
	info.attitude = p->unknown30;
	info.affiliation = p->affiliation;
	info.rank = 0;
	info.firstName = p->firstName;
	info.secondName = p->secondName;
	if (p->name != nullptr)
	{
		size_t i = 0;
		for (; i < std::size(info.name) - 1 && p->name[i] != 0; i++)
		{
			info.name[i] = p->name[i];
		}
		info.name[i] = 0;
	}

	std::vector<FLPACKET_REPRELATION> relations = GetRelations(p->relations);
	info.relationCount = static_cast<unsigned char>(relations.size());
	info.relations = relations.empty() ? nullptr : relations.data();
	g_pClient->Send_FLPACKET_SERVER_SETREPUTATION(1, info);
}

static void HandleSetGroupFeelings(const CDAPSetGroupFeelings* p)
{
	FLPACKET_SETGROUPFEELINGS info = {};
	if (p->name != nullptr)
	{
		strncpy(info.name, p->name, (std::min)(static_cast<size_t>(p->nameLength), sizeof(info.name) - 1));
	}

	std::vector<FLPACKET_REPRELATION> relations = GetRelations(p->relations);
	info.relationCount = static_cast<unsigned char>(relations.size());
	info.relations = relations.empty() ? nullptr : relations.data();
	g_pClient->Send_FLPACKET_SERVER_SETGROUPFEELINGS(1, info);
}

static void HandleSetMissionObjectives(const CDAPSetMissionObjectives* p)
{
	FLPACKET_SETMISSIONOBJECTIVES info;
	info.unknown00 = p->unknown20;
	info.unknown0C = p->unknown28;
	info.unknown24 = p->unknown30;
	info.unknown3C = static_cast<unsigned char>(p->unknown24);

	std::vector<FLPACKET_MISSIONOBJECTIVE> objectives(p->objectives.size());
	auto out = objectives.begin();
	for (const CDAPSetMissionObjectives::Objective* objective : p->objectives)
	{
		out->unknown18 = objective->unknown00;
		out->text = objective->text;
		++out;
	}
	info.objectiveCount = static_cast<unsigned int>(objectives.size());
	info.objectives = objectives.empty() ? nullptr : objectives.data();
	g_pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(1, info);
}

static void HandleRequestSpaceScript(const CDAPRequestSpaceScript* p)
{
	FLPACKET_REQUESTSPACESCRIPT info = {};
	info.unknown000 = p->unknown20;
	info.unknown108 = p->unknown28;
	info.unknown114 = p->unknown34 ? 1 : 2;
	if (p->script != nullptr)
	{
		strncpy(info.script, p->script, sizeof(info.script) - 1);
	}
	g_pClient->Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(1, info);
}

static void HandleMiscObjUpdate(CDAPMiscObjUpdate* p)
{
	if (p->flags & MISCOBJ_UNKNOWN54)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_2(1, p->unknown28, p->unknown54);
	}
	if (p->flags & MISCOBJ_UNKNOWN34)
	{
		if (p->flags & MISCOBJ_UNKNOWN24)
		{
			g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_4(1, p->unknown24, p->unknown34);
		}
		else
		{
			g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_6(1, p->unknown28, p->unknown34);
		}
	}
	if (p->flags & MISCOBJ_UNKNOWN38)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_7(1, p->unknown38, p->unknown3C);
	}
	if (p->flags & MISCOBJ_UNKNOWN40)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE(1, p->unknown40);
	}
	if (p->flags & MISCOBJ_UNKNOWN2C)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_3(1, p->unknown24, p->unknown2C);
	}
	if (p->flags & MISCOBJ_UNKNOWN30)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_5(1, p->unknown24, p->unknown30);
	}
	if (p->flags & MISCOBJ_UNKNOWN58)
	{
		g_pClient->Send_FLPACKET_SERVER_MISCOBJUPDATE_8(1, p->unknown58);
	}
}

//--------------------------------------------------------------------------//
// IServerImpl
//--------------------------------------------------------------------------//

void IServerImpl::HandlePacket(CDAPacket* packet)
{
	switch (packet->type)
	{
	//----------------------------------------------------------------------//
	// Either way
	//----------------------------------------------------------------------//

	case FLPACKET_COMMON_UPDATEOBJECT:
		{
			const UpdateObjectData& data = static_cast<CDAPUpdateObject*>(packet)->data;
			SSPObjUpdateInfoSimple info = {};
			info.objID = data.objID;
			info.dir.set(data.dir.w, data.dir.x, data.dir.y, data.dir.z);
			info.pos.set(data.pos.x, data.pos.y, data.pos.z);
			info.timestamp = data.timestamp;
			info.throttle = data.throttle;
			info.state = data.state;
			g_pClient->Send_FLPACKET_COMMON_UPDATEOBJECT(1, info);
		}
		break;

	case FLPACKET_COMMON_FIREWEAPON:
		{
			const CDAPFireWeapon* const p = static_cast<CDAPFireWeapon*>(packet);
			XFireWeaponInfo info;
			info.object = p->object;
			info.target.set(p->target.x, p->target.y, p->target.z);
			info.hpIds = p->hpIds;
			g_pClient->Send_FLPACKET_COMMON_FIREWEAPON(1, info);
		}
		break;

	case FLPACKET_COMMON_SETTARGET:
		{
			const CDAPSetTarget* const p = static_cast<CDAPSetTarget*>(packet);
			XSetTarget info = {};
			info.ship = p->ship;
			info.target = p->target;
			info.slot = p->slot;
			info.subObjID = p->subObjID;
			g_pClient->Send_FLPACKET_COMMON_SETTARGET(1, info);
		}
		break;

	case FLPACKET_COMMON_CHATMSG:
		{
			const CDAPChatMsg* const p = static_cast<CDAPChatMsg*>(packet);
			g_pChatClient->DispatchChat(CHAT_ID(1u), p->from, p->dataSize, p->data);
		}
		break;

	case FLPACKET_COMMON_ACTIVATEEQUIP:
		{
			const CDAPActivateEquip* const p = static_cast<CDAPActivateEquip*>(packet);
			XActivateEquip info = {};
			info.ship = p->ship;
			info.id = p->id;
			info.activate = p->activate;
			g_pClient->Send_FLPACKET_COMMON_ACTIVATEEQUIP(1, info);
		}
		break;

	case FLPACKET_COMMON_ACTIVATECRUISE:
		{
			const CDAPActivateCruise* const p = static_cast<CDAPActivateCruise*>(packet);
			XActivateCruise info = {};
			info.ship = p->ship;
			info.activate = p->activate;
			info.unknown05 = p->unknown25;
			g_pClient->Send_FLPACKET_COMMON_ACTIVATECRUISE(1, info);
		}
		break;

	case FLPACKET_COMMON_ACTIVATETHRUSTERS:
		{
			const CDAPActivateThrusters* const p = static_cast<CDAPActivateThrusters*>(packet);
			XActivateThrusters info = {};
			info.ship = p->ship;
			info.activate = p->activate;
			g_pClient->Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(1, info);
		}
		break;

	case FLPACKET_COMMON_GOTRADELANE:
		{
			const CDAPGoTradelane* const p = static_cast<CDAPGoTradelane*>(packet);
			XGoTradelane info = {};
			info.ship = p->ship;
			info.ring1 = p->ring1;
			info.ring2 = p->ring2;
			info.instant = p->instant;
			g_pClient->Send_FLPACKET_COMMON_GOTRADELANE(1, info);
		}
		break;

	case FLPACKET_COMMON_STOPTRADELANE:
		{
			const CDAPStopTradelane* const p = static_cast<CDAPStopTradelane*>(packet);
			g_pClient->Send_FLPACKET_COMMON_STOPTRADELANE(1, p->ship, p->ring1, p->ring2);
		}
		break;

	case FLPACKET_COMMON_JETTISONCARGO:
		{
			const CDAPJettisonCargo* const p = static_cast<CDAPJettisonCargo*>(packet);
			XJettisonCargo info = {};
			info.ship = p->ship;
			info.slot = p->slot;
			info.count = p->count;
			g_pClient->Send_FLPACKET_COMMON_JETTISONCARGO(1, info);
		}
		break;

	case FLPACKET_COMMON_TRACTOROBJECTS:
		{
			const CDAPTractorObjects* const p = static_cast<CDAPTractorObjects*>(packet);
			XTractorObjects info;
			info.ship = p->ship;
			info.unknown04 = p->unknown24;
			info.objects = p->objects;
			g_pClient->Send_FLPACKET_COMMON_TRACTOROBJECTS(1, info);
		}
		break;

	case FLPACKET_COMMON_PLAYER_TRADE:
		HandlePlayerTrade(static_cast<CDAPPlayerTrade*>(packet));
		break;

	case FLPACKET_COMMON_POP_UP_DIALOG:
		{
			const CDAPPopUpDialog* const p = static_cast<CDAPPopUpDialog*>(packet);
			g_pClient->Send_FLPACKET_COMMON_POP_UP_DIALOG(1, p->title, p->text, p->button);
		}
		break;

	case FLPACKET_COMMON_SET_WEAPON_GROUP:
		g_pClient->Send_FLPACKET_COMMON_SET_WEAPON_GROUP(1, static_cast<CDAPSetWeaponGroup*>(packet)->groups);
		break;

	case FLPACKET_COMMON_SET_VISITED_STATE:
		g_pClient->Send_FLPACKET_COMMON_SET_VISITED_STATE(1, static_cast<CDAPSetVisitedState*>(packet)->visits);
		break;

	case FLPACKET_COMMON_REQUEST_BEST_PATH:
		g_pClient->Send_FLPACKET_COMMON_REQUEST_BEST_PATH(1, static_cast<CDAPRequestBestPath*>(packet)->path);
		break;

	case FLPACKET_COMMON_REQUEST_PLAYER_STATS:
		{
			// (A request sent to the client is ignored.)
			const CDAPRequestPlayerStats* const p = static_cast<CDAPRequestPlayerStats*>(packet);
			if (p->answer)
			{
				g_pClient->Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(1, p->stats);
			}
		}
		break;

	case FLPACKET_COMMON_REQUEST_GROUP_POSITIONS:
		{
			const CDAPRequestGroupPositions* const p = static_cast<CDAPRequestGroupPositions*>(packet);
			g_pClient->Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(1, p->positions);
		}
		break;

	case FLPACKET_COMMON_SET_MISSION_LOG:
		g_pClient->Send_FLPACKET_COMMON_SET_MISSION_LOG(1, static_cast<CDAPSetMissionLog*>(packet)->log);
		break;

	case FLPACKET_COMMON_SET_INTERFACE_STATE:
		g_pClient->Send_FLPACKET_COMMON_SET_INTERFACE_STATE(1, static_cast<CDAPSetInterfaceState*>(packet)->state);
		break;

	case FLPACKET_COMMON_REQUEST_RANK_LEVEL:
		g_pClient->Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(1, static_cast<CDAPRequestRankLevel*>(packet)->level);
		break;

	//----------------------------------------------------------------------//
	// Login and characters
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_CONNECTRESPONSE:
		g_pClient->nullsub(static_cast<CDAPConnectResponse*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_LOGINRESPONSE:
		{
			static FLPACKET_LOGINRESPONSE info;
			info.unknown00 = static_cast<CDAPLoginResponse*>(packet)->unknown20;
			g_pClient->Send_FLPACKET_SERVER_LOGINRESPONSE(1, info);
		}
		break;

	case FLPACKET_SERVER_CHARACTERINFO:
		HandleCharacterInfo(static_cast<CDAPCharacterInfo*>(packet), g_pClient, 1);
		break;

	case FLPACKET_SERVER_CHARSELECTVERIFIED:
		{
			const CDAPCharSelectVerified* const p = static_cast<CDAPCharSelectVerified*>(packet);
			FLPACKET_CHARSELECTVERIFIED info = {};
			info.unknown00 = p->unknown20;
			info.unknown08 = p->unknown28;
			info.accepted = p->accepted;
			g_pClient->Send_FLPACKET_SERVER_CHARSELECTVERIFIED(1, info);
		}
		break;

	case FLPACKET_SERVER_GFUPDATECHAR:
		g_pClient->Send_FLPACKET_SERVER_GFUPDATECHAR(1, static_cast<CDAPGFUpdateChar*>(packet)->character);
		break;

	case FLPACKET_SERVER_GFCOMPLETECHARLIST:
		g_pClient->Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFDESTROYCHARACTER:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_GFDESTROYCHARACTER(1, p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_SETSTARTROOM:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SETSTARTROOM(1, p->unknown20, p->unknown24);
		}
		break;

	//----------------------------------------------------------------------//
	// Objects in space
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_CREATESHIP:
		{
			const CDAPCreateShip* const p = static_cast<CDAPCreateShip*>(packet);
			static CShipCreateInfo info;
			GetCreateObject(p, info);
			info.usingTradelane = p->unknown9C;
			info.ownerPlayer = p->unknownBC;
			info.groupID = p->unknownC4;
			info.groupName = p->unknownC0;
			info.rank = p->unknownC2;
			info.throttle = p->unknownB8;
			info.angularVelocity.set(p->unknownAC.x, p->unknownAC.y, p->unknownAC.z);
			info.velocity.set(p->unknownA0.x, p->unknownA0.y, p->unknownA0.z);
			info.flagged = p->unknownE8;
			if (!SinglePlayer())
			{
				SetReputation(p->rep, p->firstName, p->secondName, p->name, p->affiliation, p->attitude);
			}
			g_pClient->Send_FLPACKET_SERVER_CREATESHIP(1, info);
			info.Clear();
		}
		break;

	case FLPACKET_SERVER_CREATESOLAR:
		{
			const CDAPCreateSolar* const p = static_cast<CDAPCreateSolar*>(packet);
			static CSolarCreateInfo info;
			GetCreateObject(p, info);
			info.destructible = p->unknown9C;
			info.flagged = p->unknown9D;
			if (!SinglePlayer())
			{
				SetReputation(p->rep, p->firstName, p->secondName, nullptr, p->affiliation, p->attitude);
			}
			g_pClient->Send_FLPACKET_SERVER_CREATESOLAR(1, info);
			info.Clear();
		}
		break;

	case FLPACKET_SERVER_CREATELOOT:
		HandleCreateLoot(static_cast<CDAPCreateLoot*>(packet));
		break;

	case FLPACKET_SERVER_CREATEMINE:
		{
			const CDAPCreateMine* const p = static_cast<CDAPCreateMine*>(packet);
			FLPACKET_CREATEMINE info;
			info.id = p->unknown20;
			info.archID = p->unknown24;
			info.ownerID = p->unknown28;
			info.launcherID = p->unknown2C;
			info.position.set(p->unknown40.x, p->unknown40.y, p->unknown40.z);
			info.orientation.set(p->unknown30.w, p->unknown30.x, p->unknown30.y, p->unknown30.z);
			info.velocity.set(p->unknown4C.x, p->unknown4C.y, p->unknown4C.z);
			info.angularVelocity.set(p->unknown58.x, p->unknown58.y, p->unknown58.z);
			info.unknown44 = p->unknown64;
			g_pClient->Send_FLPACKET_SERVER_CREATEMINE(1, info);
		}
		break;

	case FLPACKET_SERVER_CREATECOUNTER:
		{
			const CDAPCreateCounter* const p = static_cast<CDAPCreateCounter*>(packet);
			FLPACKET_CREATECOUNTER info;
			info.archID = p->unknown20;
			info.id = p->unknown24;
			info.unknown44 = p->unknown28;
			info.ownerID = p->unknown2C;
			info.launcherID = p->unknown30;
			info.position.set(p->unknown44.x, p->unknown44.y, p->unknown44.z);
			info.orientation.set(p->unknown34.w, p->unknown34.x, p->unknown34.y, p->unknown34.z);
			info.velocity.set(p->unknown50.x, p->unknown50.y, p->unknown50.z);
			info.angularVelocity.set(p->unknown5C.x, p->unknown5C.y, p->unknown5C.z);
			g_pClient->Send_FLPACKET_SERVER_CREATECOUNTER(1, info);
		}
		break;

	case FLPACKET_SERVER_CREATEGUIDED:
		{
			const CDAPCreateGuided* const p = static_cast<CDAPCreateGuided*>(packet);
			FLPACKET_CREATEGUIDED info = {};
			info.id = p->unknown38;
			info.position.set(p->unknown3C.x, p->unknown3C.y, p->unknown3C.z);
			info.orientation.set(p->unknown48.w, p->unknown48.x, p->unknown48.y, p->unknown48.z);
			info.targetID = p->unknown30;
			info.targetSubObj = p->unknown34;
			info.archID = p->unknown24;
			info.unknown2C = p->unknown20;
			info.ownerID = p->unknown28;
			info.launcherID = p->unknown2C;
			g_pClient->Send_FLPACKET_SERVER_CREATEGUIDED(1, info);
		}
		break;

	case FLPACKET_SERVER_EXPLODEASTEROIDMINE:
		{
			const CDAPExplodeAsteroidMine* const p = static_cast<CDAPExplodeAsteroidMine*>(packet);
			FLPACKET_EXPLODEASTEROIDMINE info = {};
			info.id = p->unknown20;
			info.position.set(p->unknown24.x, p->unknown24.y, p->unknown24.z);
			g_pClient->Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(1, info);
		}
		break;

	case FLPACKET_SERVER_DAMAGEOBJECT:
		HandleDamageObject(static_cast<CDAPDamageSpaceObj*>(packet), g_pClient, 1);
		break;

	case FLPACKET_SERVER_DESTROYOBJECT:
		{
			const CDAPDestroyObject* const p = static_cast<CDAPDestroyObject*>(packet);
			static FLPACKET_DESTROYOBJECT info;
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			g_pClient->Send_FLPACKET_SERVER_DESTROYOBJECT(1, info);
		}
		break;

	case FLPACKET_SERVER_ACTIVATEOBJECT:
		{
			const CDAPActivateObject* const p = static_cast<CDAPActivateObject*>(packet);
			static FLPACKET_ACTIVATEOBJECT info;
			info.id = p->unknown20;
			info.active = p->unknown24 != 0;
			info.index = p->unknown28;
			g_pClient->Send_FLPACKET_SERVER_ACTIVATEOBJECT(1, info);
		}
		break;

	case FLPACKET_SERVER_ITEMTRACTORED:
		{
			const CDAPItemTractored* const p = static_cast<CDAPItemTractored*>(packet);
			FLPACKET_ITEMTRACTORED info;
			info.loot = p->unknown20;
			info.ship = p->unknown24;
			info.tractor = p->unknown28;
			info.count = p->unknown2A;
			g_pClient->Send_FLPACKET_SERVER_ITEMTRACTORED(1, info);
		}
		break;

	case FLPACKET_SERVER_REPAIROBJECT:
		{
			const CDAPRepairObject* const p = static_cast<CDAPRepairObject*>(packet);
			FLPACKET_REPAIROBJECT info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = static_cast<unsigned short>(p->unknown24);
			info.unknown08 = p->unknown28;
			g_pClient->Send_FLPACKET_SERVER_REPAIROBJECT(1, info);
		}
		break;

	case FLPACKET_SERVER_SETHULLSTATUS:
		g_pClient->Send_FLPACKET_SERVER_SETHULLSTATUS(1, static_cast<CDAPFloatPacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SETCOLLISIONGROUPS:
		g_pClient->Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(1, static_cast<CDAPCollisionGroupList*>(packet)->groups);
		break;

	case FLPACKET_SERVER_SETGUIDEDTARGET:
		{
			const CDAPSetGuidedTarget* const p = static_cast<CDAPSetGuidedTarget*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SETGUIDEDTARGET(1, p->unknown20, p->unknown24, p->unknown28);
		}
		break;

	case FLPACKET_SERVER_BURNFUSE:
		{
			const CDAPBurnFuse* const p = static_cast<CDAPBurnFuse*>(packet);
			FLPACKET_BURNFUSE info;
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			info.unknown0C = p->unknown2C;
			info.unknown10 = p->unknown30;
			info.unknown14 = p->unknown34;
			info.unknown18 = p->unknown38;
			g_pClient->Send_FLPACKET_SERVER_BURNFUSE(1, info);
		}
		break;

	case FLPACKET_SERVER_FORMATION_UPDATE:
		{
			const CDAPFormationUpdate* const p = static_cast<CDAPFormationUpdate*>(packet);
			Vector offset(p->unknown24.x, p->unknown24.y, p->unknown24.z);
			g_pClient->Send_FLPACKET_SERVER_FORMATION_UPDATE(1, p->unknown20, offset);
		}
		break;

	case FLPACKET_SERVER_SETDIRECTIVE:
		{
			FLPACKET_SETDIRECTIVE info = static_cast<CDAPSetDirective*>(packet)->directive;
			g_pClient->Send_FLPACKET_SERVER_SETDIRECTIVE(1, info);
		}
		break;

	case FLPACKET_SERVER_USE_ITEM:
		{
			const CDAPUseItem* const p = static_cast<CDAPUseItem*>(packet);
			FLPACKET_USEITEM info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown06 = p->unknown26;
			g_pClient->Send_FLPACKET_SERVER_USE_ITEM(1, info);
		}
		break;

	case FLPACKET_SERVER_MARKOBJ:
		{
			const CDAPMarkObj* const p = static_cast<CDAPMarkObj*>(packet);
			g_pClient->Send_FLPACKET_SERVER_MARKOBJ(1, p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_MISCOBJUPDATE:
		HandleMiscObjUpdate(static_cast<CDAPMiscObjUpdate*>(packet));
		break;

	case FLPACKET_SERVER_OBJECTCARGOUPDATE:
		{
			const CDAPObjectCargoUpdate* const p = static_cast<CDAPObjectCargoUpdate*>(packet);
			EquipDesc item;
			item.set_id(p->unknown28);
			item.set_arch_id(p->unknown24);
			item.set_count(p->unknown2A);
			item.set_status(p->unknown2C);
			item.make_internal();
			item.set_equipped(false);
			item.set_temporary(p->unknown30 != 0);
			g_pClient->Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(1, p->unknown20, item);
		}
		break;

	case FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE:
		{
			const CDAPRemoteObjectCargoUpdate* const p = static_cast<CDAPRemoteObjectCargoUpdate*>(packet);
			EquipDescVector cargo;
			GetEquipDescs(p->equipment, cargo);
			g_pClient->Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(1, p->unknown28, cargo, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_SCANNOTIFY:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SCANNOTIFY(1, p->unknown20, p->unknown24);
		}
		break;

	//----------------------------------------------------------------------//
	// Launch, docking, systems
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_LAUNCH:
		{
			const CDAPLaunch* const p = static_cast<CDAPLaunch*>(packet);
			FLPACKET_LAUNCH info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			info.unknown0C.set(p->unknown38.w, p->unknown38.x, p->unknown38.y, p->unknown38.z);
			info.unknown1C.set(p->unknown2C.x, p->unknown2C.y, p->unknown2C.z);
			g_pClient->Send_FLPACKET_SERVER_LAUNCH(1, info);
		}
		break;

	case FLPACKET_SERVER_LAND:
		{
			const CDAPValueTripletPacket* const p = static_cast<CDAPValueTripletPacket*>(packet);
			FLPACKET_LAND info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28;
			g_pClient->Send_FLPACKET_SERVER_LAND(1, info);
		}
		break;

	case FLPACKET_SERVER_SYSTEM_SWITCH_OUT:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			static FLPACKET_SYSTEM_SWITCH_OUT info;
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			g_pClient->Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(1, info);
		}
		break;

	case FLPACKET_SERVER_SYSTEM_SWITCH_IN:
		{
			const CDAPSystemSwitchIn* const p = static_cast<CDAPSystemSwitchIn*>(packet);
			static FLPACKET_SYSTEM_SWITCH_IN info;
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08.set(p->unknown28.x, p->unknown28.y, p->unknown28.z);
			info.unknown14.set(p->unknown34.w, p->unknown34.x, p->unknown34.y, p->unknown34.z);
			g_pClient->Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(1, info);
		}
		break;

	case FLPACKET_SERVER_REQUESTCREATESHIPRESP:
		{
			const CDAPRequestCreateShipResp* const p = static_cast<CDAPRequestCreateShipResp*>(packet);
			g_pClient->Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(1, p->unknown20, p->unknown24);
		}
		break;

	//----------------------------------------------------------------------//
	// Equipment, cargo, money
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_SETSHIPARCH:
		g_pClient->Send_FLPACKET_SERVER_SETSHIPARCH(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SETEQUIPMENT:
		{
			EquipDescVector equipment;
			GetEquipDescs(static_cast<CDAPEquipListPacket*>(packet)->equipment, equipment);
			g_pClient->Send_FLPACKET_SERVER_SETEQUIPMENT(1, equipment);
		}
		break;

	case FLPACKET_SERVER_SETCARGO:
		{
			EquipDescVector cargo;
			GetEquipDescs(static_cast<CDAPEquipListPacket*>(packet)->equipment, cargo);
			g_pClient->Send_FLPACKET_SERVER_SETCARGO(1, cargo);
		}
		break;

	case FLPACKET_SERVER_SETADDITEM:
		{
			const CDAPSetAddItem* const p = static_cast<CDAPSetAddItem*>(packet);
			EquipDesc item;
			item.set_arch_id(p->unknown20);
			item.set_id(static_cast<unsigned short>(p->unknown30));
			item.set_count(static_cast<int>(p->unknown24));
			item.set_status(p->unknown34);
			item.set_equipped(p->unknown38);
			item.set_temporary(p->unknown39);
			if (p->hardpointLength > 0)
			{
				item.set_hardpoint(p->hardpoint);
			}
			else
			{
				item.make_internal();
			}
			g_pClient->Send_FLPACKET_SERVER_SETADDITEM(1, p->unknown2C, item);
		}
		break;

	case FLPACKET_SERVER_SETREMOVEITEM:
		{
			const CDAPValueTripletPacket* const p = static_cast<CDAPValueTripletPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SETREMOVEITEM(1, p->unknown28, static_cast<unsigned short>(p->unknown20), p->unknown24);
		}
		break;

	case FLPACKET_SERVER_SETCASH:
		g_pClient->Send_FLPACKET_SERVER_SETCASH(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	//----------------------------------------------------------------------//
	// Reputation
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_SETREPUTATION:
		HandleSetReputation(static_cast<CDAPSetReputation*>(packet));
		break;

	case FLPACKET_SERVER_ADJUSTATTITUDE:
		{
			const CDAPAdjustAttitude* const p = static_cast<CDAPAdjustAttitude*>(packet);
			FLPACKET_ADJUSTATTITUDE info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			g_pClient->Send_FLPACKET_SERVER_ADJUSTATTITUDE(1, info);
		}
		break;

	case FLPACKET_SERVER_SETGROUPFEELINGS:
		HandleSetGroupFeelings(static_cast<CDAPSetGroupFeelings*>(packet));
		break;

	//----------------------------------------------------------------------//
	// Missions, scripts, comms, music
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_REQUESTSPACESCRIPT:
		HandleRequestSpaceScript(static_cast<CDAPRequestSpaceScript*>(packet));
		break;

	case FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE:
		{
			const CDAPSetMissionObjectiveState* const p = static_cast<CDAPSetMissionObjectiveState*>(packet);
			FLPACKET_SETMISSIONOBJECTIVESTATE info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = static_cast<unsigned char>(p->unknown24);
			info.unknown08 = p->unknown28;
			g_pClient->Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(1, info);
		}
		break;

	case FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE:
		{
			const CDAPReplaceMissionObjective* const p = static_cast<CDAPReplaceMissionObjective*>(packet);
			FLPACKET_REPLACEMISSIONOBJECTIVE info = {};
			info.unknown00 = p->unknown20;
			info.unknown20 = static_cast<unsigned char>(p->unknown24);
			info.text = p->text;
			g_pClient->Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(1, info);
		}
		break;

	case FLPACKET_SERVER_SETMISSIONOBJECTIVES:
		HandleSetMissionObjectives(static_cast<CDAPSetMissionObjectives*>(packet));
		break;

	case FLPACKET_SERVER_SET_MISSION_MESSAGE:
		{
			const CDAPSetMissionMessage* const p = static_cast<CDAPSetMissionMessage*>(packet);
			FLPACKET_SETMISSIONMESSAGE info = {};
			info.text = p->text;
			info.unknown18 = p->unknown28;
			g_pClient->Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(1, info);
		}
		break;

	case FLPACKET_SERVER_SET_STORY_CUE:
		g_pClient->Send_FLPACKET_SERVER_SET_STORY_CUE(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SETNUMKILLS:
		g_pClient->Send_FLPACKET_SERVER_SETNUMKILLS(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SETMISSIONSUCCESSES:
		g_pClient->Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SETMISSIONFAILURES:
		g_pClient->Send_FLPACKET_SERVER_SETMISSIONFAILURES(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_MISSIONSAVEA:
		g_pClient->Send_FLPACKET_SERVER_MISSIONSAVEA(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_REQUEST_RETURNED:
		{
			const CDAPRequestReturned* const p = static_cast<CDAPRequestReturned*>(packet);
			g_pClient->Send_FLPACKET_SERVER_REQUEST_RETURNED(1, p->unknown20, p->unknown24, p->unknown25, p->unknown26);
		}
		break;

	case FLPACKET_SERVER_CFGINTERFACENOTIFICATION:
		{
			const CDAPCfgInterfaceNotification* const p = static_cast<CDAPCfgInterfaceNotification*>(packet);
			FLPACKET_CFGINTERFACENOTIFICATION info = {};
			info.unknown00 = p->unknown20;
			info.unknown04 = p->unknown24;
			info.unknown08 = p->unknown28 != 0;
			g_pClient->Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(1, info);
		}
		break;

	case FLPACKET_SERVER_SET_CAMERA:
		{
			const CDAPSetCamera* const p = static_cast<CDAPSetCamera*>(packet);
			FLPACKET_SETCAMERA info = {};
			info.unknown00.set(p->unknown20.x, p->unknown20.y, p->unknown20.z);
			info.unknown0C.set(p->unknown2C.w, p->unknown2C.x, p->unknown2C.y, p->unknown2C.z);
			info.unknown1C = p->unknown3C;
			info.unknown20 = p->unknown40;
			g_pClient->Send_FLPACKET_SERVER_SET_CAMERA(1, info);
		}
		break;

	case FLPACKET_SERVER_REVERT_CAMERA:
		g_pClient->Send_FLPACKET_SERVER_REVERT_CAMERA(1);
		break;

	case FLPACKET_SERVER_LOADHINT:
		g_pClient->Send_FLPACKET_SERVER_LOADHINT(1, static_cast<CDAPLoadHint*>(packet)->hint);
		break;

	case FLPACKET_SERVER_SENDCOMM:
		{
			const CDAPSendComm* const p = static_cast<CDAPSendComm*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SENDCOMM(1, p->unknown20, p->unknown24, p->unknown28, p->costume, p->unknown60, p->lines,
				p->lineCount, p->unknown6C, p->unknown70, false);
		}
		break;

	case FLPACKET_SERVER_SENDNNMESSAGE:
		g_pClient->Send_FLPACKET_SERVER_SENDNNMESSAGE(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_SET_MUSIC:
		{
			const CDAPSetMusic* const p = static_cast<CDAPSetMusic*>(packet);
			g_pClient->Send_FLPACKET_SERVER_SET_MUSIC(1, p->unknown20, p->unknown24, p->unknown28, p->unknown2C, p->unknown30, p->unknown34);
		}
		break;

	case FLPACKET_SERVER_CANCEL_MUSIC:
		g_pClient->Send_FLPACKET_SERVER_CANCEL_MUSIC(1);
		break;

	case FLPACKET_SERVER_PLAY_SOUND_EFFECT:
		g_pClient->Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_PLAYERLIST:
		{
			const CDAPPlayerList* const p = static_cast<CDAPPlayerList*>(packet);
			switch (p->unknown20)
			{
			case 0:
				g_pClient->Send_FLPACKET_SERVER_PLAYERLIST_2(1);
				break;

			case 1:
				g_pClient->Send_FLPACKET_SERVER_PLAYERLIST(1, p->name, p->unknown28, p->unknown2C != 0);
				break;

			case 2:
				g_pClient->PlayerIsLeavingServer(1, p->unknown28);
				break;
			}
		}
		break;

	//----------------------------------------------------------------------//
	// Bases (GF)
	//----------------------------------------------------------------------//

	case FLPACKET_SERVER_GFSCRIPTBEHAVIOR:
		g_pClient->Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(1, static_cast<CDAPGFScriptBehavior*>(packet)->behavior);
		break;

	case FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER:
		g_pClient->Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(1, static_cast<CDAPGFUpdateMissionComputer*>(packet)->mission);
		break;

	case FLPACKET_SERVER_GFUPDATENEWSBROADCAST:
		g_pClient->Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(1, static_cast<CDAPGFUpdateNewsBroadcast*>(packet)->news);
		break;

	case FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT:
		g_pClient->Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(1, static_cast<CDAPGFUpdateAmbientScript*>(packet)->script);
		break;

	case FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE:
		g_pClient->Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(1, static_cast<CDAPGFMissionVendorAcceptance*>(packet)->acceptance);
		break;

	case FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY:
		g_pClient->Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(1, static_cast<CDAPGFMissionVendorWhyEmpty*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST:
		g_pClient->Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST:
		g_pClient->Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST:
		g_pClient->Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST:
		g_pClient->Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(1, static_cast<CDAPValuePacket*>(packet)->unknown20);
		break;

	case FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(1, p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_GFDESTROYNEWSBROADCAST:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(1, p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(1, p->unknown20, p->unknown24);
		}
		break;

	case FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT:
		{
			const CDAPValuePairPacket* const p = static_cast<CDAPValuePairPacket*>(packet);
			g_pClient->Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(1, p->unknown20, p->unknown24);
		}
		break;
	}

	packet->Release();
}

// The characters of the account, for the character selection.
bool IServerImpl::HandleCharacterInfo(CDAPCharacterInfo* packet, IClient* client, unsigned int client_id)
{
	FLPACKET_CHARACTERINFO info;
	for (const CDAPCharacterInfo::Character* source : packet->characters)
	{
		if (source == nullptr)
		{
			continue;
		}

		CCharacterSet::CharacterInfo* const character = new CCharacterSet::CharacterInfo;
		character->id = source->id;
		character->unknown200 = source->unknown200 != 0;
		character->unknown201 = source->unknown201 != 0;
		character->inUse = source->inUse != 0;
		character->name = source->name;
		character->description = source->description;
		character->unknown224 = source->unknown224;
		character->unknown228 = source->unknown228;
		character->unknown22C = source->unknown22C;
		character->unknown230 = source->unknown230;
		character->unknown234 = source->unknown234;
		character->unknown238 = source->unknown254;
		character->unknown23C = source->unknown25C;
		character->unknown240 = source->unknown258;
		character->unknown244 = source->unknown250;
		character->unknown260 = source->unknown238;
		character->unknown264 = source->unknown23C;
		character->unknown268 = source->unknown240;
		character->unknown26C = source->unknown244;
		character->unknown270 = source->unknown248;
		if (source->costume != nullptr)
		{
			GetCostume(character->costume, *source->costume);
		}
		if (source->commCostume != nullptr)
		{
			GetCostume(character->commCostume, *source->commCostume);
		}

		// The items of a character keep their temporary flag; one without a
		// hardpoint gets the empty one, not the cargo bay.
		for (const PacketEquipItem* item : source->equipment.GetItems())
		{
			EquipDesc desc;
			desc.set_arch_id(item->archID);
			desc.set_count(item->count);
			desc.set_id(item->id);
			desc.set_equipped(item->equipped);
			desc.set_status(item->status);
			desc.set_temporary(item->unknown0F);
			desc.set_hardpoint(item->hardpoint);
			character->equipment.equip.push_back(desc);
		}
		character->collisionGroups = source->collisionGroups;

		info.characters.append(character);
	}
	info.unknown14 = packet->unknown20;

	client->Send_FLPACKET_SERVER_CHARACTERINFO(client_id, info);
	return true;
}

bool IServerImpl::HandleDamageObject(CDAPDamageSpaceObj* packet, IClient* client, unsigned int client_id)
{
	if (packet == nullptr)
	{
		return false;
	}

	DamageList damage;
	packet->GetDamage(damage);
	client->Send_FLPACKET_SERVER_DAMAGEOBJECT(client_id, packet->unknown20, damage);
	return true;
}
