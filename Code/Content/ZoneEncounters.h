#pragma once

#ifndef ZONEENCOUNTERS_H
#define ZONEENCOUNTERS_H

#include <list>
#include <utility>
#include <vector>

#include <Common/ID_String.h>
#include <Common/weighted_vector.h>
#include <x86math/3dMath.h>

#include "ContentBase.h"

class INI_Reader;
struct EncounterDensity;
struct MetaBehaviorRoute;
struct NpcShipArch;
struct SpawnLocation;

/*
 * ZoneEncounters.h
 *
 * The encounters of the zones (EncounterFormation.cpp): an encounter file -
 * its [EncounterFormation] sections and the [Creation] permutations of them -
 * read for an [EncounterParameters] section of a system file. A zone's
 * population (ZonePopulation, NpcClasses.h) holds a copy of an encounter for
 * each of its "encounter" values, updates it and spawns its formations at a
 * SpawnLocation (SpaceClasses.h). Needs no NPC class complete, so
 * NpcClasses.h can include it.
 */

// A "ship_by_class" / "ship_by_npc_arch" line of a formation.
struct FormationShip
{
	FormationShip() : arch(nullptr), lowest(1), highest(1), difficulty(0)
	{
	}

	VectorSet<unsigned int> classes;			// "ship_by_class" (set_difficulty adds the "diff<n>" class)
	ID_String npc_ship_arch;					// "ship_by_npc_arch"
	const NpcShipArch* arch;					// the [NPCShipArch] picked for the spawn
	ID_String pilot;							// "pilot_job"
	int lowest;									// how many: from ...
	int highest;								// ... to
	VectorSet<unsigned int> make_class;			// "make_class": the classes the ships become members of
	int difficulty;								// the fourth value of "ship_by_class": added to the encounter's
};

// An [EncounterFormation] section.
struct EncounterFormation
{
	EncounterFormation(INI_Reader& ini);

	void read_feeling(INI_Reader& ini);
	bool read(INI_Reader& ini);
	void read_arrival(INI_Reader& ini);

	int feeling_type;							// 1: "feeling_to_formation" (the faction follows the feeling to formation 'target''s)
	int reroll;									// "group_reroll_frequency": 0 once, 1 synch, 2 every
	int feeling;								// the feelings allowed: 1 friendly, 4 hostile, 8 the same, 7 any
	int unknown0C;								// -1
	int target;									// -1; the second value of "feeling_to_formation"
	weighted_vector<unsigned int> factions;		// the factions that can make it, with the encounter's weights
	unsigned int faction;						// the faction picked (-1: none)
	std::vector<FormationShip> ships;
	ID_String formation;						// "formation"
	ID_String formation_by_class;				// "formation_by_class": the faction's formation of a class
	int behavior;								// "behavior" (GetMetaBehaviorType)
	std::vector<bool> arrival;					// "arrival": 9 flags by method (1 tradelane, 3 docking ring, 4 jump
												// gate, 5 station, 6 capital, 7 cruise, 8 buzz)
	double creation_distance;					// "zone_creation_distance" (1500)
	std::vector<unsigned int> spawned;			// the ships of the formation in space
	int times_to_create;						// "times_to_create" (-1: "infinite")
	bool allow_simultaneous;					// "allow_simultaneous_creation" (true)
	int created;								// how often since the last reroll
	int longevity;								// "longevity" (24)
};

// A formation of a "permutation" (not initialised: the reader fills every
// member).
struct EncounterFormationRef
{
	int formation;								// the index in Encounter::formations
	bool forced;								// followed by '*': spawned only when the spawn is forced
};

// A "permutation" of a [Creation] section: the formations.
typedef std::vector<EncounterFormationRef> EncounterPermutation;

class Encounter
{
public:
	Encounter();
	Encounter(INI_Reader& ini, const ID_String& nickname, const unsigned int& system);

	// The first call only.
	void set_difficulty(int level);

	bool read(INI_Reader& ini);
	void read_creation(INI_Reader& ini);
	bool update_factions(EncounterFormation& formation);
	bool pick_faction(EncounterFormation& formation);
	void make_ships(EncounterFormation& formation, std::list<NpcShipInfo>& ships, SystemZone* zone, unsigned int controller);
	void create_ships(SpawnLocation& spawn, MetaBehaviorRoute& placement, EncounterFormation& formation,
		std::list<NpcShipInfo>& ships);
	bool update(float time);
	int spawn(SpawnLocation& spawn, bool& forced, const std::list<EncounterDensity>& density);
	bool check_density(const Transform& position, const std::list<EncounterDensity>& density, EncounterFormation& formation);

	ID_String nickname;							// the [EncounterParameters] nickname
	unsigned int system;
	unsigned int zone;
	float period;								// the third value of "permutation"
	float last_time;							// -1: not updated yet
	int difficulty;								// -1: not set yet
	weighted_vector<EncounterPermutation> permutations;		// [Creation]
	weighted_vector<EncounterPermutation>::const_iterator permutation;	// the one picked
	std::vector<EncounterFormation> formations;
	weighted_vector<unsigned int> factions;		// the zone's "faction" values
};

// The ranges of the density check: the near range in single player (the
// multiplayer one is ContentInternal.h's g_density_range_mp) and the view
// range.
extern float g_density_range;
extern float g_density_range2;

#endif // ZONEENCOUNTERS_H
