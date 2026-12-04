#pragma once

#ifndef CONTENTCLASSES_H
#define CONTENTCLASSES_H

#include <stdio.h>

#include <list>
#include <vector>

#include <Common/EquipDesc.h>
#include <x86math/3dMath.h>

#include "MissionClasses.h"

/*
 * ContentClasses.h
 *
 * The content objects CreateInstance makes by name (each class's NAME is the
 * name it answers to), except the two of the bases (BaseClasses.h):
 *
 *	GameSupport		every game: the players' mission records, the game time,
 *					the save game data of the bases and systems, the paths
 *	SpaceSupport	the objects in space: comm lines, docking, trade lanes,
 *					loot, attitudes, the NPC ships' behaviours
 *	SpacePop		the random population of space around the players
 *	StoryLauncher	the NPCs of the story; creates Story for the player
 *	Story			the single player story: starts the story missions
 *	Mission01a .. Mission13, GenericMission	the story missions
 *	DestroyMission	the random destroy missions of the mission board
 */

class GcsHandlerList;
struct DamageMessage;
struct DestroyMissionInfo;
struct DockReservation;
struct EquipDescVector;
struct EquipLootMessage;
struct SpawnObstacle;

// The content object every game has: the players' mission records, the game
// time, the save game data of the bases and systems, the best path requests.
class GameSupport : public IDLL
{
public:
	GameSupport(unsigned int id);
	virtual ~GameSupport();

	static const char NAME[];

	void handle_message(int message, const void* data) override;

private:
	// A player's saved game (CONTROLLER_MSG_CHARACTER_LOADED).
	void load_player(const CharacterLoadedMessage* message);

	unsigned int controller;				// its controller id (the heartbeat's)
};

// The objects in space.
class SpaceSupport : public IDLL
{
public:
	SpaceSupport(unsigned int id);

	static const char NAME[];

	void handle_message(int message, const void* data) override;

	// A ship's request for a trade lane ring (CONTROLLER_MSG_LANE_REQUEST / _LANE_CANCEL).
	void request_lane(LaneRequestMessage* request);
	void deactivate_lane(LaneRequestMessage* request);

	// A hit (CONTROLLER_MSG_DAMAGE) and the reputation change of the kill of an NPC
	// object ('killer': the ship that killed it).
	void on_damage(const DamageMessage* info);
	void on_kill(const ObjDistance* npc, const unsigned int& killer);

	// The attitudes of the solars of the player's system towards the player
	// (CONTROLLER_MSG_PLAYER_LAUNCHED in multiplayer).
	void update_solar_attitudes(const ControllerArgs* args);

	// Message 18: a ship asks to dock.
	int request_dock(DockRequestMessage* request);

	// The settings of the comm lines.
	void init_gcs();

	// The loot of a destroyed ship (Server.dll's list of it, changed in
	// place): the items merged by archetype, their numbers set by the worth of
	// the players near it; with 'phantom' the phantom loot of its rank.
	void make_loot(SystemInfo* system, unsigned int ship, EquipDescVector& loot, bool phantom);

	// The new leader of a wing whose leader died.
	NpcShip* pick_leader(std::list<NpcDirectives*>& wing);
	bool replace_leader(SystemInfo* system, NpcShip* leader);

	// CONTROLLER_MSG_EQUIPMENT_LOOT: the number of the item a player's shot
	// knocked off a ship (none for anyone else's).
	void player_loot(EquipLootMessage* message);

	// The handlers of the comm lines, the dock requests and the requests
	// waiting for a free dock, the NPC ships whose behaviour hears the
	// messages (AddGuidedShip / RemoveGuidedShip).
	static GcsHandlerList gcs_handlers;
	static std::list<DockReservation> dock_requests;
	static std::list<DockReservation> dock_queue;
	static std::list<NpcShip*> behavior_ships;
};

// The attitudes of the objects near the players (the interval is not used).
void UpdateRepAttitudes(float interval);

// A random destroy mission: one encounter state machine per encounter of the
// info, started one after the other. pending_machines holds the ids of those
// not started yet, starting_machines those started and not reported back,
// running_machines those that reported (removed when they end).
class DestroyMission : public RandomMission
{
public:
	// 'parms' is the mission board's DestroyMissionInfo.
	DestroyMission(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~DestroyMission();

	static const char NAME[];

	// The mission's system.
	int get_mission_system() override;

	// The info's jump_pref.
	int get_jump_pref() override;

	bool fail_on_ship_lost() override
	{
		return false;
	}

	void end_mission() override;
	void succeed() override;

	// The mission failed.
	void mission_failed(int reason) override;
	void player_failed(unsigned int player, int reason) override;

	// The text of a failure reason.
	virtual unsigned int get_failure_text(int reason);

	bool handle_event(const SMEventData* event, const int& state) override;

	void start_encounters();
	void start_next_encounter();
	void end_encounter(unsigned int id);

	RefPtr<DestroyMissionInfo> info;
	SystemInfo* system;						// the info's system
	ObjectiveListEx objectives;
	bool unknown25C;
	VectorSet<unsigned int> pending_machines;	// the encounter machines not started yet
	VectorSet<unsigned int> starting_machines;	// the encounter machines started and not reported back yet
	VectorSet<unsigned int> running_machines;	// the encounter machines that reported they started (removed when they end; the destructor removes the rest)
};

// The random population of space: on the frame message it fills the zones
// around every player's ship with the zones' encounters, on the trade lane /
// launch / system messages the zones at the player.
class SpacePop : public IDLL
{
public:
	SpacePop(const unsigned int& id);

	static const char NAME[];

	void handle_message(int message, const void* data) override;

	// The population around a position / a trade lane ring / every player's
	// ship.
	void populate_at(SystemInfo* system, PlayerShip* ship, const Vector& position);
	void populate_lane(SystemInfo* system, TradeLane* lane, const int& index, PlayerShip* ship);
	void populate();
	void populate_moving(SystemInfo* system, PlayerShip* ship, const Transform& place, const Vector& velocity,
		const std::vector<SystemZone*>& zones, const std::vector<SystemZone*>& fields,
		const std::vector<SystemZone*>& others);
	void populate_zones(SystemInfo* system, PlayerShip* ship, const Transform& place,
		const std::vector<SystemZone*>& zones, const std::vector<SystemZone*>& fields);

	unsigned int unknown04;
};

// Loads missions\specific_npc.ini into the NPC map and, on CONTROLLER_MSG_LOGIN,
// creates the Story controller for the player.
class StoryLauncher : public IDLL
{
public:
	StoryLauncher(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~StoryLauncher();

	static const char NAME[];

	void handle_message(int message, const void* data) override;

	unsigned int id;						// its controller
};

// The single player story: starts the story missions (Mission_01b ..
// Mission_13, GenericMission; nothing here starts Mission_01a) as controllers
// of their own, moves the story state on when they report, keeps the worth
// the player needs for the next mission (pub::Player::SetMoneyNeededToNextRank)
// and saves / loads [StoryInfo].
class Story : public IDLL, public MissionOwner
{
public:
	Story(const unsigned int& id, const pub::Controller::CreateParms* parms);
	virtual ~Story();

	static const char NAME[];

	void handle_message(int message, const void* data) override;
	void mission_event(int event, int state, unsigned int mission) override;

	void check_next_mission();
	void save(FILE* file);
	void load(INI_Reader& ini);
	void start_mission(int state, const char* name);
	void end_mission(unsigned int mission, int state);
	void set_state(int state, bool advance);
	void set_ship_bought();

	unsigned int id;						// its controller (the heartbeat's)
	unsigned int client;					// the player
	int state;								// the story state (0 .. 42)
	float next_worth;						// the worth the next mission waits for (-1: none)
	bool ship_bought;
	char mission[32];						// the running mission ("No_Mission": none)
};

// ---- The story missions ---------------------------------------------------

// The first mission: whether the player has docked at Li01_01_Base
// (docked, saved / loaded as [Mission01aSave]).
class Mission01a : public MissionBase
{
public:
	Mission01a(unsigned int id, const pub::Controller::CreateParms* parms);

	static const char NAME[];

	void on_message(int message, const void* data) override;

	bool docked;							// the player has docked at Li01_01_Base
	int unknown330;							// not set
	int unknown334;							// -1
	int unknown3B8;							// -1
	bool unknown43C;
	bool unknown43D;
};

class Mission01b : public MissionBase
{
public:
	Mission01b(unsigned int id, const pub::Controller::CreateParms* parms);

	static const char NAME[];

	void on_message(int message, const void* data) override;

	// [Mission01bSave].
	void load(INI_Reader& ini);

	bool started;							// the mission is the player's (his first base enter, or a save game)
};

class Mission13 : public MissionBase
{
public:
	Mission13(unsigned int id, const pub::Controller::CreateParms* parms);

	static const char NAME[];

	void succeed() override;
};

// The story missions with no members of their own.
#define STORY_MISSION(cls)															\
	class cls : public MissionBase													\
	{																				\
	public:																			\
		cls(unsigned int id, const pub::Controller::CreateParms* parms);			\
																					\
		static const char NAME[];													\
	};

STORY_MISSION(Mission02)
STORY_MISSION(Mission03)
STORY_MISSION(Mission04)
STORY_MISSION(Mission05)
STORY_MISSION(Mission06)
STORY_MISSION(Mission07)
STORY_MISSION(Mission08)
STORY_MISSION(Mission09)
STORY_MISSION(Mission10)
STORY_MISSION(Mission11)
STORY_MISSION(Mission12)

// The mission of the file it is given (GenericMissionCreateParms).
STORY_MISSION(GenericMission)

#undef STORY_MISSION

#endif // CONTENTCLASSES_H
