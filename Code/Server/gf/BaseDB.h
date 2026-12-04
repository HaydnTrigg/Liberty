#pragma once

#ifndef BASEDB_H
#define BASEDB_H

#include <map>
#include <memory>
#include <vector>

#include <Common/AmbientScriptProperties.h>
#include <Common/CharacterProperties.h>
#include <Common/MissionVendorProperties.h>
#include <Common/NewsBroadcastProperties.h>
#include <Common/ScriptBehavior.h>

/*
 * BaseDB.h
 *
 * The server's database of the bases (BaseDB::get()). Per room of a base it
 * keeps the characters standing there (the players' and the NPCs the content
 * places), the script behaviours and the ambient scripts; per base the offers
 * of the mission vendor and the news. Each of these is a record: the content
 * makes and destroys them (pub::GF), and the clients in the room or base are
 * told about each one as it comes, goes or changes. A record can be meant for
 * one client only. A client is told about what is there when it asks
 * (BaseInfoRequest / LocationInfoRequest).
 *
 * The bases and rooms are those of Common.dll's BaseDataList, made at startup.
 */

class BaseData;
class INI_Reader;
class RoomData;
struct CharPlaceInfo;
struct FmtStr;
struct MarketGoodInfo;

// The clients in a room or a base, in the order they came in.
typedef std::vector<unsigned int> ClientList;

//-----------------------------------------------------------------------------
// Records
//-----------------------------------------------------------------------------

// What every record has: the client it is meant for, and whether it changed
// since the clients there were told.
struct BroadcastRecord
{
	// Whether the record goes to 'to'.
	bool is_for(unsigned int to) const
	{
		return to == 0 || client == 0 || client == to;
	}

	unsigned int client = 0;				// the only client that gets it (0: every client there)
	bool changed = false;					// to be sent again (BaseDB::update)
};

// A character in a room.
struct CharacterRecord : public BroadcastRecord
{
	unsigned int get_id() const
	{
		return properties.id;
	}

	void send(unsigned int to) const;
	void unsend(unsigned int to) const;
	static void send_complete(unsigned int to, unsigned int room);

	CharacterProperties properties;
};

// A script behaviour of a room.
struct BehaviorRecord : public BroadcastRecord
{
	unsigned int get_id() const
	{
		return behavior.id;
	}

	void send(unsigned int to) const;
	void unsend(unsigned int to) const;
	static void send_complete(unsigned int to, unsigned int room);

	ScriptBehavior behavior;
};

// An ambient script of a room.
struct AmbientScriptRecord : public BroadcastRecord
{
	unsigned int get_id() const
	{
		return properties.id;
	}

	void send(unsigned int to) const;
	void unsend(unsigned int to) const;
	static void send_complete(unsigned int to, unsigned int room);

	AmbientScriptProperties properties;
};

// An offer of a base's mission vendor.
struct MissionComputerRecord : public BroadcastRecord
{
	unsigned int get_id() const
	{
		return properties.id;
	}

	void send(unsigned int to) const;
	void unsend(unsigned int to) const;
	static void send_complete(unsigned int to, unsigned int base);

	MissionVendorProperties properties;
};

// A news item of a base.
struct NewsBroadcastRecord : public BroadcastRecord
{
	unsigned int get_id() const
	{
		return properties.id;
	}

	void send(unsigned int to) const;
	void unsend(unsigned int to) const;
	static void send_complete(unsigned int to, unsigned int base);

	NewsBroadcastProperties properties;
};

// The records of one kind in a room or a base, oldest first. Owns them. The
// clients told are those of the room or base ('clients').
template <class T>
class RecordList
{
public:
	// Adds a record meant for 'client' (0: every client) and tells the
	// clients there about it.
	T& add(std::unique_ptr<T> record, unsigned int client, const ClientList& clients)
	{
		record->client = client;
		T& added = *records.emplace_back(std::move(record));
		send(added, clients);
		return added;
	}

	// The record with this id (null: none).
	T* find(unsigned int id) const
	{
		for (const std::unique_ptr<T>& record : records)
		{
			if (record->get_id() == id)
			{
				return record.get();
			}
		}
		return nullptr;
	}

	// Tells the clients there to forget the record with this id, and deletes
	// it.
	void remove(unsigned int id, const ClientList& clients)
	{
		for (auto it = records.begin(); it != records.end(); ++it)
		{
			const T& record = **it;
			if (record.get_id() == id)
			{
				for (unsigned int to : clients)
				{
					if (record.is_for(to))
					{
						record.unsend(to);
					}
				}
				records.erase(it);
				return;
			}
		}
	}

	// Tells the clients there about the records that changed.
	void update(const ClientList& clients)
	{
		for (const std::unique_ptr<T>& record : records)
		{
			if (record->changed)
			{
				send(*record, clients);
				record->changed = false;
			}
		}
	}

	// Tells a client that comes in about the records it gets, then that the
	// list of the room or base ('place') is complete.
	void send_all(unsigned int to, unsigned int place) const
	{
		for (const std::unique_ptr<T>& record : records)
		{
			if (record->is_for(to))
			{
				record->send(to);
			}
		}
		T::send_complete(to, place);
	}

	// The number of records 'to' gets.
	int count(unsigned int to) const
	{
		int n = 0;
		for (const std::unique_ptr<T>& record : records)
		{
			if (record->is_for(to))
			{
				n++;
			}
		}
		return n;
	}

	const std::vector<std::unique_ptr<T>>& get_records() const
	{
		return records;
	}

private:
	void send(const T& record, const ClientList& clients) const
	{
		for (unsigned int to : clients)
		{
			if (record.is_for(to))
			{
				record.send(to);
			}
		}
	}

	std::vector<std::unique_ptr<T>> records;
};

//-----------------------------------------------------------------------------
// Rooms and bases
//-----------------------------------------------------------------------------

// A room of a base.
class BaseRoom
{
public:
	BaseRoom(unsigned int id, RoomData* data) : id(id), data(data)
	{
	}

	unsigned int get_id() const
	{
		return id;
	}

	RoomData* get_data() const
	{
		return data;
	}

	// A player's character comes in with the player, and goes with it.
	void add_player(unsigned int client);
	void remove_player(unsigned int client);

	// The content's characters (the new one's id; 'client': the only client
	// that sees it, 0 for all).
	unsigned int add_character(const CharacterProperties& properties, unsigned int client);
	void remove_character(unsigned int id);
	CharacterRecord* find_character(unsigned int id) const;

	unsigned int add_behavior(const ScriptBehavior& behavior, unsigned int client);
	void remove_behavior(unsigned int id);

	unsigned int add_ambient(const AmbientScriptProperties& properties, unsigned int client);
	void remove_ambient(unsigned int id);

	// The room a script behaviour of this room names as the room a landing
	// player starts in (0: none).
	unsigned int get_start_room() const;

	// The character placements of the room (find_placement: -1 for none;
	// get_placement: null for an index out of range).
	int get_placement_count() const;
	int find_placement(const char* name) const;
	const CharPlaceInfo* get_placement(int index) const;
	void enumerate_placements(void (*callback)(int index, INI_Reader* ini, void* context), void* context) const;

	// The character standing at a placement that 'client' sees (0: none).
	unsigned int get_character_on_placement(unsigned int client, int index) const;

	// A client comes in (it is told what is there) or goes.
	void add_client(unsigned int client);
	void remove_client(unsigned int client);

	bool has_clients() const
	{
		return !clients.empty();
	}

	// Tells the clients there about the records that changed.
	void update();

private:
	unsigned int id;						// the location id
	RoomData* data;
	RecordList<CharacterRecord> characters;
	RecordList<BehaviorRecord> behaviors;
	RecordList<AmbientScriptRecord> ambients;
	ClientList clients;
};

// A base: its rooms, its market (Common.dll's BaseData), its mission offers
// and news.
class BaseInfo
{
public:
	explicit BaseInfo(BaseData* data);

	unsigned int get_id() const
	{
		return id;
	}

	std::vector<BaseRoom>& get_rooms()
	{
		return rooms;
	}

	// Tells a client that lands which room it starts in.
	void send_start_room(unsigned int client) const;

	// The market: a good's entry (null: the base does not trade it), its
	// minimum stock, its price here (else the nominal price) and whether the
	// base buys it; the commodities the base sells or buys ('count': the room
	// in 'goods' in, the number written out).
	const MarketGoodInfo* get_market_good(unsigned int good) const;
	int get_min_inventory(unsigned int good) const;
	float get_price(unsigned int good) const;
	bool is_in_demand(unsigned int good) const;
	int get_num_for_sale() const;
	int get_num_in_demand() const;
	void get_for_sale(unsigned int* goods, int* count) const;
	void get_in_demand(unsigned int* goods, int* count) const;

	unsigned int add_mission(const MissionVendorProperties& properties, unsigned int client);
	void remove_mission(unsigned int id);
	int get_mission_count(unsigned int client) const;
	void send_mission_acceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client) const;

	unsigned int add_news(const NewsBroadcastProperties& properties, unsigned int client);
	void remove_news(unsigned int id);

	// A client comes in (it is told its start room and what is there) or
	// goes.
	void add_client(unsigned int client);
	void remove_client(unsigned int client);

	bool has_clients() const
	{
		return !clients.empty();
	}

	// Tells the clients there (and in the rooms) about the records that
	// changed.
	void update();

	BaseData* data;

private:
	unsigned int id;
	std::vector<BaseRoom> rooms;
	RecordList<MissionComputerRecord> missions;
	RecordList<NewsBroadcastRecord> news;
	ClientList clients;
};

//-----------------------------------------------------------------------------
// The database
//-----------------------------------------------------------------------------

class BaseDB
{
public:
	static BaseDB* get();

	// The bases of BaseDataList (StartupBases), freed (ShutdownBases); the
	// records that changed are sent once a frame (UpdateBases).
	void load();
	void shutdown();
	void update();

	// A base or room by id (null, reported, for an unknown one).
	BaseInfo* get_base(unsigned int base);
	BaseRoom* get_room(unsigned int room);

	// A player docks or undocks (the rooms' data is loaded / unloaded), comes
	// into a room or leaves it.
	void enter_base(unsigned int client, unsigned int base);
	void exit_base(unsigned int client, unsigned int base);
	void enter_location(unsigned int client, unsigned int room);
	void exit_location(unsigned int client, unsigned int room);

	// A client wants to be told about a base / room, or no longer.
	void base_info_request(unsigned int client, unsigned int base, bool enter);
	void location_info_request(unsigned int client, unsigned int room, bool enter);

	// The content's records (pub::GF): made in the room or base their
	// properties name, destroyed by id.
	unsigned int add_character(const CharacterProperties& properties, unsigned int client);
	void remove_character(unsigned int id);
	void set_character_behavior(unsigned int id, unsigned long behavior);
	unsigned int add_behavior(const ScriptBehavior& behavior, unsigned int client);
	void remove_behavior(unsigned int id);
	unsigned int add_mission(const MissionVendorProperties& properties, unsigned int client);
	void remove_mission(unsigned int id);
	int get_mission_count(unsigned int base, unsigned int client);
	void mission_acceptance(unsigned long mission, bool accepted, const FmtStr& text, unsigned int client);
	unsigned int add_news(const NewsBroadcastProperties& properties, unsigned int client);
	void remove_news(unsigned int id);
	unsigned int add_ambient(const AmbientScriptProperties& properties, unsigned int client);
	void remove_ambient(unsigned int id);

private:
	std::vector<BaseInfo> bases;
	std::map<unsigned int, BaseInfo*> baseMap;
	std::map<unsigned int, BaseRoom*> roomMap;

	// Where the content's records are, by record id.
	std::map<unsigned int, BaseRoom*> characterMap;
	std::map<unsigned int, BaseRoom*> behaviorMap;
	std::map<unsigned int, BaseInfo*> missionMap;
	std::map<unsigned int, BaseInfo*> newsMap;
	std::map<unsigned int, BaseRoom*> ambientMap;
};

#endif // BASEDB_H
