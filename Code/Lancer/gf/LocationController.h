#pragma once

#ifndef LANCER_GF_LOCATIONCONTROLLER_H
#define LANCER_GF_LOCATIONCONTROLLER_H

#include <list>
#include <map>

#include "gf/MirrorDatabase.h"

/*
 * gf/LocationController.h
 *
 * The bases and rooms of the client (gf/LocationController.cpp): an entry for
 * each base of BaseDataList and for each of its rooms (a location), with maps
 * from their ids, and the base and room the player is at. While the player is
 * at a base the client keeps what the server sends of it (missions, news) and
 * its market; while he is in a room, the room's characters, script behaviors
 * and ambient scripts and the room's RoomObject (gf/RoomControl). Both are made
 * on the first reference and freed on the last. The server's game-flow packets
 * (gf/GameflowHandlers) update the records.
 *
 * Location ids carry flag bits above the id: IsNullID (<Common/Common.h>)
 * tests whether there is one.
 */

class AmbientScriptProperties;
class BaseData;
class CharacterProperties;
class LocationMarket;
class MissionVendorProperties;
class NewsBroadcastProperties;
class RoomData;
class RoomObject;
class ScriptBehavior;
struct BaseCamera;
struct LocationBaseState;
struct LocationRoomState;

// A room of a base. The state is made when the room is entered.
struct LocationRoomEntry
{
	RoomData* data;
	LocationRoomState* state;			// the server's records of the room (nullptr: not entered)
	RoomObject* control;				// the room's 3D set
	int refs;
};

// A base. The state is made when the base is entered.
struct LocationBaseEntry
{
	BaseData* data;
	LocationBaseState* state;			// the server's records and the market (nullptr: not entered)
	int refs;
	std::list<LocationRoomEntry> rooms;
};

class LocationController
{
public:
	LocationController();
	~LocationController();

	// A base's data (gf/RoomControl; nullptr: unknown).
	BaseData* get_base_data(unsigned int base);

	// A room's data (the location's; nullptr: unknown).
	RoomData* get_room_data(unsigned int location);

	// The market of a base the player is at (nullptr: not at it).
	LocationMarket* get_market(unsigned int base);

	// The records of a base the player is at (nn/NN_NewsVendor,
	// nn/NN_MissionVendor, gf/NavBar; nullptr: not at it).
	MirrorDatabase<NewsBroadcastProperties>* get_news(unsigned int base);
	MirrorDatabase<MissionVendorProperties>* get_missions(unsigned int base);

	// The records of a room the player is in (nullptr: not in it).
	MirrorDatabase<CharacterProperties>* get_characters(unsigned int location);
	MirrorDatabase<ScriptBehavior>* get_script_behaviors(unsigned int location);
	MirrorDatabase<AmbientScriptProperties>* get_ambient_scripts(unsigned int location);

	// Whether the room's data is loaded.
	bool is_room_loaded(unsigned int location);

	// Common's MakeLocationID.
	unsigned int location_id(unsigned int base, const char* room);

	// Goes to the location after the delay (gf/RoomVendorButtons: the exit
	// doors); with play_sounds the room's music and ambience are started
	// first (play_room_sounds).
	void go_to_location_later(unsigned int location, float delay, bool play_sounds);

	// The room's music and ambience (a room entered again keeps playing what
	// does not loop), and the script sequences' sounds faded in.
	void play_room_sounds(unsigned int location);

	// No base, no room (supt/Support: a base entered).
	void reset();

	// Every room and base let go of, the entries freed, the NavBar closed
	// (Support_Shutdown and the destructor).
	void shutdown();

	// The entries of the bases and rooms of BaseDataList (Support_Startup).
	void startup();

	// Every frame: goes to the location go_to_location_later set when its
	// delay has passed.
	void update(float dt);

	// The room the player is in (nullptr: none).
	RoomObject* get_current_room();

	// A base entered without a location: the player goes to its start room
	// (the one the server set, else the base's own).
	void enter_base_at_start(unsigned int base);

	// The current base left, if any (Support_LeaveBase).
	void leave_current_base();

	// A base entered: the server told, the base's state made for its first
	// reference.
	void enter_base(unsigned int base);

	// The current base's data.
	BaseData* get_current_base_data();

	// The player goes to a location: the current room left (and the base,
	// when the location is another base's: the new one entered), the new room
	// entered.
	void go_to_location(unsigned int location);

	// The current room drawn.
	void draw_current_room();

	// The current base's name (a string resource id; nn/NN_ArrivalText).
	unsigned int get_base_name();

	// The server's game-flow packets (named after them).
	void set_start_room(unsigned int base, unsigned int room);
	void update_news_broadcast(const NewsBroadcastProperties& news);
	void destroy_news_broadcast(unsigned int base, unsigned int key);
	void complete_news_broadcast_list(unsigned int base);
	void update_mission_computer(const MissionVendorProperties& mission);
	void destroy_mission_computer(unsigned int base, unsigned int key);
	void complete_mission_computer_list(unsigned int base);
	void update_character(const CharacterProperties& character);
	void destroy_character(unsigned int location, unsigned int key);	// nothing: characters are never destroyed singly
	void complete_character_list(unsigned int location);
	void update_script_behavior(const ScriptBehavior& behavior);
	void destroy_script_behavior(unsigned int location, unsigned int key);
	void complete_script_behavior_list(unsigned int location);
	void update_ambient_script(const AmbientScriptProperties& script);
	void destroy_ambient_script(unsigned int location, unsigned int key);
	void complete_ambient_script_list(unsigned int location);

	// The base's object in the player's system (gf/NavBar).
	unsigned int get_base_object();

	// The entries (nullptr and an error report: none).
	LocationBaseEntry* find_base(unsigned int base);
	LocationRoomEntry* find_room(unsigned int location);

	// An entry's state (nullptr: no entry, or not entered).
	LocationBaseState* base_state(unsigned int base);
	LocationRoomState* room_state(unsigned int location);

	// One reference to the room less; the last frees its state.
	void unref_room(unsigned int location);

	// The base's state made (the server's records waited for, the market set
	// up, the base marked visited) and freed.
	void acquire_base(unsigned int base);
	void release_base(unsigned int base);

	// The room's state and RoomObject made (the server's records waited for)
	// and freed.
	void acquire_room(unsigned int location);
	void release_room(unsigned int location);

	// The entry of a location's base (nullptr: none) and its id (0: none).
	LocationBaseEntry* find_location_base(unsigned int location);
	unsigned int location_base_id(unsigned int location);

	// The base left: its room first, the server told.
	void leave_base(unsigned int base);

	// The current room left: the arrival text closed, the server told, the
	// inventory refreshed.
	void leave_room(unsigned int location);

	// A room / base let go of while still referenced (shutdown).
	void force_release_room(LocationRoomEntry& room);
	void force_release_base(unsigned int base);

	// The inventory window, if open, told the base's goods changed.
	void refresh_inventory();

	std::list<LocationBaseEntry> bases;
	std::map<unsigned int, LocationRoomEntry*> room_map;		// by location id
	std::map<unsigned int, LocationBaseEntry*> base_map;		// by base id
	unsigned int base;					// the current base (0: none; nn/NN_Repair)
	unsigned int room;					// the current room (gf/CharacterInfo)
	LocationBaseEntry* current_base;	// the current room's base
	LocationRoomEntry* current;			// the current room
	unsigned int pending_location;		// a location to go to (go_to_location_later)
	bool pending_sounds;				// its music and ambience started first
	float elapsed;
	float delay;
	unsigned int base_object;			// the base's object of the system (acquire_base)
	bool base_entered;					// a base was just entered: the room's sounds play even if they do not loop (supt/Support)
	bool changing_location;				// set while a base is entered or a location changes (nn/ reads it: no pause, no NeuroNet buttons)
	bool offline;						// nothing goes to the server, nothing is waited for (Interface/Intro's scenes)
};

// The controller: made when the program starts and never destroyed (see
// gf/LocationController.cpp).
extern LocationController& locationController;

// The room the player is in and its camera (nullptr: none).
RoomObject* LocationController_GetRoom();
BaseCamera* LocationController_GetCamera();

#endif // LANCER_GF_LOCATIONCONTROLLER_H
