#include <string.h>

#include <algorithm>
#include <bitset>
#include <memory>

#include <Common/BaseData.h>
#include <Common/BaseDataList.h>
#include <Common/CharPlaceInfo.h>
#include <Common/GoodInfo.h>
#include <Common/GoodList.h>
#include <Common/MarketGoodInfo.h>
#include <Common/MissionVendorAcceptance.h>
#include <Common/RoomData.h>

#include "ServerInternal.h"
#include "gf/BaseDB.h"

/*
 * BaseDB.cpp
 *
 * The database of the bases (gf/BaseDB.h): the records of the rooms and
 * bases, told to the clients that are there, the market of a base, and what
 * the rest of the server calls when it starts, runs a frame, stops and logs a
 * player out.
 */

namespace
{
	// What a player's character in a room does.
	const char* const PLAYER_FIDGET_SCRIPT = "scripts\\extras\\player_fidget.thn";

	// GoodInfo::type of a commodity.
	const int GOOD_COMMODITY = 0;

	// The kinds of records, as the reports name them.
	const char* const CHARACTER_KIND = "npc character";
	const char* const BEHAVIOR_KIND = "behavior";
	const char* const MISSION_KIND = "mission vendor offer";
	const char* const NEWS_KIND = "news broadcast";
	const char* const AMBIENT_KIND = "ambient script";

	// The ids of one kind of record: 4096 of them, handed out round robin (the
	// next free one after the last handed out), -1 when all are taken. (The
	// shipped search never ended when every id was taken and the last one
	// handed out was 0, and freeing an id out of range threw.)
	class IDAllocator
	{
	public:
		int alloc()
		{
			for (unsigned int step = 1; step < ID_COUNT; step++)
			{
				const unsigned int id = (last + step) % ID_COUNT;
				if (!used[id])
				{
					used[id] = true;
					last = id;
					return static_cast<int>(id);
				}
			}
			return -1;
		}

		void free(unsigned int id)
		{
			if (id < ID_COUNT)
			{
				used[id] = false;
			}
		}

	private:
		static const unsigned int ID_COUNT = 4096;

		std::bitset<ID_COUNT> used;
		unsigned int last = 0;
	};

	// As shipped, the ids stay taken across a shutdown of the bases: the
	// records the content did not destroy keep theirs.
	IDAllocator characterIDs;
	IDAllocator behaviorIDs;
	IDAllocator ambientIDs;
	IDAllocator missionIDs;
	IDAllocator newsIDs;

	// The ids of the characters start at 1: 0 is no character.
	unsigned int AllocCharacterID()
	{
		const int index = characterIDs.alloc();
		return index < 0 ? static_cast<unsigned int>(-1) : static_cast<unsigned int>(index) + 1;
	}

	void FreeCharacterID(unsigned int id)
	{
		characterIDs.free(id - 1);
	}

	// The commodities of a market a base sells or buys, in the market's order.
	template <class Predicate>
	int CountCommodities(const BaseData* data, Predicate traded)
	{
		int count = 0;
		for (const auto& entry : data->market)
		{
			const MarketGoodInfo& info = entry.second;
			const GoodInfo* good = GoodList::find_by_id(info.goodID);
			if (good != nullptr && good->type == GOOD_COMMODITY && traded(info))
			{
				count++;
			}
		}
		return count;
	}

	template <class Predicate>
	void ListCommodities(const BaseData* data, Predicate traded, unsigned int* goods, int* count)
	{
		const int room = *count;
		int n = 0;
		for (const auto& entry : data->market)
		{
			const MarketGoodInfo& info = entry.second;
			const GoodInfo* good = GoodList::find_by_id(info.goodID);
			if (good != nullptr && good->type == GOOD_COMMODITY && traded(info) && n < room)
			{
				goods[n++] = info.goodID;
			}
		}
		*count = n;
	}

	// Adds a client to a list once (false: it was there).
	bool AddClient(ClientList& clients, unsigned int client)
	{
		if (std::find(clients.begin(), clients.end(), client) != clients.end())
		{
			return false;
		}
		clients.push_back(client);
		return true;
	}

	void RemoveClient(ClientList& clients, unsigned int client)
	{
		auto it = std::find(clients.begin(), clients.end(), client);
		if (it != clients.end())
		{
			clients.erase(it);
		}
	}

	// The room or base a record is in (null, reported, for an id not known).
	template <class Place>
	Place* FindPlace(const std::map<unsigned int, Place*>& places, unsigned int id, const char* kind)
	{
		auto it = places.find(id);
		if (it == places.end())
		{
			SERVER_ERROR("Could not find %s %u\n", kind, id);
			return nullptr;
		}
		return it->second;
	}

	// Forgets where a record was (an id not known is reported: as shipped, the
	// removal of an unknown record reports it twice).
	template <class Place>
	void ForgetPlace(std::map<unsigned int, Place*>& places, unsigned int id, const char* kind)
	{
		if (places.erase(id) == 0)
		{
			SERVER_ERROR("Could not find %s %u\n", kind, id);
		}
	}

	BaseDB baseDB;
}

//-----------------------------------------------------------------------------
// Records
//-----------------------------------------------------------------------------

void CharacterRecord::send(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFUPDATECHAR(to, properties);
}

void CharacterRecord::unsend(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFDESTROYCHARACTER(to, properties.room, properties.id);
}

void CharacterRecord::send_complete(unsigned int to, unsigned int room)
{
	pClient->Send_FLPACKET_SERVER_GFCOMPLETECHARLIST(to, room);
}

void BehaviorRecord::send(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFSCRIPTBEHAVIOR(to, behavior);
}

void BehaviorRecord::unsend(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFDESTROYSCRIPTBEHAVIOR(to, behavior.room, behavior.id);
}

void BehaviorRecord::send_complete(unsigned int to, unsigned int room)
{
	pClient->Send_FLPACKET_SERVER_GFCOMPLETESCRIPTBEHAVIORLIST(to, room);
}

void AmbientScriptRecord::send(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFUPDATEAMBIENTSCRIPT(to, properties);
}

void AmbientScriptRecord::unsend(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFDESTROYAMBIENTSCRIPT(to, properties.room, properties.id);
}

void AmbientScriptRecord::send_complete(unsigned int to, unsigned int room)
{
	pClient->Send_FLPACKET_SERVER_GFCOMPLETEAMBIENTSCRIPTLIST(to, room);
}

void MissionComputerRecord::send(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFUPDATEMISSIONCOMPUTER(to, properties);
}

void MissionComputerRecord::unsend(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFDESTROYMISSIONCOMPUTER(to, properties.base, properties.id);
}

void MissionComputerRecord::send_complete(unsigned int to, unsigned int base)
{
	pClient->Send_FLPACKET_SERVER_GFCOMPLETEMISSIONCOMPUTERLIST(to, base);
}

void NewsBroadcastRecord::send(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFUPDATENEWSBROADCAST(to, properties);
}

void NewsBroadcastRecord::unsend(unsigned int to) const
{
	pClient->Send_FLPACKET_SERVER_GFDESTROYNEWSBROADCAST(to, properties.base, properties.id);
}

void NewsBroadcastRecord::send_complete(unsigned int to, unsigned int base)
{
	pClient->Send_FLPACKET_SERVER_GFCOMPLETENEWSBROADCASTLIST(to, base);
}

//-----------------------------------------------------------------------------
// BaseRoom
//-----------------------------------------------------------------------------

void BaseRoom::add_player(unsigned int client)
{
	PlayerData& player = Players[client];

	auto record = std::make_unique<CharacterRecord>();
	CharacterProperties& properties = record->properties;
	properties.id = AllocCharacterID();
	properties.client = client;
	properties.room = id;
	properties.individualName = 0;
	properties.affiliation = -1;
	properties.name = AsWide(player.get_character_name());
	properties.costume = player.get_costume();
	properties.script = PLAYER_FIDGET_SCRIPT;
	properties.behavior = -1;
	properties.voice = CreateID(player.voice.data);
	properties.occupancy = 1;
	properties.posture = 0;

	// Every client in the room sees it.
	characters.add(std::move(record), 0, clients);
}

void BaseRoom::remove_player(unsigned int client)
{
	for (const std::unique_ptr<CharacterRecord>& record : characters.get_records())
	{
		if (record->properties.client == client)
		{
			const unsigned int character = record->get_id();
			remove_character(character);
			return;
		}
	}
}

unsigned int BaseRoom::add_character(const CharacterProperties& properties, unsigned int client)
{
	auto record = std::make_unique<CharacterRecord>();
	record->properties = properties;
	const unsigned int character = AllocCharacterID();
	record->properties.id = character;

	// A character at a placement takes the placement's posture. (A placement
	// the room does not have leaves it without one; the shipped server read
	// in front of the placements.)
	int posture = -1;
	if (!properties.placement.empty())
	{
		const CharPlaceInfo* placement = get_placement(find_placement(properties.placement.c_str()));
		if (placement != nullptr)
		{
			posture = placement->posture;
		}
	}
	record->properties.occupancy = 0;
	record->properties.posture = posture;

	characters.add(std::move(record), client, clients);
	return character;
}

void BaseRoom::remove_character(unsigned int character)
{
	characters.remove(character, clients);
	FreeCharacterID(character);
}

CharacterRecord* BaseRoom::find_character(unsigned int character) const
{
	return characters.find(character);
}

unsigned int BaseRoom::add_behavior(const ScriptBehavior& behavior, unsigned int client)
{
	auto record = std::make_unique<BehaviorRecord>();
	record->behavior = behavior;
	const unsigned int added = static_cast<unsigned int>(behaviorIDs.alloc());
	record->behavior.id = added;
	behaviors.add(std::move(record), client, clients);
	return added;
}

void BaseRoom::remove_behavior(unsigned int behavior)
{
	behaviors.remove(behavior, clients);
	behaviorIDs.free(behavior);
}

unsigned int BaseRoom::add_ambient(const AmbientScriptProperties& properties, unsigned int client)
{
	auto record = std::make_unique<AmbientScriptRecord>();
	record->properties = properties;
	const unsigned int added = static_cast<unsigned int>(ambientIDs.alloc());
	record->properties.id = added;
	ambients.add(std::move(record), client, clients);
	return added;
}

void BaseRoom::remove_ambient(unsigned int ambient)
{
	ambients.remove(ambient, clients);
	ambientIDs.free(ambient);
}

unsigned int BaseRoom::get_start_room() const
{
	for (const std::unique_ptr<BehaviorRecord>& record : behaviors.get_records())
	{
		if (record->behavior.startRoom != 0)
		{
			return record->behavior.startRoom;
		}
	}
	return 0;
}

int BaseRoom::get_placement_count() const
{
	return data->placements.count();
}

int BaseRoom::find_placement(const char* name) const
{
	for (int i = 0; i < get_placement_count(); i++)
	{
		const char* placement = data->placements[i]->name;
		if (placement != nullptr && _stricmp(placement, name) == 0)
		{
			return i;
		}
	}
	return -1;
}

const CharPlaceInfo* BaseRoom::get_placement(int index) const
{
	// (The shipped server did not check the index.)
	if (index < 0 || index >= get_placement_count())
	{
		return nullptr;
	}
	return data->placements[index];
}

void BaseRoom::enumerate_placements(void (*callback)(int index, INI_Reader* ini, void* context), void* context) const
{
	data->enumerate_CharacterPlacement_ini(callback, context);
}

unsigned int BaseRoom::get_character_on_placement(unsigned int client, int index) const
{
	const CharPlaceInfo* placement = get_placement(index);
	if (placement == nullptr || placement->name == nullptr)
	{
		return 0;
	}

	for (const std::unique_ptr<CharacterRecord>& record : characters.get_records())
	{
		const std::string& at = record->properties.placement;
		if (!at.empty() && _stricmp(at.c_str(), placement->name) == 0 && record->is_for(client))
		{
			return record->get_id();
		}
	}
	return 0;
}

void BaseRoom::add_client(unsigned int client)
{
	if (AddClient(clients, client))
	{
		characters.send_all(client, id);
		behaviors.send_all(client, id);
		ambients.send_all(client, id);
	}
}

void BaseRoom::remove_client(unsigned int client)
{
	RemoveClient(clients, client);
}

void BaseRoom::update()
{
	characters.update(clients);
	behaviors.update(clients);
	ambients.update(clients);
}

//-----------------------------------------------------------------------------
// BaseInfo
//-----------------------------------------------------------------------------

BaseInfo::BaseInfo(BaseData* data) : data(data), id(data->baseID)
{
	rooms.reserve(data->roomDataList.size());
	for (RoomData* room : data->roomDataList)
	{
		rooms.emplace_back(room->roomID, room);
	}
}

void BaseInfo::send_start_room(unsigned int client) const
{
	// The base's start room, unless a script behaviour names another (the
	// first one that does, in the order of the rooms).
	unsigned int room = data->startLocation;
	if (room == 0)
	{
		SERVER_ERROR("No start room in base %u\n", data->baseID);
	}

	for (const BaseRoom& r : rooms)
	{
		const unsigned int start = r.get_start_room();
		if (start != 0)
		{
			room = start;
			break;
		}
	}

	pClient->Send_FLPACKET_SERVER_SETSTARTROOM(client, id, room);
}

const MarketGoodInfo* BaseInfo::get_market_good(unsigned int good) const
{
	auto it = data->market.find(good);
	return it != data->market.end() ? &it->second : nullptr;
}

int BaseInfo::get_min_inventory(unsigned int good) const
{
	const MarketGoodInfo* info = get_market_good(good);
	return info != nullptr ? info->minimum : 0;
}

float BaseInfo::get_price(unsigned int good) const
{
	const MarketGoodInfo* info = get_market_good(good);
	if (info != nullptr)
	{
		return info->price;
	}

	// (A good that does not exist costs nothing; the shipped server crashed.)
	const GoodInfo* nominal = GoodList::find_by_id(good);
	return nominal != nullptr ? nominal->price : 0.0f;
}

bool BaseInfo::is_in_demand(unsigned int good) const
{
	const MarketGoodInfo* info = get_market_good(good);
	return info != nullptr && IsBoughtByBase(*info);
}

int BaseInfo::get_num_for_sale() const
{
	return CountCommodities(data, IsSoldByBase);
}

int BaseInfo::get_num_in_demand() const
{
	return CountCommodities(data, IsBoughtByBase);
}

void BaseInfo::get_for_sale(unsigned int* goods, int* count) const
{
	ListCommodities(data, IsSoldByBase, goods, count);
}

void BaseInfo::get_in_demand(unsigned int* goods, int* count) const
{
	ListCommodities(data, IsBoughtByBase, goods, count);
}

unsigned int BaseInfo::add_mission(const MissionVendorProperties& properties, unsigned int client)
{
	auto record = std::make_unique<MissionComputerRecord>();
	record->properties = properties;
	const unsigned int added = static_cast<unsigned int>(missionIDs.alloc());
	record->properties.id = added;
	missions.add(std::move(record), client, clients);
	return added;
}

void BaseInfo::remove_mission(unsigned int mission)
{
	missions.remove(mission, clients);
	missionIDs.free(mission);
}

int BaseInfo::get_mission_count(unsigned int client) const
{
	return missions.count(client);
}

void BaseInfo::send_mission_acceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client) const
{
	MissionVendorAcceptance acceptance;
	acceptance.mission = mission;
	acceptance.base = id;
	acceptance.accepted = accepted;
	acceptance.text = text;
	pClient->Send_FLPACKET_SERVER_GFMISSIONVENDORACCEPTANCE(client, acceptance);
}

unsigned int BaseInfo::add_news(const NewsBroadcastProperties& properties, unsigned int client)
{
	auto record = std::make_unique<NewsBroadcastRecord>();
	record->properties = properties;
	const unsigned int added = static_cast<unsigned int>(newsIDs.alloc());
	record->properties.id = added;
	news.add(std::move(record), client, clients);
	return added;
}

void BaseInfo::remove_news(unsigned int item)
{
	news.remove(item, clients);
	newsIDs.free(item);
}

void BaseInfo::add_client(unsigned int client)
{
	if (AddClient(clients, client))
	{
		send_start_room(client);
		missions.send_all(client, id);
		news.send_all(client, id);
	}
}

void BaseInfo::remove_client(unsigned int client)
{
	RemoveClient(clients, client);
}

void BaseInfo::update()
{
	for (BaseRoom& room : rooms)
	{
		if (room.has_clients())
		{
			room.update();
		}
	}
	missions.update(clients);
	news.update(clients);
}

//-----------------------------------------------------------------------------
// BaseDB
//-----------------------------------------------------------------------------

BaseDB* BaseDB::get()
{
	return &baseDB;
}

void BaseDB::load()
{
	BaseDataList* list = BaseDataList_get();

	bases.reserve(list->baseDataList.size());
	for (BaseData* data : list->baseDataList)
	{
		bases.emplace_back(data);
	}

	for (BaseInfo& base : bases)
	{
		baseMap.emplace(base.get_id(), &base);
		for (BaseRoom& room : base.get_rooms())
		{
			roomMap.emplace(room.get_id(), &room);
		}
	}
}

void BaseDB::shutdown()
{
	baseMap.clear();
	roomMap.clear();
	characterMap.clear();
	behaviorMap.clear();
	missionMap.clear();
	newsMap.clear();
	ambientMap.clear();
	bases.clear();
}

void BaseDB::update()
{
	for (BaseInfo& base : bases)
	{
		if (base.has_clients())
		{
			base.update();
		}
	}
}

BaseInfo* BaseDB::get_base(unsigned int base)
{
	auto it = baseMap.find(base);
	if (it == baseMap.end())
	{
		SERVER_ERROR("Base %u is invalid\n", base);
		return nullptr;
	}
	return it->second;
}

BaseRoom* BaseDB::get_room(unsigned int room)
{
	auto it = roomMap.find(room);
	if (it == roomMap.end())
	{
		SERVER_ERROR("Location %u is invalid\n", room);
		return nullptr;
	}
	return it->second;
}

void BaseDB::enter_base(unsigned int, unsigned int base)
{
	BaseInfo* info = get_base(base);
	if (info != nullptr)
	{
		for (BaseRoom& room : info->get_rooms())
		{
			room.get_data()->load();
		}
	}
}

void BaseDB::exit_base(unsigned int, unsigned int base)
{
	BaseInfo* info = get_base(base);
	if (info != nullptr)
	{
		for (BaseRoom& room : info->get_rooms())
		{
			room.get_data()->unload();
		}
	}
}

void BaseDB::enter_location(unsigned int client, unsigned int room)
{
	BaseRoom* location = get_room(room);
	if (location != nullptr)
	{
		location->add_player(client);
	}
}

void BaseDB::exit_location(unsigned int client, unsigned int room)
{
	BaseRoom* location = get_room(room);
	if (location != nullptr)
	{
		location->remove_player(client);
	}
}

void BaseDB::base_info_request(unsigned int client, unsigned int base, bool enter)
{
	BaseInfo* info = get_base(base);
	if (info == nullptr)
	{
		return;
	}

	if (enter)
	{
		info->add_client(client);
	}
	else
	{
		info->remove_client(client);
	}
}

void BaseDB::location_info_request(unsigned int client, unsigned int room, bool enter)
{
	BaseRoom* location = get_room(room);
	if (location == nullptr)
	{
		return;
	}

	if (enter)
	{
		location->add_client(client);
	}
	else
	{
		location->remove_client(client);
	}
}

// The records the content makes in a room or a base it does not know get no
// id (0 for a character, -1 for the others); the shipped server crashed.

unsigned int BaseDB::add_character(const CharacterProperties& properties, unsigned int client)
{
	BaseRoom* room = get_room(properties.room);
	if (room == nullptr)
	{
		return 0;
	}

	const unsigned int character = room->add_character(properties, client);
	characterMap.emplace(character, room);
	return character;
}

void BaseDB::remove_character(unsigned int character)
{
	BaseRoom* room = FindPlace(characterMap, character, CHARACTER_KIND);
	if (room != nullptr)
	{
		room->remove_character(character);
	}
	ForgetPlace(characterMap, character, CHARACTER_KIND);
}

void BaseDB::set_character_behavior(unsigned int character, unsigned long behavior)
{
	BaseRoom* room = FindPlace(characterMap, character, CHARACTER_KIND);
	if (room == nullptr)
	{
		return;
	}

	// (The shipped server wrote through a null record when the character was
	// not in its room.)
	CharacterRecord* record = room->find_character(character);
	if (record != nullptr)
	{
		record->properties.behavior = static_cast<int>(behavior);
		record->changed = true;
	}
}

unsigned int BaseDB::add_behavior(const ScriptBehavior& behavior, unsigned int client)
{
	BaseRoom* room = get_room(behavior.room);
	if (room == nullptr)
	{
		return static_cast<unsigned int>(-1);
	}

	const unsigned int added = room->add_behavior(behavior, client);
	behaviorMap.emplace(added, room);
	return added;
}

void BaseDB::remove_behavior(unsigned int behavior)
{
	BaseRoom* room = FindPlace(behaviorMap, behavior, BEHAVIOR_KIND);
	if (room != nullptr)
	{
		room->remove_behavior(behavior);
	}
	ForgetPlace(behaviorMap, behavior, BEHAVIOR_KIND);
}

unsigned int BaseDB::add_mission(const MissionVendorProperties& properties, unsigned int client)
{
	BaseInfo* base = get_base(properties.base);
	if (base == nullptr)
	{
		return static_cast<unsigned int>(-1);
	}

	const unsigned int added = base->add_mission(properties, client);
	missionMap.emplace(added, base);
	return added;
}

void BaseDB::remove_mission(unsigned int mission)
{
	BaseInfo* base = FindPlace(missionMap, mission, MISSION_KIND);
	if (base != nullptr)
	{
		base->remove_mission(mission);
	}
	ForgetPlace(missionMap, mission, MISSION_KIND);
}

int BaseDB::get_mission_count(unsigned int base, unsigned int client)
{
	// (0 for a base not known; the shipped server crashed.)
	BaseInfo* info = get_base(base);
	return info != nullptr ? info->get_mission_count(client) : 0;
}

void BaseDB::mission_acceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client)
{
	BaseInfo* base = FindPlace(missionMap, static_cast<unsigned int>(mission), MISSION_KIND);
	if (base != nullptr)
	{
		base->send_mission_acceptance(mission, accepted, text, client);
	}
}

unsigned int BaseDB::add_news(const NewsBroadcastProperties& properties, unsigned int client)
{
	BaseInfo* base = get_base(properties.base);
	if (base == nullptr)
	{
		return static_cast<unsigned int>(-1);
	}

	const unsigned int added = base->add_news(properties, client);
	newsMap.emplace(added, base);
	return added;
}

void BaseDB::remove_news(unsigned int item)
{
	BaseInfo* base = FindPlace(newsMap, item, NEWS_KIND);
	if (base != nullptr)
	{
		base->remove_news(item);
	}
	ForgetPlace(newsMap, item, NEWS_KIND);
}

unsigned int BaseDB::add_ambient(const AmbientScriptProperties& properties, unsigned int client)
{
	BaseRoom* room = get_room(properties.room);
	if (room == nullptr)
	{
		return static_cast<unsigned int>(-1);
	}

	const unsigned int added = room->add_ambient(properties, client);
	ambientMap.emplace(added, room);
	return added;
}

void BaseDB::remove_ambient(unsigned int ambient)
{
	BaseRoom* room = FindPlace(ambientMap, ambient, AMBIENT_KIND);
	if (room != nullptr)
	{
		room->remove_ambient(ambient);
	}
	ForgetPlace(ambientMap, ambient, AMBIENT_KIND);
}

//-----------------------------------------------------------------------------
// What the rest of the server calls
//-----------------------------------------------------------------------------

void StartupBases(unsigned int)
{
	BaseDB::get()->load();
}

void UpdateBases(float)
{
	BaseDB::get()->update();
}

void ShutdownBases()
{
	BaseDB::get()->shutdown();
}

void RemoveClientFromBase(unsigned int client)
{
	PlayerData& player = Players[client];
	const unsigned int location = player.location;
	const unsigned int base = player.base;

	if ((base & 0x3FFFFFFF) != 0)
	{
		if ((location & 0x3FFFFFFF) != 0)
		{
			BaseDB::get()->exit_location(client, location);
		}
		BaseDB::get()->exit_base(client, base);
	}

	player.base = 0;
	player.location = 0;
}
