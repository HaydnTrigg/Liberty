#pragma once

#ifndef MISSIONBASES_H
#define MISSIONBASES_H

#include <list>
#include <map>
#include <vector>

#include <Common/CommReferrable.h>
#include <Common/Costume.h>
#include <Common/FmtStr.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <Common/weighted_vector.h>

#include "ContentInternal.h"

/*
 * MissionBases.h
 *
 * The mission bases (MBases.cpp, missions\mBases.ini): per base its factions
 * with the missions they offer, the NPCs of its GF_NPC sections (each with the
 * missions, bribes, knowledge and rumors it can offer), the rooms of its mRoom
 * sections (the fixtures NPCs stand at) and, per room, the characters that
 * stand in it - pub::GF characters with a script behaviour and an offer for
 * the player. Scenes are scripts that put characters into the rooms; each
 * running scene has an id (BaseInfo::scenes).
 *
 * The bar population (BasePop.cpp), the players in the bases
 * (BaseSupport.cpp), the mission vendor (VendorMissions.cpp, LootProps.cpp),
 * the character scripts (GenericScripts.cpp, CharacterScripts.cpp,
 * MissionScripts.cpp) and the missions read them.
 */

class MPlayer;
struct Character;
struct MissionVendorOfferDescription;

// Whether the NPCs of the bases offer missions in a multiplayer / single
// player game (both true).
extern bool g_mission_offers_mp;
extern bool g_mission_offers_sp;

// After a bribe the mission vendor of the player's base offers anew: his
// offers are cleared and made again.
void NotifyBribe(MPlayer* player);

// ---- The records of a base NPC ------------------------------------------

// "misn": a mission type an NPC offers, with the range of its difficulty
// (0 .. 100).
struct NpcMission
{
	void set_type(const char* name)
	{
		type = name;
	}

	float min_difficulty;
	float max_difficulty;
	TString<24> type;
};

struct Offer;

// A base NPC: a GF_NPC section of missions\mBases.ini (the value of
// BaseInfo::npcs).
struct NpcRecord : public NpcCharacter
{
	// What the NPC offers the player now: a mission, a bribe, knowledge or a
	// rumor, picked at random among those available to him.
	void make_offer(Offer& offer, MPlayer* player);

	std::vector<NpcMission> missions;		// "misn"
	std::vector<BribeRecord> bribes;		// "bribe"
	std::vector<KnowRecord> knows;			// "know"
	std::vector<RumorRecord> rumors;		// "rumor", "rumor_type2"
	std::vector<unsigned int> rooms;		// "room": the rooms it may stand in
};

// Reads a GF_NPC section of the base into 'npc'; its nickname into
// 'nickname'.
bool ReadNpc(ID_String& nickname, NpcRecord& npc, INI_Reader& ini, unsigned int base);

// ---- Missions offered ---------------------------------------------------

// What a mission creator is asked for: the player, the base and the faction
// that offer the mission, and its difficulty.
struct MissionParams
{
	unsigned int client;
	unsigned int base;
	unsigned int faction;
	float difficulty;
};

// The creator of the missions of a type (DestroyMission.cpp's
// DestroyMissionCreator; CreateMissionCreator makes one).
class IMissionCreator : public RefCounted
{
public:
	// Makes the mission's controller parameters for a player: 0 made, 1 or 3
	// not possible, anything else: try another difficulty.
	virtual int create(const MissionParams& params, const pub::Controller::CreateParms*& parms) = 0;

	// Reads the parameters of a mission of a saved game.
	virtual bool load(INI_Reader& ini, const pub::Controller::CreateParms*& parms, unsigned int player) = 0;

	// Releases what create / load made.
	virtual void destroy_parms(const pub::Controller::CreateParms* parms) = 0;

	// What the mission vendor shows of the mission.
	virtual void describe(const pub::Controller::CreateParms* parms, MissionVendorOfferDescription& description) = 0;

	// Whether the player may take the mission; false with the reason in
	// 'text'.
	virtual bool accept(const pub::Controller::CreateParms* parms, FmtStr& text, int& reason) = 0;
};

// A mission made for an offer: its creator, the parameters it made and the
// class name of the mission's controller.
struct MissionCreateInfo
{
	MissionCreateInfo() : mission(nullptr), parms(nullptr)
	{
	}

	// Hands the parameters back to the creator and releases it.
	void release()
	{
		if (mission != nullptr)
		{
			mission->destroy_parms(parms);
			mission->Release();
			mission = nullptr;
		}
	}

	IMissionCreator* mission;
	const pub::Controller::CreateParms* parms;
	TString<24> name;
};

// An offer of type MISSION.
class MissionOffer : public MissionCreateInfo, public RefCounted
{
public:
	MissionOffer(const MissionCreateInfo& info);
	virtual ~MissionOffer();
};

// An offer of type BRIBE: a reputation change towards a faction for money.
class BribeOffer : public RefCounted
{
public:
	unsigned int cost;
	unsigned int faction;
	unsigned int faction_names[3];
	float reputation;
	int text;								// the ids of the offer's text (BribeRecord::text)
};

// What a character offers the player: a counted object (a bribe, a mission)
// or a record of the NPC (a rumor, knowledge).
struct Offer
{
	enum Type
	{
		NONE = 0,
		BRIBE = 1,							// bribe
		MISSION = 2,						// mission
		RUMOR = 3,							// rumor (the NPC's record)
		KNOWLEDGE = 4,						// know (the NPC's record)
	};

	Offer() : type(NONE), object(nullptr)
	{
	}

	~Offer()
	{
		clear();
	}

	// Releases a counted offer; NONE afterwards.
	void clear();

	// Takes the other's offer (a reference more to a counted one).
	Offer& operator=(const Offer& other);

	unsigned int get_rumor_text() const;
	bool accept(MPlayer* player, const Character* character);

	int type;
	union
	{
		RefCounted* object;
		BribeOffer* bribe;
		MissionOffer* mission;
		const RumorRecord* rumor;
		const KnowRecord* know;
	};
};

// ---- Characters ---------------------------------------------------------

// What a character is made of.
struct CharacterInfo
{
	CharacterInfo();

	unsigned int client;
	unsigned int affiliation;
	int individual_name;
	Costume costume;
	unsigned int voice;
	unsigned int location;					// the room
	int placement;							// -1: none
	TString<32> fixture;					// the fixture's type
	TString<64> posture;					// empty: the placement's posture
	ID_String nickname;
};

// A character standing in a room (the elements of RoomInfo::characters).
// Character::count counts the live ones.
struct Character
{
	Character() : refs(1), behavior(static_cast<unsigned long>(-1)), handle(0), location(0), affiliation(-1),
		placement(-1), client(0), gender(-1), voice(0), talk_count(0)
	{
		++count;
	}

	Character(const Character& other)
	{
		*this = other;
		++count;
	}

	~Character();

	Character& operator=(const Character& other) = default;

	void set_behavior(unsigned long new_behavior);
	void create(const CharacterInfo& info);
	void add_talk();
	void set_offer(const Offer& new_offer);

	static int count;

	int refs;
	unsigned long behavior;					// -1: none
	int unknown08;
	unsigned int handle;					// pub::GF::CharacterCreate
	unsigned int location;
	int affiliation;
	int placement;
	TString<32> fixture;
	unsigned long client;
	int gender;
	unsigned int voice;
	ID_String nickname;
	int talk_count;							// how often players have talked to the character (add_talk)
	Offer offer;
};

// A scene that runs (the elements of BaseInfo::running_scenes).
struct Scene
{
	// Ends the scene: its characters leave, except those of 'keep'.
	void end(const std::vector<SceneActor>* keep);

	BaseInfo* base;
	int id;
	unsigned int client;
	unsigned int location;
	std::vector<int> users;
	std::vector<std::list<Character>::iterator> characters;
};

// ---- Rooms --------------------------------------------------------------

// A fixture of a room ("fixture" of mRoom).
class Fixture : public RefCounted
{
public:
	NpcRecord* npc;							// the value of BaseInfo::npcs
	int placement;
	TString<64> name;
	TString<32> type;						// "trader", "shipdealer", "equipment" ...
};

// An mRoom section (the elements of BaseInfo::mrooms).
struct MRoom
{
	MRoom() : room(0), density(0)
	{
	}

	unsigned int room;						// nickname
	int density;							// character_density
	RefList fixtures;
};

// A user of a room (RoomInfo::users).
struct RoomUser
{
	unsigned int client;
	unsigned int user;
	int count;
};

// A room with characters in it (the value of BaseInfo::rooms).
struct RoomInfo
{
	bool has_user(unsigned int client, unsigned int user);
	bool has_character(unsigned int client, int placement) const;
	void add_user(unsigned int client, unsigned int user);
	void remove_user(unsigned int client, unsigned int user);
	bool find_character(const TString<32>& fixture, unsigned int client, std::list<Character>::iterator& character);
	int count_characters(unsigned int client) const;

	std::list<RoomUser> users;
	std::list<Character> characters;
	std::list<std::list<Character>::iterator> client_characters;
};

// ---- The base -----------------------------------------------------------

// A BaseFaction section of an MBase section: the faction, the GF_NPCs that
// belong to it and the missions it offers, each with its weight.
struct BaseFaction
{
	BaseFaction() : faction(static_cast<unsigned int>(-1))
	{
	}

	unsigned int faction;
	VectorSet<unsigned int> npcs;			// "npc": nicknames of the base's GF_NPCs
	weighted_vector<NpcMission> missions;	// "mission_type"
};

// The range of a base's mission offers ([MVendor] num_offers = min, max).
struct OfferCount
{
	OfferCount() : min_offers(0), max_offers(0)
	{
	}

	int min_offers;
	int max_offers;
};

// A mission base: the value of MBases.cpp's map of the bases (FindBaseInfo).
struct BaseInfo : public CommReferrable
{
	BaseInfo(const unsigned int& base);

	SystemInfo* get_system() const;
	std::list<Character>::iterator add_character(const CharacterInfo& info);
	void release_character(int, std::list<Character>::iterator character, const std::vector<SceneActor>* keep);
	bool find_character(std::list<Character>::iterator& character, RoomInfo*& room, unsigned int handle);
	int start_scene(const SceneInfo& scene, unsigned int client, unsigned int user);
	void end_scene(int id, const std::vector<SceneActor>* keep);
	// The goods (good, count) of the base's market for sale / in demand.
	void get_commodities_for_sale(std::vector<std::pair<unsigned int, unsigned int>>& goods) const;
	void get_commodities_in_demand(std::vector<std::pair<unsigned int, unsigned int>>& goods) const;
	void add_client(unsigned int client);
	void remove_client(unsigned int client);
	void load(INI_Reader* ini);
	void unload();
	void read_mbase(INI_Reader& ini);
	BaseFaction* find_faction(unsigned int faction);
	// The room of a location; null if no character stands in it.
	RoomInfo* find_room(const unsigned int& location);
	int get_room_density(unsigned int room) const;
	unsigned int find_dock_object(Vector& position) const;

	// The MVendor section.
	void read_vendor(INI_Reader& ini)
	{
		while (ini.read_value())
		{
			if (ini.is_value("num_offers"))
			{
				offers.min_offers = ini.get_value_int(0);
				offers.max_offers = ini.get_value_int(1);
			}
		}
	}

	std::map<unsigned int, RoomInfo>::iterator find_room_entry(unsigned int location)
	{
		return rooms.find(location);
	}

	// Puts a character into the room of a location.
	std::list<Character>::iterator place_character(const Character& character, unsigned int location)
	{
		RoomInfo& room = rooms[location];
		room.characters.push_front(character);
		return room.characters.begin();
	}

	// The [DynBaseInfo] section of a saved game: nothing is read.
	void load_dyn(INI_Reader& ini)
	{
	}

	static std::map<int, BaseInfo*> scenes;	// the running scenes by id
	static int next_scene_id;				// starts at 1

	unsigned int base;
	int difficulty;							// "diff", 10
	int users;								// load / unload
	unsigned int local_faction;				// -1
	weighted_vector<BaseFaction> factions;
	OfferCount offers;
	std::map<unsigned int, RoomInfo> rooms;
	std::map<unsigned int, NpcRecord> npcs;
	std::list<Scene> running_scenes;
	std::vector<MRoom> mrooms;
};

// Creates the random mission of a "misn" offer into 'info'.
bool CreateNpcMission(const NpcMission& mission, MPlayer* player, unsigned int base, unsigned int faction,
	MissionCreateInfo& info);

#endif // MISSIONBASES_H
