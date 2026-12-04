#pragma once

#ifndef PLAYERCLASSES_H
#define PLAYERCLASSES_H

#include <stdio.h>

#include <list>
#include <map>
#include <string>
#include <utility>
#include <vector>

#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Server/FLNetTypes.h>
#include <x86math/3dMath.h>

#include "ContentInternal.h"

/*
 * PlayerClasses.h
 *
 * The players as the content sees them: MPlayer, the mission side of a
 * player (where he is, what he may dock with and fly through, his missions,
 * the base NPCs he met, what he knows, his statistics - the "mPlayer"
 * section of the save game), and PlayerShip, his ship as a directive NPC.
 * g_players and FindPlayer are in ContentInternal.h, FindPlayerByShip in
 * NpcClasses.h.
 */

// What the player achieved (the statistics of the "mPlayer" section).
class MPlayerStats
{
public:
	MPlayerStats() : total_cash_earned(0), total_time_played(0)
	{
	}

	void save(FILE* file);
	void read_value(INI_Reader& ini);

	// FP7 is not counted.
	void visit_system(unsigned int system);

	void visit_base(unsigned int base)
	{
		bases_visited.insert(base);
	}

	void visit_hole(unsigned int hole)
	{
		holes_visited.insert(hole);
	}

	std::map<unsigned int, int> ship_types_killed;	// "ship_type_killed": archetype, count
	std::map<unsigned char, int> rm_completed;		// the random missions by type: count
	std::map<unsigned char, int> rm_aborted;
	std::map<unsigned char, int> rm_failed;
	float total_cash_earned;
	float total_time_played;
	VectorSet<unsigned int> systems_visited;
	VectorSet<unsigned int> bases_visited;
	VectorSet<unsigned int> holes_visited;			// jump holes and gates, both ends
};

// How a mission ended for a player (MPlayer::end_mission; a VisitedNpc's
// state is MISSION_RUNNING while the mission the NPC gave runs).
enum MissionResult : int
{
	MISSION_RUNNING = 1,
	MISSION_SUCCEEDED = 2,
	MISSION_FAILED = 3,
	MISSION_ABORTED = 4,
};

// A base NPC the player met ("vnpc": base, npc, two counters). 'first' is the
// base, 'second' the NPC's nickname id.
struct VisitedNpc : public IdPair
{
	VisitedNpc(unsigned int base, unsigned int npc, int count = 666, int state = MISSION_RUNNING) : count(count), state(state)
	{
		first = base;
		second = npc;
	}

	int count;							// how often he met him
	int state;							// the state of the mission the NPC gave (1 while it runs)
};

// A trade lane exception ("tlr_exception"): the first and the last ring of
// the part of a lane the rule does not apply to.
typedef std::pair<unsigned int, unsigned int> TradeLaneException;

// A rumor or a knowledge the player has ("rumor": id, value).
typedef std::pair<unsigned int, unsigned int> PlayerKnowledge;

// A player. Release does not delete him.
class MPlayer : public RepInstance
{
public:
	MPlayer(const unsigned int& client);

	unsigned int get_client() const
	{
		return client;
	}

	// Whether the player is in space.
	bool has_ship() const
	{
		return ship != nullptr;
	}

	PlayerShip* get_ship() const
	{
		return ship;
	}

	unsigned int get_flags() const;
	void set_flags(unsigned int flags);
	void set_flags_timer(float time);
	// Deletes the old one.
	void set_ship(PlayerShip* ship);
	unsigned int get_system_id() const;
	SystemInfo* get_system() const;
	void set_system(unsigned int system);
	BaseInfo* get_base() const;
	unsigned int get_base_id() const;
	// The room.
	unsigned int get_location() const;
	virtual int Release();
	void set_base(unsigned int base);
	// Some states raise the rank.
	void set_mission_state(int state, bool advance);
	Vector get_position() const;
	void set_location(unsigned int location);
	void set_dock(bool can_dock, const std::vector<unsigned int>* exceptions);
	bool may_dock(unsigned int target) const;
	void set_trade_lanes(bool can_tl, const std::vector<TradeLaneException>* exceptions);
	// 1 or 2: the player may not fly from 'ring' to 'next'.
	int check_trade_lane(unsigned int ring, unsigned int next) const;
	void adjust_cash(int amount);
	void reward_group(int amount);
	// Cash and asset value.
	float get_worth();
	unsigned int get_group_size() const;
	std::wstring get_name() const;
	bool is_group_member(unsigned int client) const;
	void get_group_members(std::vector<unsigned int>& members) const;
	// The id of the ship, or 0.
	unsigned int get_ship_id() const;
	void save(FILE* file);
	void load(INI_Reader& ini);
	void load_mission(INI_Reader& ini);
	bool get_vnpc_state(unsigned int base, const ID_String& npc, int& state) const;
	// The controller of the player's mission.
	unsigned int get_mission() const;
	// The player's or a group member's.
	unsigned int get_group_mission() const;

	// 'flag' and 'save_strid' go to pub::Player::SetMsnID.
	void start_mission(unsigned int mission, unsigned int base, const ID_String* npc, bool flag, unsigned int save_strid);
	void end_mission(unsigned int mission, int result, bool group);
	void set_mission(const unsigned int& id, unsigned int owner, bool flag, unsigned int save_strid);
	int get_maneuver() const;
	void set_maneuver(int value);
	int get_maneuver_target() const;
	void set_maneuver_target(int value);
	int next_offer_id();
	int get_meeting_count(unsigned int base, unsigned int npc);
	void meet(unsigned int base, ID_String npc);
	// 0 if there is none.
	unsigned int get_known(unsigned int id) const;

	bool knows(unsigned int id) const
	{
		return get_known(id) != 0;
	}

	// The "know" offers.
	void learn(unsigned int knowledge);
	void add_ship_kill(unsigned int type);
	void add_time(float time);
	void add_rm_completed(unsigned char type);
	void add_rm_aborted(unsigned char type);
	void add_rm_failed(unsigned char type);
	int get_rm_completed(unsigned char type);
	int get_rm_aborted(unsigned char type);
	int get_rm_failed(unsigned char type);
	int get_bases_visited() const;
	int get_holes_visited() const;
	int get_systems_visited() const;
	int get_cash_earned() const;
	int get_time_played() const;
	int get_ship_kill_types() const;
	void get_ship_kills(ShipTypeKills* kills) const;
	// The rank and the money needed for the next one, from the worth.
	void update_rank();

	// The meeting with an NPC of a base, or vnpcs.end().
	std::vector<VisitedNpc>::iterator find_meeting(unsigned int base, unsigned int npc)
	{
		std::vector<VisitedNpc>::iterator it = vnpcs.begin();
		for (; it != vnpcs.end(); ++it)
		{
			if (it->first == base && it->second == npc)
			{
				break;
			}
		}
		return it;
	}

	unsigned int client;
	PlayerShip* ship;					// in space; null while docked
	unsigned int location;				// the room
	SystemInfo* system;
	BaseInfo* base;
	bool ship_destroyed;				// set when the player's ship is destroyed; not read
	bool can_dock;						// "can_dock"
	std::vector<unsigned int> dock_exceptions;	// "dock_exception"
	bool can_tl;						// "can_tl"
	std::vector<TradeLaneException> tl_exceptions;	// "tlr_exception"
	MPlayerStats stats;
	unsigned int flags;					// bit 2 is cleared when the timer runs out
	float flags_timer;					// -1: off
	unsigned int mission;				// the controller of the player's mission
	int story_state;					// g_story_state_names
	int next_offer;						// the number of the next mission offer (next_offer_id), from 1
	int maneuver;						// the player's last maneuver (CONTROLLER_MSG_MANEUVER, single player)
	int maneuver_target;				// the object of that maneuver; 0 once it is destroyed
	std::vector<VisitedNpc> vnpcs;		// "vnpc"
	std::vector<PlayerKnowledge> known;	// "rumor"
};

// A ship near the player's ship that is hostile to it.
struct PlayerThreat
{
	PlayerThreat(ObjDistance* npc, float time) : npc(npc), time(time), unseen(0.0f)
	{
	}

	ObjDistance* npc;
	float time;							// how long it has been near
	float unseen;						// the time since it was last seen in range (unseen ones are dropped)
};

// What the player's ship is built from.
struct PlayerShipInfo : public NpcDirectivesInfo
{
	PlayerShipInfo() : ship(0)
	{
	}

	unsigned int ship;					// the space object
};

// The player's ship as a directive NPC; its constructor submits the
// "PLAYER" state graph.
class PlayerShip : public NpcDirectives
{
public:
	PlayerShip(const PlayerShipInfo* info);

	void set_target(const unsigned int& target);
	void update(float time);
	double get_peace_time() const;
	void reset_threats();
	int get_threat_count() const;

	unsigned int target;
	double peace_time;					// the game time the last threat went away (-1)
	std::list<PlayerThreat> near_threats;	// the hostile ships near it (update; not NpcDirectives::threats)
	int threat_count;					// the threats seen since the last peace
};

#endif // PLAYERCLASSES_H
