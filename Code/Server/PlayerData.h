#pragma once

#ifndef PLAYERDATA_H
#define PLAYERDATA_H

#include <windows.h>

#include <list>
#include <map>
#include <string>
#include <vector>

#include <x86math/3dMath.h>

#include <Common/CHARACTER_ID.h>
#include <Common/CacheString.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Costume.h>
#include <Common/EquipDescList.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/Reputation.h>
#include <Common/SubObjectID.h>
#include <Common/TString.h>

#include "FLNetTypes.h"

/*
 * PlayerData.h
 *
 * One slot of the player database (PlayerDB): a client that is logged in,
 * its account, the characters of the account and the active character -
 * ship, equipment, cargo, money, reputation, position, missions, trade -
 * and the multiplayer server's checks against cheating (the worth the
 * player is entitled to, the equipment the ship had when it landed).
 *
 * Not exported: Server.dll's own.
 */

class CAccount;
class CPlayerGroup;
class CPlayerTradeOffer;
class INI_Reader;

// What the account's character list keeps of one character file.
struct CharacterData
{
	CharacterData();
	~CharacterData();

	char fileName[512];						// the character file ("xx-xxxxxxxx.fl")
	std::wstring name;
	std::wstring description;
	unsigned int descripStrID;
	FILETIME timeStamp;
	unsigned int shipArchetype;
	int money;
	int numKills;
	int numMissionSuccesses;
	int numMissionFailures;
	float hullStatus;
	EquipDescList equipment;
	CollisionGroupList collisionGroups;
	float baseHullStatus;
	EquipDescList baseEquipment;
	CollisionGroupList baseCollisionGroups;
	unsigned int base;
	unsigned int lastBase;
	unsigned int room;
	unsigned int system;
	Vector position;
	Matrix orientation;
	ID_String startingRing;
	int rank;
	std::vector<Reputation::Relation> relations;
	unsigned int affiliation;				// -1: none
	Costume commCostume;
	TString<32> voice;
	Costume baseCostume;
	SubObjectID::EquipIdMaker equipIdMaker;
	std::string weaponGroups;
	std::list<FmtStr> missionLog;
	int interfaceState;
	std::map<unsigned int, char> visits;
};

struct PlayerData
{
	PlayerData();

	~PlayerData()
	{
		clear();
	}

	// A character is active (a single player game always has one).
	bool has_character() const;

	// Ends the trades, frees the reputation and empties the slot.
	void clear();

	// The account's characters: read at login, listed for the client.
	unsigned char load(const char* account_path, const SLoginInfo& info, unsigned int client);
	bool read_character(const char* path, CharacterData& data);
	bool load_character(const char* dir, const char* file);
	// The list marks as in use, and select_character refuses, a character
	// another client of the account plays.
	void get_character_list(FLPACKET_CHARACTERINFO& info);
	bool played_by_other_client(const CHARACTER_ID& id) const;
	bool select_character(const CHARACTER_ID& id, unsigned int client);
	void deselect_character(unsigned int client);
	bool destroy_character(const CHARACTER_ID& id, unsigned int client);
	bool create_character(const SCreateCharacterInfo& info);
	void reload_character(const char* file);
	void reload_ship_data();

	// Save games: the active character's file (multiplayer) or the auto
	// save; a save game of its own (a string resource names it).
	bool save();
	unsigned char save(unsigned int strid);
	bool save_game(const CHARACTER_ID& name, const unsigned short* description, unsigned int strid);
	bool write_save(const char* file, const unsigned short* description, unsigned int strid);
	FmtStr read_fmtstr(INI_Reader& ini, int& index, int depth = 0);
	void write_fmtstr(std::string& line, const FmtStr& text);
	void set_skip_autosave();

	unsigned int get_client_id() const
	{
		return client;
	}

	int get_reputation() const
	{
		return reputation;
	}

	Costume get_costume()
	{
		return baseCostume;
	}

	// Scales the damage the player's ship takes.
	float get_damage_scale() const
	{
		return damageScale;
	}

	void set_difficulty_scale(float scale);

	// The ship, its equipment and cargo (the set_ functions tell the client).
	unsigned int get_ship_archetype();
	void set_ship_archetype(unsigned int arch_id);
	float get_relative_health();
	void set_hull_status(float status, bool notify);
	const Vector& get_position();
	const Matrix& get_orientation();
	EquipDescList& get_equip_desc_list();
	void set_equipment(const EquipDescList& list);
	CollisionGroupList& get_collision_groups();
	void set_collision_groups(const CollisionGroupList& groups);
	void set_group_health(unsigned short id, float health);
	unsigned short add_item(unsigned int arch_id, const CacheString& hardpoint, int count, float status, bool equipped,
		bool mission, bool notify);
	void modify_item(unsigned short id, const CacheString& hardpoint, int count, float status, bool equipped, bool notify);
	void remove_item(unsigned short id, int count, bool notify);
	unsigned short add_cargo(unsigned int arch_id, int count, float status, bool mission, bool notify);
	void remove_cargo(unsigned int good, int count, float health, bool notify);
	void prepare_launch();

	// Money and rank. 'earned' money also adds to the worth the player is
	// entitled to.
	int get_money();
	void set_money(int amount);
	void adjust_cash(int amount, bool earned);
	int get_rank();
	const unsigned short* get_character_name();

	// The multiplayer server's checks against cheating.
	void send_null_packet();
	bool check_position(const Vector& position, double timestamp);
	void update_worth();
	int get_asset_value();
	bool is_overloaded();
	void store_landing_equipment();
	bool not_sold_on_base();
	bool equipment_exceeds_class();
	void report_cheat(int reason);

	// The places the player visited.
	void add_visit(unsigned int id, unsigned char flags);
	void set_visit(unsigned int id, unsigned char flags);
	bool visit_allowed(unsigned int id, unsigned char flags);
	void flush_visits();
	void send_visits(unsigned int to);

	// What the client keeps on the server for the player.
	void set_weapon_groups(const char* groups);
	void set_mission_log(const MissionLogData& log);
	void send_mission_log(unsigned int to);

	// Trade between players.
	void request_trade(unsigned int other);
	void stop_trade_request(bool remove);
	void terminate_trade();

	unsigned short accountName[40];			// the account logged in
	std::map<CHARACTER_ID, CharacterData> characters;
	CHARACTER_ID charFile;					// the active character ("": none selected)
	unsigned int shipArchetype;
	float relativeHealth;
	CollisionGroupList collisionGroups;
	EquipDescList equipDescList;			// equipment and cargo
	int rank;
	int moneyNeededToNextRank;
	Costume commCostume;
	TString<32> voice;
	Costume baseCostume;
	int reputation;							// the vibe (-1: none)
	int money;
	int worth;								// the asset value the player is entitled to
	unsigned int shipArchetypeWhenLanding;
	EquipDescList shadowEquipDescList;		// the equipment when it landed
	int numKills;
	int numMissionSuccesses;
	int numMissionFailures;
	bool skipAutosave;
	unsigned int saveCount;					// the saves that failed since the last character list
	unsigned int client;					// the client id; 0: the slot is free
	bool cheatLatch;						// a cheat was reported: no more saves
	Vector position;
	Matrix orientation;
	std::string weaponGroups;
	std::list<FmtStr> missionLog;
	int interfaceState;
	std::map<unsigned int, char> visits;
	std::vector<VisitEntry> newVisits;		// noted since the last flush_visits
	float damageScale;						// 1
	SubObjectID::EquipIdMaker equipIdMaker;
	CPlayerTradeOffer* tradeOffer;
	unsigned int tradePartner;				// the client we asked for or are in a trade with
	std::list<unsigned int> tradeRequests;	// the clients that asked us for a trade
	unsigned int system;
	unsigned int ship;
	unsigned int createdShip;				// the ship RequestCreateShip handed out
	unsigned int base;
	unsigned int unknown3F0;				// the last base (the character file's "last_base")
	unsigned int enteredBase;				// the base BaseEnter accepted
	unsigned int location;
	unsigned int unknown3FC;
	CAccount* account;
	CPlayerGroup* group;
	unsigned int missionID;					// the mission of the player's group
	unsigned int missionSetBy;				// the client that set it
	unsigned int unknown410;
	ID_String unknown414;					// the starting ring ("starting_ring"; "NO WHERE" after clear)
};

#endif // PLAYERDATA_H
