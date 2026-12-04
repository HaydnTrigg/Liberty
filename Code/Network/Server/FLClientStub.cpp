#include "IClientImpl.h"

#include <string.h>
#include <wchar.h>

#include <list>
#include <memory>

#include <Common/Common.h>
#include <Common/CostumeHint.h>
#include <Common/Reputation.h>
#include <Network/DAPacketFactory.h>
#include <Network/EquipItemConvert.h>
#include <Network/FLPacketCommon.h>
#include <Network/FLPacketServer.h>

/*
 * FLClientStub.cpp
 *
 * The IClient calls of the server: each one fills a packet of its kind and
 * hands it to the transport (SendPacket). The packets carry the values of the
 * interface structures in their own members; where a packet leaves a value
 * out or sends one the caller did not set, that is what the shipped stubs do.
 */

// Appends the items of 'equipment' to 'list'; without 'mounted' only the
// items that are not mounted.
static void AddEquipment(PacketEquipList& list, const EquipDescVector& equipment, bool mounted)
{
	for (const EquipDesc& desc : equipment.equip)
	{
		if (mounted || !desc.is_equipped())
		{
			list.Add(NewPacketEquipItem(desc));
		}
	}
}

// What FLPACKET_SERVER_CREATESHIP and _CREATESOLAR have in common.
static void SetCreateObject(CDAPCreateObjectPacket* packet, const CEqObjCreateInfo& info)
{
	packet->id = info.id;
	packet->archID = info.archID;
	packet->unknown28 = info.base;
	packet->rep = info.vibe;
	packet->voiceID = info.voiceID;
	packet->hitPoints = info.hitPts;
	packet->unknown6C = info.unknown6C;
	packet->costume = info.costume;
	packet->pos = PacketVector(info.pos.x, info.pos.y, info.pos.z);
	packet->dir = PacketQuaternion(info.orientation.w, info.orientation.x, info.orientation.y, info.orientation.z);
	AddEquipment(packet->equipment, info.equipment, true);
	packet->groups = info.collisionGroups;
	packet->damage = info.damage;
}

// The relations of a reputation, copied into the packet's list.
static void AddRelations(std::list<FLPACKET_REPRELATION*>& list, const FLPACKET_REPRELATION* relations, unsigned int count)
{
	for (unsigned int i = 0; i < count; i++)
	{
		list.push_back(new FLPACKET_REPRELATION(relations[i]));
	}
}

//--------------------------------------------------------------------------//
// FLPACKET_COMMON_*
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_COMMON_FIREWEAPON(unsigned int client, XFireWeaponInfo& info)
{
	if (CDAPFireWeapon* packet = NewPacket<CDAPFireWeapon>(factory, FLPACKET_COMMON_FIREWEAPON))
	{
		packet->object = info.object;
		packet->target = PacketVector(info.target.x, info.target.y, info.target.z);
		packet->hpIds = info.hpIds;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATEEQUIP(unsigned int client, XActivateEquip& info)
{
	if (CDAPActivateEquip* packet = NewPacket<CDAPActivateEquip>(factory, FLPACKET_COMMON_ACTIVATEEQUIP))
	{
		packet->ship = info.ship;
		packet->id = info.id;
		packet->activate = info.activate;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATECRUISE(unsigned int client, XActivateCruise& info)
{
	if (CDAPActivateCruise* packet = NewPacket<CDAPActivateCruise>(factory, FLPACKET_COMMON_ACTIVATECRUISE))
	{
		packet->ship = info.ship;
		packet->activate = info.activate;
		packet->unknown25 = info.unknown05;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_ACTIVATETHRUSTERS(unsigned int client, XActivateThrusters& info)
{
	if (CDAPActivateThrusters* packet = NewPacket<CDAPActivateThrusters>(factory, FLPACKET_COMMON_ACTIVATETHRUSTERS))
	{
		packet->ship = info.ship;
		packet->activate = info.activate;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SETTARGET(unsigned int client, XSetTarget& info)
{
	if (CDAPSetTarget* packet = NewPacket<CDAPSetTarget>(factory, FLPACKET_COMMON_SETTARGET))
	{
		packet->ship = info.ship;
		packet->target = info.target;
		packet->slot = info.slot;
		packet->subObjID = info.subObjID;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_TRACTOROBJECTS(unsigned int client, XTractorObjects& info)
{
	if (CDAPTractorObjects* packet = NewPacket<CDAPTractorObjects>(factory, FLPACKET_COMMON_TRACTOROBJECTS))
	{
		packet->ship = info.ship;
		packet->unknown24 = info.unknown04;
		packet->objects = info.objects;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_GOTRADELANE(unsigned int client, XGoTradelane& info)
{
	if (CDAPGoTradelane* packet = NewPacket<CDAPGoTradelane>(factory, FLPACKET_COMMON_GOTRADELANE))
	{
		packet->ship = info.ship;
		packet->ring1 = info.ring1;
		packet->ring2 = info.ring2;
		packet->instant = info.instant;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_STOPTRADELANE(unsigned int client, unsigned int ship, unsigned int /*ring1*/, unsigned int /*ring2*/)
{
	if (CDAPStopTradelane* packet = NewPacket<CDAPStopTradelane>(factory, FLPACKET_COMMON_STOPTRADELANE))
	{
		// As shipped: the rings are not passed on (the packet sends zeros).
		packet->ship = ship;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_JETTISONCARGO(unsigned int client, XJettisonCargo& info)
{
	if (CDAPJettisonCargo* packet = NewPacket<CDAPJettisonCargo>(factory, FLPACKET_COMMON_JETTISONCARGO))
	{
		packet->ship = info.ship;
		packet->slot = info.slot;
		packet->count = info.count;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_UPDATEOBJECT(unsigned int client, SSPObjUpdateInfoSimple& info)
{
	if (CDAPUpdateObject* packet = NewPacket<CDAPUpdateObject>(factory, FLPACKET_COMMON_UPDATEOBJECT))
	{
		packet->data.dir = PacketQuaternion(info.dir.w, info.dir.x, info.dir.y, info.dir.z);
		packet->data.pos = PacketVector(info.pos.x, info.pos.y, info.pos.z);
		packet->data.timestamp = info.timestamp;
		packet->data.objID = info.objID;
		packet->data.state = info.state;
		packet->data.throttle = info.throttle;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SET_WEAPON_GROUP(unsigned int client, const std::string& groups)
{
	if (CDAPSetWeaponGroup* packet = NewPacket<CDAPSetWeaponGroup>(factory, FLPACKET_COMMON_SET_WEAPON_GROUP))
	{
		packet->groups = groups;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SET_VISITED_STATE(unsigned int client, const std::vector<VisitEntry>& visits)
{
	if (CDAPSetVisitedState* packet = NewPacket<CDAPSetVisitedState>(factory, FLPACKET_COMMON_SET_VISITED_STATE))
	{
		packet->visits = visits;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_BEST_PATH(unsigned int client, const BestPath& path)
{
	if (CDAPRequestBestPath* packet = NewPacket<CDAPRequestBestPath>(factory, FLPACKET_COMMON_REQUEST_BEST_PATH))
	{
		packet->path = path;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_PLAYER_STATS(unsigned int client, const PlayerStats& stats)
{
	if (CDAPRequestPlayerStats* packet = NewPacket<CDAPRequestPlayerStats>(factory, FLPACKET_COMMON_REQUEST_PLAYER_STATS))
	{
		packet->answer = true;
		packet->stats = stats;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_POP_UP_DIALOG(unsigned int client, const FmtStr& title, const FmtStr& text, unsigned int buttons)
{
	if (CDAPPopUpDialog* packet = NewPacket<CDAPPopUpDialog>(factory, FLPACKET_COMMON_POP_UP_DIALOG))
	{
		packet->title = title;
		packet->text = text;
		packet->button = buttons;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_GROUP_POSITIONS(unsigned int client, const std::vector<GroupPosition>& positions)
{
	if (CDAPRequestGroupPositions* packet = NewPacket<CDAPRequestGroupPositions>(factory, FLPACKET_COMMON_REQUEST_GROUP_POSITIONS))
	{
		packet->positions = positions;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SET_MISSION_LOG(unsigned int client, const MissionLogData& log)
{
	if (CDAPSetMissionLog* packet = NewPacket<CDAPSetMissionLog>(factory, FLPACKET_COMMON_SET_MISSION_LOG))
	{
		packet->log = log;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_SET_INTERFACE_STATE(unsigned int client, int state)
{
	if (CDAPSetInterfaceState* packet = NewPacket<CDAPSetInterfaceState>(factory, FLPACKET_COMMON_SET_INTERFACE_STATE))
	{
		packet->state = state;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_COMMON_REQUEST_RANK_LEVEL(unsigned int client, int level)
{
	if (CDAPRequestRankLevel* packet = NewPacket<CDAPRequestRankLevel>(factory, FLPACKET_COMMON_REQUEST_RANK_LEVEL))
	{
		packet->level = level;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// The trade between two players (FLPACKET_COMMON_PLAYER_TRADE)
//--------------------------------------------------------------------------//

void IClientImpl::PlayerInitiateTrade(unsigned int client, unsigned int target)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x01;
		packet->unknown28 = target;
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerTradeTarget(unsigned int client, unsigned int accepted)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x02;
		packet->unknown24 = accepted;
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerAcceptTrade(unsigned int client, unsigned int target, bool accept)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x40;
		packet->unknown28 = target;
		packet->unknown30 = accept;
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerSetTradeMoney(unsigned int client, unsigned int target, unsigned int money)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x04;
		packet->unknown2C = money;
		packet->unknown28 = target;
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerAddTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x08;
		packet->unknown34 = item.get_arch_id();
		packet->unknown38 = item.get_count();
		packet->unknown3C = item.get_status();
		packet->unknown28 = target;
		packet->unknown40 = item.get_id();
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerRemoveTradeEquip(unsigned int client, unsigned int target, const EquipDesc& item)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x10;
		packet->unknown34 = item.get_arch_id();
		packet->unknown38 = item.get_count();
		packet->unknown28 = target;
		packet->unknown40 = item.get_id();
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerRequestTrade(unsigned int client, unsigned int target)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x20;
		packet->unknown28 = target;
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerStopTradeRequest(unsigned int client, unsigned int target)
{
	if (CDAPPlayerTrade* packet = NewPacket<CDAPPlayerTrade>(factory, FLPACKET_COMMON_PLAYER_TRADE))
	{
		packet->unknown20 = 0x80;
		packet->unknown28 = target;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Login and characters
//--------------------------------------------------------------------------//

// Does nothing (the transports have no use for the call).
void IClientImpl::nullsub(unsigned int)
{
}

void IClientImpl::Send_FLPACKET_SERVER_LOGINRESPONSE(unsigned int client, FLPACKET_LOGINRESPONSE& info)
{
	if (CDAPLoginResponse* packet = NewPacket<CDAPLoginResponse>(factory, FLPACKET_SERVER_LOGINRESPONSE))
	{
		packet->unknown20 = info.unknown00;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CHARACTERINFO(unsigned int client, FLPACKET_CHARACTERINFO& info)
{
	CDAPCharacterInfo* const packet = NewPacket<CDAPCharacterInfo>(factory, FLPACKET_SERVER_CHARACTERINFO);
	if (packet == nullptr)
	{
		return;
	}

	// The packet takes copies of these.
	std::list<std::unique_ptr<CDAPCharacterInfo::Character>> owned;
	std::list<CDAPCharacterInfo::Character*> characters;
	MetaNode<CCharacterSet::CharacterInfo>* node = nullptr;

	while (info.characters.traverse(node, true))
	{
		// (The shipped stub appends an uninitialized pointer for a node
		// without a character.)
		const CCharacterSet::CharacterInfo* const from = node->data;
		if (from == nullptr)
		{
			continue;
		}

		CDAPCharacterInfo::Character* const to = owned.emplace_back(new CDAPCharacterInfo::Character).get();

		to->id = from->id;
		to->unknown200 = from->unknown200;
		to->unknown201 = from->unknown201;
		to->inUse = from->inUse;
		to->name = from->name;
		to->description = from->description;
		to->unknown224 = from->unknown224;
		to->unknown228 = from->unknown228;
		to->unknown22C = from->unknown22C;
		to->unknown230 = from->unknown230;
		to->unknown234 = from->unknown234;
		to->unknown238 = from->unknown260;
		to->unknown23C = from->unknown264;
		to->unknown240 = from->unknown268;
		to->unknown244 = from->unknown26C;
		to->unknown248 = from->unknown270;
		to->unknown250 = from->unknown244;
		to->unknown254 = from->unknown238;
		to->unknown258 = from->unknown240;
		to->unknown25C = from->unknown23C;

		to->costume = new PacketCostume;
		*to->costume = from->costume;
		to->commCostume = new PacketCostume;
		*to->commCostume = from->commCostume;

		// The character list sends every item with its hardpoint and whether
		// it is temporary.
		for (std::list<EquipDesc>::const_iterator desc = from->equipment.equip.begin(); desc != from->equipment.equip.end(); ++desc)
		{
			PacketEquipItem* const item = NewPacketEquipItem(*desc);

			item->unknown0F = desc->get_temporary();
			if (item->hardpoint == nullptr)
			{
				SetHardpoint(*item, desc->get_hardpoint().value);
			}
			to->equipment.Add(item);
		}

		to->collisionGroups = from->collisionGroups;
		characters.push_back(to);
	}

	packet->SetCharacters(characters);
	packet->unknown20 = info.unknown14;
	SendPacket(client, packet);
}

void IClientImpl::Send_FLPACKET_SERVER_CHARSELECTVERIFIED(unsigned int client, FLPACKET_CHARSELECTVERIFIED& info)
{
	if (CDAPCharSelectVerified* packet = NewPacket<CDAPCharSelectVerified>(factory, FLPACKET_SERVER_CHARSELECTVERIFIED))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown28 = info.unknown08;
		packet->accepted = info.accepted;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETSTARTROOM(unsigned int client, unsigned int base, unsigned int room)
{
	if (CDAPSetStartRoom* packet = NewPacket<CDAPSetStartRoom>(factory, FLPACKET_SERVER_SETSTARTROOM))
	{
		packet->unknown20 = base;
		packet->unknown24 = room;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYCHARACTER(unsigned int client, unsigned int room, unsigned int id)
{
	if (CDAPGFDestroyCharacter* packet = NewPacket<CDAPGFDestroyCharacter>(factory, FLPACKET_SERVER_GFDESTROYCHARACTER))
	{
		packet->unknown20 = room;
		packet->unknown24 = id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATECHAR(unsigned int client, const CharacterProperties& character)
{
	if (CDAPGFUpdateChar* packet = NewPacket<CDAPGFUpdateChar>(factory, FLPACKET_SERVER_GFUPDATECHAR))
	{
		packet->character = character;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(unsigned int client, unsigned int room)
{
	if (CDAPGFCompleteCharList* packet = NewPacket<CDAPGFCompleteCharList>(factory, FLPACKET_SERVER_GFCOMPLETECHARLIST))
	{
		packet->unknown20 = room;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Bases (GF)
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(unsigned int client, const ScriptBehavior& behavior)
{
	if (CDAPGFScriptBehavior* packet = NewPacket<CDAPGFScriptBehavior>(factory, FLPACKET_SERVER_GFSCRIPTBEHAVIOR))
	{
		packet->behavior = behavior;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(unsigned int client, unsigned int room, unsigned int id)
{
	if (CDAPGFDestroyScriptBehavior* packet = NewPacket<CDAPGFDestroyScriptBehavior>(factory, FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR))
	{
		packet->unknown20 = room;
		packet->unknown24 = id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(unsigned int client, unsigned int room)
{
	if (CDAPGFCompleteScriptBehaviorList* packet = NewPacket<CDAPGFCompleteScriptBehaviorList>(factory, FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST))
	{
		packet->unknown20 = room;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(unsigned int client, const AmbientScriptProperties& script)
{
	if (CDAPGFUpdateAmbientScript* packet = NewPacket<CDAPGFUpdateAmbientScript>(factory, FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT))
	{
		packet->script = script;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(unsigned int client, unsigned int room, unsigned int id)
{
	if (CDAPGFDestroyAmbientScript* packet = NewPacket<CDAPGFDestroyAmbientScript>(factory, FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT))
	{
		packet->unknown20 = room;
		packet->unknown24 = id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(unsigned int client, unsigned int room)
{
	if (CDAPGFCompleteAmbientScriptList* packet = NewPacket<CDAPGFCompleteAmbientScriptList>(factory, FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST))
	{
		packet->unknown20 = room;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(unsigned int client, unsigned int base, unsigned int id)
{
	if (CDAPGFDestroyMissionComputer* packet = NewPacket<CDAPGFDestroyMissionComputer>(factory, FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER))
	{
		packet->unknown20 = base;
		packet->unknown24 = id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(unsigned int client, const MissionVendorProperties& mission)
{
	if (CDAPGFUpdateMissionComputer* packet = NewPacket<CDAPGFUpdateMissionComputer>(factory, FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER))
	{
		packet->mission = mission;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(unsigned int client, unsigned int base)
{
	if (CDAPGFCompleteMissionComputerList* packet = NewPacket<CDAPGFCompleteMissionComputerList>(factory, FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST))
	{
		packet->unknown20 = base;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(unsigned int client, const MissionVendorAcceptance& acceptance)
{
	if (CDAPGFMissionVendorAcceptance* packet = NewPacket<CDAPGFMissionVendorAcceptance>(factory, FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE))
	{
		packet->acceptance = acceptance;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY(unsigned int client, unsigned int reason)
{
	if (CDAPGFMissionVendorWhyEmpty* packet = NewPacket<CDAPGFMissionVendorWhyEmpty>(factory, FLPACKET_SERVER_GFMISSIONVENDORWHYEMPTY))
	{
		packet->unknown20 = static_cast<unsigned char>(reason);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(unsigned int client, unsigned int base, unsigned int id)
{
	if (CDAPGFDestroyNewsBroadcast* packet = NewPacket<CDAPGFDestroyNewsBroadcast>(factory, FLPACKET_SERVER_GFDESTROYNEWSBROADCAST))
	{
		packet->unknown20 = base;
		packet->unknown24 = id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(unsigned int client, const NewsBroadcastProperties& news)
{
	if (CDAPGFUpdateNewsBroadcast* packet = NewPacket<CDAPGFUpdateNewsBroadcast>(factory, FLPACKET_SERVER_GFUPDATENEWSBROADCAST))
	{
		packet->news = news;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(unsigned int client, unsigned int base)
{
	if (CDAPGFCompleteNewsBroadcastList* packet = NewPacket<CDAPGFCompleteNewsBroadcastList>(factory, FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST))
	{
		packet->unknown20 = base;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Objects in space
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_CREATESOLAR(unsigned int client, CSolarCreateInfo& info)
{
	CDAPCreateSolar* const packet = NewPacket<CDAPCreateSolar>(factory, FLPACKET_SERVER_CREATESOLAR);
	if (packet == nullptr)
	{
		return;
	}

	SetCreateObject(packet, info);
	packet->unknown9C = info.destructible;
	packet->unknown9D = info.flagged;

	// The reputation travels with the object in multiplayer only.
	if (!SinglePlayer())
	{
		Reputation::Vibe::GetAffiliation(packet->rep, packet->affiliation, false);
		Reputation::Vibe::AttitudeTowards(packet->rep, info.unknownB0, packet->attitude);

		const unsigned short* name = nullptr;
		Reputation::Vibe::GetName(packet->rep, packet->firstName, packet->secondName, name);
	}

	SendPacket(client, packet);
}

void IClientImpl::Send_FLPACKET_SERVER_CREATESHIP(unsigned int client, CShipCreateInfo& info)
{
	CDAPCreateShip* const packet = NewPacket<CDAPCreateShip>(factory, FLPACKET_SERVER_CREATESHIP);
	if (packet == nullptr)
	{
		return;
	}

	SetCreateObject(packet, info);
	packet->unknown9C = info.usingTradelane;
	packet->unknownBC = info.ownerPlayer;
	packet->unknownC0 = static_cast<unsigned short>(info.groupName);
	packet->unknownC2 = static_cast<unsigned char>(info.rank);
	packet->unknownB8 = info.throttle;
	packet->unknownA0 = PacketVector(info.velocity.x, info.velocity.y, info.velocity.z);
	packet->unknownAC = PacketVector(info.angularVelocity.x, info.angularVelocity.y, info.angularVelocity.z);
	packet->unknownE8 = info.flagged;
	packet->unknownC4 = static_cast<unsigned short>(info.groupID);

	// The reputation travels with the object in multiplayer only: a name of
	// its own if the ship has one, else the two parts of its name.
	if (!SinglePlayer())
	{
		FmtStr firstName;
		FmtStr secondName;
		const unsigned short* name = nullptr;

		Reputation::Vibe::GetName(packet->rep, firstName, secondName, name);
		if (name != nullptr && name[0] != 0)
		{
			packet->SetName(name);
		}
		else
		{
			packet->firstName = firstName;
			packet->secondName = secondName;
		}

		Reputation::Vibe::GetAffiliation(packet->rep, packet->affiliation, false);
		Reputation::Vibe::AttitudeTowards(packet->rep, info.playerVibe, packet->attitude);
	}

	SendPacket(client, packet);
}

void IClientImpl::Send_FLPACKET_SERVER_CREATELOOT(unsigned int client, FLPACKET_CREATELOOT& info)
{
	CDAPCreateLoot* const packet = NewPacket<CDAPCreateLoot>(factory, FLPACKET_SERVER_CREATELOOT);
	if (packet == nullptr)
	{
		return;
	}

	packet->unknown20 = info.ownerID;
	packet->unknown24 = static_cast<unsigned char>(info.unknown04);

	for (unsigned int i = 0; i < info.count; i++)
	{
		const FLPACKET_CREATELOOT_ITEM& from = info.items[i];
		CDAPCreateLoot::Item item;

		item.unknown00 = from.id;
		item.unknown04 = from.contentsArchID;
		item.unknown08 = from.contentsHitPts;
		item.unknown0C = static_cast<unsigned short>(from.units);
		item.unknown10 = from.archID;
		item.unknown14 = from.hitPts;
		item.unknown18 = from.name;
		item.unknown1C = PacketVector(from.position.x, from.position.y, from.position.z);
		item.unknown28 = PacketVector(from.velocity.x, from.velocity.y, from.velocity.z);
		// As shipped: x and y of the orientation change places (the client
		// takes them as they come).
		item.unknown34 = PacketQuaternion(from.orientation.w, from.orientation.y, from.orientation.x, from.orientation.z);
		item.unknown44 = from.flagged;
		item.unknown45 = from.temporary;
		packet->AddItem(item);
	}

	SendPacket(client, packet);
}

void IClientImpl::Send_FLPACKET_SERVER_CREATEMINE(unsigned int client, FLPACKET_CREATEMINE& info)
{
	if (CDAPCreateMine* packet = NewPacket<CDAPCreateMine>(factory, FLPACKET_SERVER_CREATEMINE))
	{
		packet->unknown20 = info.id;
		packet->unknown24 = info.archID;
		packet->unknown28 = info.ownerID;
		packet->unknown2C = info.launcherID;
		packet->unknown40 = PacketVector(info.position.x, info.position.y, info.position.z);
		packet->unknown30 = PacketQuaternion(info.orientation.w, info.orientation.x, info.orientation.y, info.orientation.z);
		packet->unknown4C = PacketVector(info.velocity.x, info.velocity.y, info.velocity.z);
		packet->unknown58 = PacketVector(info.angularVelocity.x, info.angularVelocity.y, info.angularVelocity.z);
		packet->unknown64 = info.unknown44;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CREATEGUIDED(const unsigned int& client, FLPACKET_CREATEGUIDED& info)
{
	if (CDAPCreateGuided* packet = NewPacket<CDAPCreateGuided>(factory, FLPACKET_SERVER_CREATEGUIDED))
	{
		packet->unknown20 = info.unknown2C;
		packet->unknown24 = info.archID;
		packet->unknown28 = info.ownerID;
		packet->unknown2C = info.launcherID;
		packet->unknown30 = info.targetID;
		packet->unknown34 = info.targetSubObj;
		packet->unknown38 = info.id;
		packet->unknown3C = PacketVector(info.position.x, info.position.y, info.position.z);
		packet->unknown48 = PacketQuaternion(info.orientation.w, info.orientation.x, info.orientation.y, info.orientation.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CREATECOUNTER(const unsigned int& client, FLPACKET_CREATECOUNTER& info)
{
	if (CDAPCreateCounter* packet = NewPacket<CDAPCreateCounter>(factory, FLPACKET_SERVER_CREATECOUNTER))
	{
		packet->unknown20 = info.archID;
		packet->unknown24 = info.id;
		packet->unknown28 = info.unknown44;
		packet->unknown2C = info.ownerID;
		packet->unknown30 = info.launcherID;
		packet->unknown44 = PacketVector(info.position.x, info.position.y, info.position.z);
		packet->unknown34 = PacketQuaternion(info.orientation.w, info.orientation.x, info.orientation.y, info.orientation.z);
		packet->unknown50 = PacketVector(info.velocity.x, info.velocity.y, info.velocity.z);
		packet->unknown5C = PacketVector(info.angularVelocity.x, info.angularVelocity.y, info.angularVelocity.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_EXPLODEASTEROIDMINE(unsigned int client, FLPACKET_EXPLODEASTEROIDMINE& info)
{
	if (CDAPExplodeAsteroidMine* packet = NewPacket<CDAPExplodeAsteroidMine>(factory, FLPACKET_SERVER_EXPLODEASTEROIDMINE))
	{
		packet->unknown20 = info.id;
		packet->unknown24 = PacketVector(info.position.x, info.position.y, info.position.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETGUIDEDTARGET(unsigned int client, unsigned int arg1, unsigned int arg2, unsigned short arg3)
{
	if (CDAPSetGuidedTarget* packet = NewPacket<CDAPSetGuidedTarget>(factory, FLPACKET_SERVER_SETGUIDEDTARGET))
	{
		packet->unknown20 = arg1;
		packet->unknown24 = arg2;
		packet->unknown28 = arg3;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_DESTROYOBJECT(unsigned int client, FLPACKET_DESTROYOBJECT& info)
{
	if (CDAPDestroyObject* packet = NewPacket<CDAPDestroyObject>(factory, FLPACKET_SERVER_DESTROYOBJECT))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = static_cast<unsigned char>(info.unknown04);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_ACTIVATEOBJECT(unsigned int client, FLPACKET_ACTIVATEOBJECT& info)
{
	if (CDAPActivateObject* packet = NewPacket<CDAPActivateObject>(factory, FLPACKET_SERVER_ACTIVATEOBJECT))
	{
		packet->unknown20 = info.id;
		packet->unknown28 = info.index;
		packet->unknown24 = info.active;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_DAMAGEOBJECT(unsigned int client, unsigned int object, DamageList& damage)
{
	if (CDAPDamageSpaceObj* packet = NewPacket<CDAPDamageSpaceObj>(factory, FLPACKET_SERVER_DAMAGEOBJECT))
	{
		packet->unknown20 = object;
		packet->SetDamage(damage);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_ITEMTRACTORED(unsigned int client, FLPACKET_ITEMTRACTORED& info)
{
	if (CDAPItemTractored* packet = NewPacket<CDAPItemTractored>(factory, FLPACKET_SERVER_ITEMTRACTORED))
	{
		packet->unknown20 = info.loot;
		packet->unknown24 = info.ship;
		packet->unknown28 = info.tractor;
		packet->unknown2A = info.count;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_USE_ITEM(unsigned int client, FLPACKET_USEITEM& info)
{
	if (CDAPUseItem* packet = NewPacket<CDAPUseItem>(factory, FLPACKET_SERVER_USE_ITEM))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown26 = info.unknown06;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETHULLSTATUS(unsigned int client, float status)
{
	if (CDAPSetHullStatus* packet = NewPacket<CDAPSetHullStatus>(factory, FLPACKET_SERVER_SETHULLSTATUS))
	{
		packet->unknown20 = status;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(unsigned int client, CollisionGroupList& groups)
{
	if (CDAPSetCollisionGroups* packet = NewPacket<CDAPSetCollisionGroups>(factory, FLPACKET_SERVER_SETCOLLISIONGROUPS))
	{
		packet->SetGroups(groups);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_BURNFUSE(const unsigned int& client, FLPACKET_BURNFUSE& info)
{
	if (CDAPBurnFuse* packet = NewPacket<CDAPBurnFuse>(factory, FLPACKET_SERVER_BURNFUSE))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		packet->unknown2C = info.unknown0C;
		packet->unknown30 = info.unknown10;
		packet->unknown34 = info.unknown14;
		packet->unknown38 = info.unknown18;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_FORMATION_UPDATE(unsigned int client, unsigned int ship, Vector& offset)
{
	if (CDAPFormationUpdate* packet = NewPacket<CDAPFormationUpdate>(factory, FLPACKET_SERVER_FORMATION_UPDATE))
	{
		packet->unknown20 = ship;
		packet->unknown24 = PacketVector(offset.x, offset.y, offset.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETDIRECTIVE(const unsigned int& client, FLPACKET_SETDIRECTIVE& info)
{
	if (CDAPSetDirective* packet = NewPacket<CDAPSetDirective>(factory, FLPACKET_SERVER_SETDIRECTIVE))
	{
		packet->directive = info;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MARKOBJ(const unsigned int& client, unsigned int object, unsigned int mark)
{
	if (CDAPMarkObj* packet = NewPacket<CDAPMarkObj>(factory, FLPACKET_SERVER_MARKOBJ))
	{
		packet->unknown20 = object;
		packet->unknown24 = static_cast<unsigned char>(mark);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REPAIROBJECT(unsigned int client, FLPACKET_REPAIROBJECT& info)
{
	if (CDAPRepairObject* packet = NewPacket<CDAPRepairObject>(factory, FLPACKET_SERVER_REPAIROBJECT))
	{
		packet->unknown24 = info.unknown04;
		packet->unknown20 = info.unknown00;
		packet->unknown28 = info.unknown08;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE(const unsigned int& client, unsigned int ship_id, EquipDescVector& cargo, unsigned char arg3)
{
	if (CDAPRemoteObjectCargoUpdate* packet = NewPacket<CDAPRemoteObjectCargoUpdate>(factory, FLPACKET_SERVER_REMOTEOBJECTCARGOUPDATE))
	{
		packet->unknown24 = arg3;
		packet->unknown28 = ship_id;
		AddEquipment(packet->equipment, cargo, false);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_OBJECTCARGOUPDATE(const unsigned int& client, unsigned int object, const EquipDesc& item)
{
	if (CDAPObjectCargoUpdate* packet = NewPacket<CDAPObjectCargoUpdate>(factory, FLPACKET_SERVER_OBJECTCARGOUPDATE))
	{
		packet->unknown20 = object;
		packet->unknown28 = item.get_id();
		packet->unknown24 = item.get_arch_id();
		packet->unknown2A = static_cast<unsigned short>(item.get_count());
		packet->unknown2C = item.get_status();
		packet->unknown30 = item.get_temporary();
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SCANNOTIFY(unsigned int client, unsigned int scanner, unsigned int good)
{
	if (CDAPScanNotify* packet = NewPacket<CDAPScanNotify>(factory, FLPACKET_SERVER_SCANNOTIFY))
	{
		packet->unknown20 = scanner;
		packet->unknown24 = good;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Launch, docking, systems
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_SYSTEM_SWITCH_OUT(unsigned int client, FLPACKET_SYSTEM_SWITCH_OUT& info)
{
	if (CDAPSystemSwitchOut* packet = NewPacket<CDAPSystemSwitchOut>(factory, FLPACKET_SERVER_SYSTEM_SWITCH_OUT))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SYSTEM_SWITCH_IN(unsigned int client, FLPACKET_SYSTEM_SWITCH_IN& info)
{
	if (CDAPSystemSwitchIn* packet = NewPacket<CDAPSystemSwitchIn>(factory, FLPACKET_SERVER_SYSTEM_SWITCH_IN))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = PacketVector(info.unknown08.x, info.unknown08.y, info.unknown08.z);
		packet->unknown34 = PacketQuaternion(info.unknown14.w, info.unknown14.x, info.unknown14.y, info.unknown14.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_LAND(unsigned int client, FLPACKET_LAND& info)
{
	if (CDAPLand* packet = NewPacket<CDAPLand>(factory, FLPACKET_SERVER_LAND))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown28 = info.unknown08;
		packet->unknown24 = info.unknown04;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_LAUNCH(unsigned int client, FLPACKET_LAUNCH& info)
{
	if (CDAPLaunch* packet = NewPacket<CDAPLaunch>(factory, FLPACKET_SERVER_LAUNCH))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		packet->unknown2C = PacketVector(info.unknown1C.x, info.unknown1C.y, info.unknown1C.z);
		packet->unknown38 = PacketQuaternion(info.unknown0C.w, info.unknown0C.x, info.unknown0C.y, info.unknown0C.z);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP(unsigned int client, bool response, unsigned int ship)
{
	if (CDAPRequestCreateShipResp* packet = NewPacket<CDAPRequestCreateShipResp>(factory, FLPACKET_SERVER_REQUESTCREATESHIPRESP))
	{
		packet->unknown24 = ship;
		packet->unknown20 = response;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Equipment, cargo, money
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_SETSHIPARCH(unsigned int client, unsigned int arch_id)
{
	if (CDAPSetShipArch* packet = NewPacket<CDAPSetShipArch>(factory, FLPACKET_SERVER_SETSHIPARCH))
	{
		packet->unknown20 = arch_id;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETEQUIPMENT(unsigned int client, EquipDescVector& equipment)
{
	if (CDAPSetEquipment* packet = NewPacket<CDAPSetEquipment>(factory, FLPACKET_SERVER_SETEQUIPMENT))
	{
		AddEquipment(packet->equipment, equipment, true);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETCARGO(unsigned int client, EquipDescVector& cargo)
{
	if (CDAPSetCargo* packet = NewPacket<CDAPSetCargo>(factory, FLPACKET_SERVER_SETCARGO))
	{
		AddEquipment(packet->equipment, cargo, true);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETADDITEM(unsigned int client, unsigned int combined, const EquipDesc& item)
{
	if (CDAPSetAddItem* packet = NewPacket<CDAPSetAddItem>(factory, FLPACKET_SERVER_SETADDITEM))
	{
		packet->unknown20 = item.get_arch_id();
		packet->unknown30 = item.get_id();
		packet->unknown34 = item.get_status();
		packet->unknown24 = item.get_count();
		packet->unknown38 = item.is_equipped();
		packet->unknown39 = item.get_temporary();
		packet->unknown2C = combined;
		if (!item.is_internal())
		{
			const char* const hardpoint = item.get_hardpoint().value;
			packet->SetHardpoint(hardpoint, static_cast<unsigned int>(strlen(hardpoint)));
		}
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETREMOVEITEM(unsigned int client, unsigned int result, unsigned short id, unsigned int count)
{
	if (CDAPSetRemoveItem* packet = NewPacket<CDAPSetRemoveItem>(factory, FLPACKET_SERVER_SETREMOVEITEM))
	{
		packet->unknown28 = result;
		packet->unknown20 = id;
		packet->unknown24 = count;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETCASH(const unsigned int& client, unsigned int cash)
{
	if (CDAPSetCash* packet = NewPacket<CDAPSetCash>(factory, FLPACKET_SERVER_SETCASH))
	{
		packet->unknown20 = cash;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Reputation
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_SETREPUTATION(unsigned int client, FLPACKET_SETREPUTATION& info)
{
	if (CDAPSetReputation* packet = NewPacket<CDAPSetReputation>(factory, FLPACKET_SERVER_SETREPUTATION))
	{
		packet->target = info.vibe;
		packet->affiliation = info.affiliation;
		packet->firstName = info.firstName;
		packet->secondName = info.secondName;
		packet->SetName(info.name, static_cast<unsigned int>(wcslen(AsWide(info.name))));
		AddRelations(packet->relations, info.relations, info.relationCount);
		packet->unknown30 = info.attitude;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_ADJUSTATTITUDE(unsigned int client, FLPACKET_ADJUSTATTITUDE& info)
{
	if (CDAPAdjustAttitude* packet = NewPacket<CDAPAdjustAttitude>(factory, FLPACKET_SERVER_ADJUSTATTITUDE))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETGROUPFEELINGS(unsigned int client, FLPACKET_SETGROUPFEELINGS& info)
{
	if (CDAPSetGroupFeelings* packet = NewPacket<CDAPSetGroupFeelings>(factory, FLPACKET_SERVER_SETGROUPFEELINGS))
	{
		packet->SetName(info.name, static_cast<unsigned int>(strlen(info.name) + 1));
		AddRelations(packet->relations, info.relations, info.relationCount);
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Missions, scripts, comms
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_REQUESTSPACESCRIPT(unsigned int client, FLPACKET_REQUESTSPACESCRIPT& info)
{
	if (CDAPRequestSpaceScript* packet = NewPacket<CDAPRequestSpaceScript>(factory, FLPACKET_SERVER_REQUESTSPACESCRIPT))
	{
		packet->unknown20 = info.unknown000;
		packet->unknown28 = info.unknown108;
		if (info.unknown114 == 1)
		{
			packet->unknown34 = true;
		}
		else if (info.unknown114 == 2)
		{
			packet->unknown34 = false;
		}
		// (The shipped stub takes the length without a bound.)
		packet->SetScript(info.script, static_cast<unsigned int>(strnlen(info.script, sizeof(info.script) - 1)));
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SENDCOMM(unsigned int client, unsigned int sender, unsigned int receiver, unsigned int voice, Costume costume, unsigned int name, unsigned int* lines, int line_count, unsigned int type, float radio_silence, bool global)
{
	if (CDAPSendComm* packet = NewPacket<CDAPSendComm>(factory, FLPACKET_SERVER_SENDCOMM))
	{
		packet->unknown20 = sender;
		packet->unknown24 = receiver;
		packet->unknown28 = voice;
		packet->costume = costume;
		packet->unknown60 = name;
		packet->SetLines(lines, line_count);
		packet->unknown6C = type;
		packet->unknown70 = radio_silence;
		packet->unknown74 = global;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SENDNNMESSAGE(unsigned int client, unsigned int message)
{
	if (CDAPSendNNMessage* packet = NewPacket<CDAPSendNNMessage>(factory, FLPACKET_SERVER_SENDNNMESSAGE))
	{
		packet->unknown20 = message;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_MISSION_MESSAGE(const unsigned int& client, FLPACKET_SETMISSIONMESSAGE& info)
{
	if (CDAPSetMissionMessage* packet = NewPacket<CDAPSetMissionMessage>(factory, FLPACKET_SERVER_SET_MISSION_MESSAGE))
	{
		packet->text = info.text;
		packet->unknown28 = info.unknown18;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE(const unsigned int& client, FLPACKET_REPLACEMISSIONOBJECTIVE& info)
{
	if (CDAPReplaceMissionObjective* packet = NewPacket<CDAPReplaceMissionObjective>(factory, FLPACKET_SERVER_REPLACEMISSIONOBJECTIVE))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown20;
		packet->text = info.text;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONOBJECTIVES(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVES& info)
{
	CDAPSetMissionObjectives* const packet = NewPacket<CDAPSetMissionObjectives>(factory, FLPACKET_SERVER_SETMISSIONOBJECTIVES);
	if (packet == nullptr)
	{
		return;
	}

	packet->unknown20 = info.unknown00;
	packet->unknown24 = info.unknown3C;
	packet->unknown28 = info.unknown0C;
	packet->unknown30 = info.unknown24;

	for (unsigned int i = 0; i < info.objectiveCount; i++)
	{
		CDAPSetMissionObjectives::Objective* const objective = new CDAPSetMissionObjectives::Objective;

		objective->unknown00 = static_cast<unsigned char>(info.objectives[i].unknown18);
		objective->text = info.objectives[i].text;
		packet->AddObjective(objective);
	}

	SendPacket(client, packet);
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE(const unsigned int& client, FLPACKET_SETMISSIONOBJECTIVESTATE& info)
{
	if (CDAPSetMissionObjectiveState* packet = NewPacket<CDAPSetMissionObjectiveState>(factory, FLPACKET_SERVER_SETMISSIONOBJECTIVESTATE))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = static_cast<unsigned short>(info.unknown08);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISSIONSAVEA(unsigned int client, unsigned int strid)
{
	if (CDAPMissionSaveA* packet = NewPacket<CDAPMissionSaveA>(factory, FLPACKET_SERVER_MISSIONSAVEA))
	{
		packet->unknown20 = strid;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CFGINTERFACENOTIFICATION(const unsigned int& client, FLPACKET_CFGINTERFACENOTIFICATION& info)
{
	if (CDAPCfgInterfaceNotification* packet = NewPacket<CDAPCfgInterfaceNotification>(factory, FLPACKET_SERVER_CFGINTERFACENOTIFICATION))
	{
		packet->unknown20 = info.unknown00;
		packet->unknown24 = info.unknown04;
		packet->unknown28 = info.unknown08;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETNUMKILLS(const unsigned int& client, unsigned int kills)
{
	if (CDAPSetNumKills* packet = NewPacket<CDAPSetNumKills>(factory, FLPACKET_SERVER_SETNUMKILLS))
	{
		packet->unknown20 = kills;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONSUCCESSES(const unsigned int& client, unsigned int successes)
{
	if (CDAPSetMissionSuccesses* packet = NewPacket<CDAPSetMissionSuccesses>(factory, FLPACKET_SERVER_SETMISSIONSUCCESSES))
	{
		packet->unknown20 = successes;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SETMISSIONFAILURES(const unsigned int& client, unsigned int failures)
{
	if (CDAPSetMissionFailures* packet = NewPacket<CDAPSetMissionFailures>(factory, FLPACKET_SERVER_SETMISSIONFAILURES))
	{
		packet->unknown20 = failures;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_LOADHINT(const unsigned int& client, const CostumeHint& hint)
{
	if (CDAPLoadHint* packet = NewPacket<CDAPLoadHint>(factory, FLPACKET_SERVER_LOADHINT))
	{
		packet->hint = hint;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REQUEST_RETURNED(const unsigned int& client, unsigned int ship, unsigned int type, int response, int param)
{
	if (CDAPRequestReturned* packet = NewPacket<CDAPRequestReturned>(factory, FLPACKET_SERVER_REQUEST_RETURNED))
	{
		packet->unknown20 = ship;
		packet->unknown24 = static_cast<unsigned char>(type);
		packet->unknown25 = static_cast<char>(response);
		packet->unknown26 = static_cast<char>(param);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_CAMERA(const unsigned int& client, FLPACKET_SETCAMERA& info)
{
	if (CDAPSetCamera* packet = NewPacket<CDAPSetCamera>(factory, FLPACKET_SERVER_SET_CAMERA))
	{
		packet->unknown20 = PacketVector(info.unknown00.x, info.unknown00.y, info.unknown00.z);
		packet->unknown2C = PacketQuaternion(info.unknown0C.w, info.unknown0C.x, info.unknown0C.y, info.unknown0C.z);
		packet->unknown3C = info.unknown1C;
		packet->unknown40 = info.unknown20;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_REVERT_CAMERA(const unsigned int& client)
{
	if (CDAPRevertCamera* packet = NewPacket<CDAPRevertCamera>(factory, FLPACKET_SERVER_REVERT_CAMERA))
	{
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_STORY_CUE(const unsigned int& client, const unsigned int& cue)
{
	if (CDAPSetStoryCue* packet = NewPacket<CDAPSetStoryCue>(factory, FLPACKET_SERVER_SET_STORY_CUE))
	{
		packet->unknown20 = cue;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_SET_MUSIC(unsigned int client, unsigned int space_music, unsigned int danger_music, unsigned int battle_music, unsigned int override_music, bool play_once, float cross_fade_duration)
{
	if (CDAPSetMusic* packet = NewPacket<CDAPSetMusic>(factory, FLPACKET_SERVER_SET_MUSIC))
	{
		packet->unknown20 = space_music;
		packet->unknown24 = danger_music;
		packet->unknown28 = battle_music;
		packet->unknown2C = override_music;
		packet->unknown30 = play_once;
		packet->unknown34 = cross_fade_duration;
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_CANCEL_MUSIC(unsigned int client)
{
	if (CDAPCancelMusic* packet = NewPacket<CDAPCancelMusic>(factory, FLPACKET_SERVER_CANCEL_MUSIC))
	{
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_PLAY_SOUND_EFFECT(unsigned int client, unsigned int sound)
{
	if (CDAPPlaySoundEffect* packet = NewPacket<CDAPPlaySoundEffect>(factory, FLPACKET_SERVER_PLAY_SOUND_EFFECT))
	{
		packet->unknown20 = sound;
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// The players of the server, FLPACKET_SERVER_MISCOBJUPDATE
//--------------------------------------------------------------------------//

void IClientImpl::Send_FLPACKET_SERVER_PLAYERLIST(unsigned int client, const unsigned short* name, unsigned int player, char quiet)
{
	if (CDAPPlayerList* packet = NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST))
	{
		packet->unknown20 = 1;
		packet->unknown2C = quiet;
		packet->SetName(name, player);
		SendPacket(client, packet);
	}
}

void IClientImpl::PlayerIsLeavingServer(unsigned int client, unsigned int player)
{
	if (CDAPPlayerList* packet = NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST))
	{
		packet->unknown20 = 2;
		packet->SetName(nullptr, player);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_PLAYERLIST_2(unsigned int client)
{
	if (CDAPPlayerList* packet = NewPacket<CDAPPlayerList>(factory, FLPACKET_SERVER_PLAYERLIST))
	{
		packet->unknown20 = 0;
		packet->SetName(nullptr, 0);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_6(unsigned int client, unsigned int ship_id, unsigned int group_id)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown28(ship_id);
		packet->SetUnknown34(group_id);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_7(unsigned int client, unsigned int mission, unsigned int set_by)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown38(mission, set_by);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE(unsigned int client, const std::wstring& text)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown40(text);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_2(unsigned int client, unsigned int ship_id, unsigned int affiliation)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown28(ship_id);
		packet->SetUnknown54(affiliation);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_3(unsigned int client, unsigned int player, unsigned int rank)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown24(player);
		packet->SetUnknown2C(static_cast<unsigned short>(rank));
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_4(unsigned int client, unsigned int player, unsigned int group_id)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown24(player);
		packet->SetUnknown34(group_id);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_5(unsigned int client, unsigned int player, unsigned int system)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		packet->SetUnknown24(player);
		packet->SetUnknown30(system);
		SendPacket(client, packet);
	}
}

void IClientImpl::Send_FLPACKET_SERVER_MISCOBJUPDATE_8(unsigned int client, std::vector<unsigned int>& list)
{
	if (CDAPMiscObjUpdate* packet = NewPacket<CDAPMiscObjUpdate>(factory, FLPACKET_SERVER_MISCOBJUPDATE))
	{
		for (unsigned int value : list)
		{
			packet->AddUnknown5C(value);
		}
		SendPacket(client, packet);
	}
}

//--------------------------------------------------------------------------//
// Chat, statistics
//--------------------------------------------------------------------------//

void IClientImpl::DispatchChat(CHAT_ID to, CHAT_ID from, unsigned long size, const void* rdl)
{
	if (CDAPChatMsg* packet = NewPacket<CDAPChatMsg>(factory, FLPACKET_COMMON_CHATMSG))
	{
		packet->SetData(rdl, size);
		packet->to = to;
		packet->from = from;
		SendPacket(to.id, packet);
	}
}

void IClientImpl::DumpPacketStats(const char* file_name)
{
	GetPacketFactory()->DumpStats(file_name);
}
