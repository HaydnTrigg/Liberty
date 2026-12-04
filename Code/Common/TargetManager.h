#pragma once

#ifndef TARGETMANAGER_H
#define TARGETMANAGER_H

#include <x86math/3dMath.h>

#include "AIOps.h"
#include "Common.h"
#include "IObjInspect.h"

/*
 * TargetManager.h
 *
 * The part of an AI pilot (its PilotState) that picks the targets: the
 * candidates of the scan by the job's attack order, a subtarget (the gun
 * nearest the ship, as the subtarget enumerator of the target), up to eight
 * targets the server forces on it, and the drift from where the fight began.
 * Exported are only the members the server calls; the others are Common.dll's
 * (the pilot's code).
 */

struct IObjDB;
struct IObjRW;
struct PilotState;
struct ShipInfo;

class TargetManager : private IObjInspect::SubtargetEnumerator
{
public:
	// The target's subtargets (enumerate_subtargets): the gun nearest the
	// ship is taken; collision groups are not.
	virtual bool equipment(unsigned short id, unsigned int type);
	virtual bool collision_group(unsigned short id, unsigned int type);

	COMMON_DEC int remove_forced_target(unsigned int target);
	COMMON_DEC void set_player_enemy_clamp(int min, int max);
	COMMON_DEC int submit_forced_target(unsigned int target);

	// The zone properties of a point, as levels (get_zone_density).
	struct ZoneDensity;

	TargetManager();
	bool init(PilotState* pilot);
	void set_db(IObjDB* db);
	void update(float dt);

	// The ship's target and subtarget (IObjInspect / IObjAffect); set_target
	// answers whether the target changed.
	IObjRW* get_target();
	unsigned short get_subtarget();
	bool set_target(IObjRW* target, unsigned short subtarget);

	// 0 with hostiles about, else 2.
	void set_mode(int new_mode);

	// Whether the ship's type is one of the job's attack order.
	bool in_attack_order(ShipInfo* info);

	// False in a zone of property 0x40000.
	bool get_zone_density(const IObjRW* obj, ZoneDensity& density);

	// The zone's level against the job's field_targeting.
	bool in_field_range(const IObjRW* obj, const int& field_targeting);
	void choose_target();

	// The hostile share of the scene's toughness.
	float get_threat();
	ShipInfo* pick_target(ShipInfo** candidates, int count, IObjRW* current, unsigned int& target_weapons);
	pub::AI::ScanResponse get_scan_response(unsigned int scanner);

	// What choose_target counted (nothing in Common.dll reads it).
	struct ScanCounts
	{
		ScanCounts()
		{
			clear();
		}

		void clear()
		{
			hostile = 0;
			enemies = 0;
			candidates = 0;
			target_is_player = false;
			player_attackers = 0;
			player_crowded = false;
			player_dropped = false;
		}

		int hostile;				// ships at an attitude of unknownLimitMin or less
		int enemies;				// ships at reputationMin or less
		int candidates;
		bool target_is_player;
		int player_attackers;		// a scanned player's CShip::get_targeted_enemy_count
		bool player_crowded;		// pick_target: the only candidate player had too many attackers
		bool player_dropped;		// pick_target: a player with too many attackers was dropped
	};

	PilotState* state;
	int mode;						// set_mode (turrets fire in mode 0 only; loot is taken at 2)
	float threat;					// get_threat's
	float subtarget_distance;		// equipment: the squared distance of the best gun so far
	unsigned short subtarget;		// equipment's choice (SUBOBJ_ID_NONE at first)
	int forcedTargetCount;
	unsigned int forcedTargets[8];
	Vector combat_position;			// where the ship was when it began to attack (set_mode 0)

	// It went farther than the job's combat_drift_distance from there: no
	// target for COMBAT_DRIFT_TIME seconds.
	bool drifting;
	float drift_time;
	unsigned int weapons;			// the attack order's (GUNS 1 | GUIDED 2 | UNGUIDED 4 | TORPEDO 8)
	ScanCounts counts;
};

#endif // TARGETMANAGER_H
