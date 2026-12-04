#pragma once

#ifndef AIINTERNAL_H
#define AIINTERNAL_H

#include <math.h>
#include <stddef.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <list>
#include <vector>

#include <x86math/3dMath.h>

#include <Common/AIOps.h>
#include <Common/Archetype.h>
#include <Common/BaseWatcher.h>
#include <Common/BehaviorTypes.h>
#include <Common/Common.h>
#include <Common/Csys.h>
#include <Common/IBehaviorManager.h>
#include <Common/ICRSplineSegment.h>
#include <Common/IObjAffect.h>
#include <Common/IObjInspect.h>
#include <Common/IObjRW.h>
#include <Common/ObjectType.h>
#include <Common/Personality.h>
#include <Common/ScanList.h>
#include <Common/SystemManager.h>
#include <Common/TargetManager.h>
#include <Common/ThrustManager.h>
#include <Common/TurnHelper.h>

#include "AiMisc.h"
#include "BehaviorEvents.h"
#include "StateGraphDB.h"

/*
 * AiInternal.h
 *
 * The objects of Common.dll's AI pilot (the units in Ai) and what they
 * use of each other; nothing here is exported and no other module includes
 * it.
 *
 * An IBehaviorManager (IBehaviorManager.h) owns a PilotState (its 'sys'),
 * the ship as the AI knows it: the thrust, the surroundings, the weapons,
 * the formation, the targets, the tractor, the repairs and the
 * personality. It also owns one Behavior per behaviour type (made by
 * BehaviorFactory.cpp's CREATE_BEHAVIOR factories); the behaviours drive
 * the ship through their ideas (BaseIdea and its derived classes).
 *
 * PilotState and SystemManager: IBehaviorManager::sys points at the
 * PilotState; get_sys hands it out as a SystemManager (the export's type),
 * its base, whose members give the server what it touches -
 * Maneuvers::enabled (SetFlagParams' flag 1) and the TargetManager.
 */

class FollowBehavior;
struct IObjDB;
struct PilotState;
struct ShipInfo;

// TurnHelper.cpp's helpers that are not exported (TurnHelper.h holds the
// exported get_angular_throttle). The IObjRW ones answer 0 or the zero
// vector without an object.
namespace TurnHelper
{
	// The dot product clamped to -1 .. 1.
	float clamped_dot(const Vector& a, const Vector& b);

	// v's part along 'onto'.
	Vector project(const Vector& v, const Vector& onto);

	// Two spheres moving along their segments: 't' the fraction of the move
	// when they touch (0 if they do at the start, -1 never).
	bool get_collision_time(float radius1, const Vector& from1, const Vector& to1, float radius2, const Vector& from2,
		const Vector& to2, float& t);

	// The angle between from's heading and 'to'.
	float get_angle(const IObjRW* from, const IObjRW* to);

	// The angle between obj's heading and 'pos'.
	float get_angle(const IObjRW* obj, const Vector& pos);

	// The angle between -orient.k and to - from.
	float get_angle(const Matrix& orient, const Vector& to, const Vector& from);

	// 'orient' turned to look along 'dir' ('up' an up direction or null).
	Matrix get_orientation(const Matrix& orient, const Vector& dir, const Vector* up);

	Matrix get_random_orientation(const Matrix& orient, float cone_angle, float roll_angle);

	// orient * (x, y, z).
	Vector rotate(const Matrix& orient, float x, float y, float z);

	Vector get_turn_throttle(const IObjRW* obj, Vector throttle, const Matrix& target, float angle, float limit,
		bool roll);

	// *out = the orientation looking along 'dir' with 'up' ((0, 1, 0)
	// without one); false for a short dir, no 'out' or a dir within
	// acos(cosine) of up.
	bool is_aligned(const Vector& dir, Matrix* out, float cosine, const Vector* up);

	Matrix get_level_orientation(const Matrix& orient, const Vector& dir, const Vector& up);

	// Rolls 'target' (written) towards 'up'.
	bool add_roll(ShipInfo* info, const Vector& up, Matrix& target, Vector& throttle, bool check);

	bool is_within(ShipInfo* info, ShipInfo* other, float distance);
	bool is_reachable(ShipInfo* info, const IObjRW* obj, float range);

	// The distance from info's surface to obj's box.
	float get_box_distance(ShipInfo* info, const IObjRW* obj);

	// The corners of the box lo .. hi in xform's frame, in world space.
	void get_box_corners(const Transform& xform, const Vector& lo, const Vector& hi, Vector* corners);

	float get_distance(ShipInfo* info, const IObjRW* obj);
	float get_distance(ShipInfo* info, ShipInfo* other);
	float get_clearance(ShipInfo* info, const Vector& pos);

	// |a - b|.
	float get_distance(const Vector& a, const Vector& b);

	// Approaching, and the clamped dot of the headings below 'cosine'.
	bool is_closing(ShipInfo* info, ShipInfo* other, float cosine);
	bool is_facing(ShipInfo* info, const IObjRW* obj, float cosine);

	// 'pos' is off obj's heading: the clamped dot of the two directions
	// below 'cosine'.
	bool is_clear(const Vector& pos, const IObjRW* obj, float cosine);

	// The world direction off obj in info's x-y plane.
	Vector get_away_direction(ShipInfo* info, const IObjRW* obj);

	float get_time_to_accelerate(const IObjRW* obj, float throttle, float speed, float max_speed, int thrust_type);
	float get_distance_travelled(const IObjRW* obj, float throttle, float speed, float time, int thrust_type);
	float get_angular_distance_travelled(const IObjRW* obj, float a, float b, float speed, float time);

	// The distance to reach 'speed'.
	float get_acceleration_distance(const IObjRW* obj, float speed, int thrust_type);

	// The distance travelled from 'speed' to 0.
	float get_stop_distance(const IObjRW* obj, float speed);

	float get_speed(const IObjRW* obj, float throttle, int thrust_type);
	float get_turn_speed(const IObjRW* obj, float a, float b);

	// The third argument is not read.
	float get_turn_speed_z(const IObjRW* obj, float throttle, float);

	float get_projected_throttle(const IObjRW* obj, float speed, int thrust_type);
	float get_projected_turn_throttle(const IObjRW* obj, float speed);
	float get_coast_speed(const IObjRW* obj, float distance);
	float get_approach_throttle(const IObjRW* obj, const Vector& pos, float turn_speed, float speed);
	float get_radius(const IObjRW* obj);

	// The larger of the radius and the atmosphere's range.
	float get_radius(ShipInfo* info);

	// The center of get_physical_radius.
	Vector get_center(const IObjRW* obj);

	// -orientation.k.
	Vector get_heading(const IObjRW* obj);

	// The length of obj's velocity.
	float get_current_speed(const IObjRW* obj);
	const Matrix& get_orientation(const IObjRW* obj);

	// IObjInspect::get_type.
	unsigned int get_dock_flags(const IObjRW* obj);
}

// The pilot's view of a ship (its own: PilotState::info; others: the scan
// list's): the values are fetched from the ship once and kept until set
// is called again.
struct ShipInfo
{
	ShipInfo(IObjRW* from = nullptr, IObjRW* obj = nullptr)
	{
		set(from, obj);
	}

	// The ship described and the one looking at it; everything is fetched
	// again.
	void set(IObjRW* from, IObjRW* obj)
	{
		observer = from;
		ship = obj;
		type_valid = false;
		attitude_valid = false;
		bounds_valid = false;
		box_valid = false;
	}

	IObjRW* get_ship()
	{
		return ship;
	}

	unsigned int get_id()
	{
		return ship->get_id();
	}

	bool is_player()
	{
		return ship->is_player();
	}

	const Matrix& get_orientation()
	{
		return ship->get_orientation();
	}

	const Transform& get_transform()
	{
		return ship->get_transform();
	}

	// The direction the ship flies (-k of its orientation).
	Vector get_heading()
	{
		return -ship->get_orientation().get_k();
	}

	Vector get_velocity()
	{
		return ship->get_velocity();
	}

	float get_speed()
	{
		return get_velocity().magnitude();
	}

	IObjRW* get_target()
	{
		IObjRW* target;
		ship->get_target(target);
		return target;
	}

	unsigned short get_subtarget()
	{
		unsigned short subtarget;
		ship->get_subtarget(subtarget);
		return subtarget;
	}

	float get_hit_points()
	{
		float hit_pts, max_hit_pts;
		ship->get_status(hit_pts, max_hit_pts);
		return hit_pts;
	}

	float get_max_hit_points()
	{
		float hit_pts, max_hit_pts;
		ship->get_status(hit_pts, max_hit_pts);
		return max_hit_pts;
	}

	// The center and the radius, fetched once.
	void update_bounds()
	{
		if (!bounds_valid)
		{
			bounds_valid = true;
			ship->get_physical_radius(radius, center);
		}
	}

	const Vector& get_center()
	{
		update_bounds();
		return center;
	}

	float get_radius()
	{
		update_bounds();
		return radius;
	}

	// The corners of the ship's archetype box in world space, computed once.
	void update_box()
	{
		if (!box_valid)
		{
			box_valid = true;
			Vector lo, hi;
			ship->get_archetype_extents(lo, hi);
			TurnHelper::get_box_corners(ship->get_transform(), lo, hi, box);
		}
	}

	// The ship's type, fetched once.
	unsigned int get_type()
	{
		if (!type_valid)
		{
			ship->get_type(type);
			type_valid = true;
		}
		return type;
	}

	// The observer's attitude towards the ship and the ship's towards the
	// observer (IObjInspect::get_attitude_towards_symmetrical), fetched once.
	void get_attitude(float& mine, float& theirs);

	float get_my_attitude()
	{
		float mine, theirs;
		get_attitude(mine, theirs);
		return mine;
	}

	float get_their_attitude()
	{
		float mine, theirs;
		get_attitude(mine, theirs);
		return theirs;
	}

	float attitude;					// the observer's towards the ship
	float their_attitude;			// the ship's towards the observer
	unsigned int type;
	Vector center;
	float radius;
	Vector box[8];					// update_box
	bool attitude_valid;
	bool type_valid;
	bool bounds_valid;
	bool box_valid;
	IObjRW* observer;				// the pilot's ship
	IObjRW* ship;
};

// A reaction to the damage the ship takes (one per Personality damage
// reaction): it starts when the recent damage exceeds the threshold and
// lasts 'duration' seconds.
struct DamageTrigger
{
	DamageTrigger()
	{
		active = false;
		threshold = 100.0f;
		duration = 1.0f;
		elapsed = 0.0f;
	}

	void set(float new_threshold, float new_duration)
	{
		threshold = new_threshold;
		duration = new_duration;
	}

	bool update(float dt, float damage);

	bool active;
	float threshold;
	float duration;
	float elapsed;
};

// The objects around the ship: the scanner's list of ships, the damage
// taken, the missiles that chase it.
class Surroundings
{
public:
	Surroundings();
	bool init(PilotState* s);
	void set_db(IObjDB* d);
	void update_missiles(float dt);
	void update(float dt);

	// The damage reactions' thresholds.
	bool set_personality();
	IObjRW* get_dock_parent(IObjRW* obj);

	// IObjDB::find_object.
	IObjRW* find(const unsigned int& id);

	// Not while the scanner is destroyed.
	bool get_scanlist(const ScanList*& list, unsigned int types);

	// The scan list's ships, scanned once per frame.
	std::vector<ShipInfo>& get_ships();
	void invalidate();

	// IBehaviorManager::get_closest_trailing_ship.
	float get_closest_trailing_ship();

	// The object to dock with or the obstacle in the way (PathfindManager).
	IObjRW* find_obstacle(unsigned int ignore, unsigned int types);

	// The nearest hostile within range.
	IObjRW* find_threat(float range);
	bool is_enemy_behind(float angle, float range);

	// IBehaviorManager events 0 and 6.
	void on_damage(const DamageEvent* event);
	void add_missile(const MissileEvent* event);

	// IBehaviorManager event 1; does nothing.
	void object_added(unsigned int id);

	// Whether the damage reactions are active.
	bool evade_break_active();
	bool evade_dodge_more_active();
	bool engine_kill_face_active();
	bool roll_active();
	bool afterburner_active();
	bool brake_reverse_active();

	// The missile reactions, by missile_time.
	bool is_missile_near();
	bool is_missile_break_time();
	bool is_missile_slide_time();
	bool is_missile_afterburn_time();
	bool is_missile_break_formation_time();
	bool is_missile_break_apart_formation_time();

	IObjDB* db;
	PilotState* state;
	unsigned short scanner;			// the ship's scanner (CEScanner)
	std::vector<ShipInfo> ships;		// the scan list's ships
	bool ships_valid;				// ships was filled this frame
	bool scanlist_held;				// the scan list is held for IBehaviorManager::update (get_scanlist's third argument)
	float max_hit_points;			// hull and shield
	float damage;					// the damage taken lately (fades)
	DamageTrigger evade_break;
	DamageTrigger evade_dodge_more;
	DamageTrigger brake_reverse;
	DamageTrigger engine_kill_face;
	DamageTrigger afterburner;
	DamageTrigger roll;
	DamageTrigger fire_guns;
	DamageTrigger drop_mines;
	DamageTrigger fire_missiles;
	DamageTrigger break_formation;
	DamageTrigger break_apart_formation;
	float damage_fade;				// of the maximum per second
	std::list<Watcher<IObjRW>> missiles;	// the missiles fired at the ship
	Watcher<IObjRW> missile;		// the missile the reactions are timed for
	float unknownF0;
	float missile_time;
};

// A period with a random phase (the turrets' cycle).
struct RandomTimer
{
	RandomTimer() : time(0.0f), period(1.0f)
	{
	}

	void start(float p)
	{
		period = p;
		time = period * (rand() * (1.0f / 32768.0f));
	}

	// True once per period.
	bool update(float dt)
	{
		time += dt;
		if (time > period)
		{
			time = fmodf(time, period);
			return true;
		}
		return false;
	}

	float time;
	float period;
};

// One launcher of the ship (the guns, the mine droppers).
struct WeaponInfo
{
	WeaponInfo()
	{
		auto_turret = false;
		seeker = false;
		ready = false;
		interval = 3.0f;
		burst = 1.5f;
		cycle = 0.5f;
		timer = 0.0f;
		unknown1C = false;
	}

	// The burst cycle of a gun, the timer of the others.
	void update(float dt)
	{
		if (kind)
		{
			ready = true;
			timer += dt;
		}
		else
		{
			if (cycle > 0.0f)
			{
				const float next = fmodf(timer + dt, cycle);
				const float last = fmodf(timer, cycle);
				ready = next < last;
			}
			else
			{
				ready = true;
			}
			timer += dt;
			if (timer > interval)
			{
				timer = -burst;
			}
		}
	}

	unsigned short id;
	bool auto_turret;				// equipment value 9 (the gun's autoTurret)
	bool seeker;					// equipment value 10 (the munition seeks)
	bool ready;
	int kind;						// 0 - 4 from equipment value 6, 3 for mine droppers, 5 unknown
	float interval;
	float burst;
	float cycle;
	float timer;
	bool unknown1C;
};

// A target point the guns fired at.
struct FireSlot
{
	FireSlot()
	{
		used = false;
		target = 0;
		gun = SUBOBJ_ID_NONE;
		clear = true;
		time = 0.0f;
		check_time = 0.0f;
		blocked = false;
	}

	void set(unsigned int t, unsigned short g)
	{
		clear = true;
		time = 0.0f;
		check_time = 0.0f;
		blocked = false;
		used = true;
		target = t;
		gun = g;
	}

	void update(float dt);

	bool used;
	unsigned int target;
	unsigned short gun;
	float time;
	float check_time;
	bool clear;
	bool blocked;
};

// The guns, mine droppers and missiles.
class Maneuvers
{
public:
	Maneuvers();
	bool init(PilotState* s);
	void randomize(WeaponInfo& weapon);
	unsigned int init_weapons(const unsigned short* ids, int max, WeaponInfo* weapons, bool mines);
	bool find_weapons();

	// Turns the shield (CEShield) on or off.
	bool enable_avoidance(bool on);
	bool set_target(IObjRW* target);

	// IBehaviorManager event 3.
	void clear_gun_targets();
	void update_turrets(float dt);
	bool fire_turrets();
	void update(float dt);
	bool is_blocked(IObjRW* target, unsigned short gun);
	int can_fire(unsigned short id, IObjRW* target, float range);
	Vector get_aim(IObjRW* target, unsigned short subtarget, bool lead, float cone, unsigned short id);

	// The time step update_weapons passes on is not read.
	int fire_guns(float dt);
	int fire_missiles(float dt);
	int drop_mines_behind(float dt);

	// BuzzBehavior: buzz_drop_bomb_on_pass_by.
	void drop_mines();

	// The average and the largest range of the ship's weapons
	// (IObjInspect::get_equipment_val 5), false without one.
	bool get_gun_range(float& average, float& longest);

	// IBehaviorManager::update passes TargetManager's subtarget (not read).
	bool update_weapons(IObjRW* target, float dt, unsigned short subtarget);
	bool set_personality();
	bool has_weapons();

	int fire_guns_result;
	PilotState* state;
	Watcher<IObjRW> target;
	unsigned int target_type;
	Vector aim_offset;
	float aim_time;
	float cruise_time;				// how long the target cruises
	RandomTimer turret_timer;
	WeaponInfo guns[64];
	int gun_count;
	int unknown834;					// -1
	WeaponInfo mines[64];
	int mine_count;
	float gun_fire_interval_time;
	float gun_fire_interval_variance_percent;
	float auto_turret_interval_time;
	float gun_fire_burst_interval_time;
	float gun_fire_burst_interval_variance_percent;
	float gun_fire_no_burst_interval_time;
	float auto_turret_burst_interval_time;
	float auto_turret_no_burst_interval_time;
	float auto_turret_burst_interval_variance_percent;
	float missile_launch_interval_time;
	float missile_launch_interval_variance_percent;
	float missile_launch_cone_angle;
	float missile_launch_range;
	float missile_launch_allow_out_of_range;	// 0 or 1
	float mine_launch_interval;
	float mine_launch_cone_angle;
	float unknown107C;
	float gun_fire_accuracy_cone_angle;
	float gun_range;
	int fire_multiple;				// fire_style "multiple"
	float unknown108C;				// PI / 32
	float unguided_cone_angle;		// PI / 32: the cone an unguided missile or torpedo is fired within
	bool enabled;					// SetFlagParams' flag 1 (SystemManager::set_maneuvers_enabled)
	FireSlot slots[16];
};

// The countermeasure droppers (no constructor).
struct Countermeasures
{
	bool init(PilotState* s);
	void update(float dt);
	void activate(bool on);

	PilotState* state;
	float time;
	bool active;
	int count;

	unsigned short ids[8];
};

// What Formation::get_speed_limit answers.
struct SpeedLimit
{
	float speed;
	float throttle;					// the throttle for the speed
	float distance;					// the turn speed
	float turn_throttle;			// the turn throttle
	bool followers_in_place;		// the followers are in place (always while cruising)
};

// What Formation::get_formation_info hands out (IBehaviorManager event 4's
// values): the leader's trade lane - the ring it entered at, the next one,
// whether it is in the lane, go_tradelane's flag and position.
struct FormationInfo
{
	unsigned int ring;
	unsigned int next_ring;
	bool in_lane;
	bool instant;					// IObjAffect::go_tradelane's bool (the ship enters the lane at once)
	float position;					// go_tradelane's float (Content: how far before the entry ring the ship starts); never read
};

// The ship's formation: its leader, the leader it follows, the formation
// reactions.
class Formation
{
public:
	Formation();
	bool init(PilotState* s);

	// job.force_attack_formation.
	void update_personality();

	// PilotState::object_destroyed.
	void object_destroyed(unsigned int id);

	// A new leader: the state flags are cleared.
	void reset()
	{
		unknownBC = false;
		in_lane = false;
		leader_gone = false;
		leader_docking = false;
		exiting = false;
		leader_holds_fire = false;
		lane_instant = false;
		force_attack = false;
		breaking_apart = false;
		leader_dying = false;
	}

	void update(float dt);
	bool get_speed_limit(SpeedLimit& limit);
	bool is_follower(unsigned int id);

	// IBehaviorManager event 5.
	void set_leader_dock(int value, bool flag);

	// leader_dock while leader_docking is set (the dock target).
	bool get_leader_dock(int& value);

	// IBehaviorManager event 4.
	void set_formation_info(bool new_in_lane, int new_ring, int new_next_ring, bool new_instant, float new_position);
	void get_formation_info(FormationInfo& info);

	// IBehaviorManager event 3: the gate the formation leader left through.
	void set_leader_gate(int value);

	// leader_gate while leader_gone is set.
	bool get_leader_gate(int& value);

	// IBehaviorManager event 7.
	void set_leader_dying();
	void update_leader();
	void set_leader(IObjRW* leader);

	// IObjAffect::set_follow_leader's answer.
	int set_follow_leader(IObjRW* leader);
	IObjRW* get_leader();
	IObjRW* get_follow_leader();
	IObjRW* get_formation_leader();
	bool is_following();

	// formation_exit_max_time.
	bool is_exiting();
	void set_force_attack(bool on);
	void break_formation(float time);
	void regroup();

	// IObjAffect::request_cancel; sets left_formation.
	int leave();

	float attack_time;				// force_attack_formation's cycle
	float exit_time;				// how long the ship exits the formation
	PilotState* state;
	Watcher<IObjRW> leader;			// the formation leader
	Watcher<IObjRW> follow_leader;	// the leader it follows (IObjAffect::set_follow_leader)
	IObjRW* followers[32];			// is_follower's IObjInspect::get_formation_followers
	float free_turn_angle;			// 0.1: the followers' worst heading angle below which the leader's turn is not limited
	float slow_turn_angle;			// 0.2: above it the leader turns at a fifth of the slowest follower's turn speed
	float unknownA4;				// 200
	int lane_ring;					// FormationInfo::ring
	int lane_next_ring;				// FormationInfo::next_ring
	int leader_gate;				// the gate or jump hole the leader left the system through (set_leader_gate)
	int leader_dock;				// the dock host the leader docks with (set_leader_dock)
	float lane_position;			// FormationInfo::position
	bool unknownBC;
	bool in_lane;					// the leader is in a trade lane (FormationInfo::in_lane)
	bool leader_gone;				// leader_gate is set
	bool leader_docking;			// leader_dock is set (the leader docks)
	bool exiting;					// break_formation and the like
	bool leader_holds_fire;			// the leader follows a directive that holds fire
	bool lane_instant;				// FormationInfo::instant
	bool force_attack;				// job.force_attack_formation
	bool breaking_apart;			// break_apart_formation has fired (break_formation once until it ends)
	bool leader_dying;				// the leader is dying: no leader until a new one
	bool left_formation;			// leave was called (no dock cancel when the leader is lost)
};

// The tractor beam.
struct TractorManager
{
	TractorManager()
	{
		tractor = SUBOBJ_ID_NONE;
	}

	bool init(PilotState* s);

	// Nothing to do per frame.
	void update(float)
	{
	}

	bool tractor_in(IObjRW* loot);
	bool stop();

	PilotState* state;
	Watcher<IObjRW> loot;
	unsigned short tractor;			// the ship's tractor (CETractor)
};

// The use of a repair kit or a shield battery; the delays and the threshold
// are the Personality's repair keys.
struct PotionHelper
{
	PotionHelper()
	{
		state = 0;
		id = SUBOBJ_ID_NONE;
		count = 0;
		pre_delay = 2.0f;
		post_delay = 5.0f;
		at_damage_percent = 0.35f;
		time = 0.0f;
	}

	// Sets the type.
	virtual void init() = 0;

	// The hull's / the shield's fraction.
	virtual float get_level(const IObjInspect* ship) = 0;

	void update(float dt, IObjRW* ship);

	int state;						// 0 waiting, 1 about to use, 2 used
	Archetype::AClassType type;		// REPAIR_KIT / SHIELD_BATTERY
	unsigned short id;				// the cargo's id
	int count;
	float pre_delay;
	float post_delay;
	float at_damage_percent;
	float time;
};

struct HullHelper : public PotionHelper
{
	virtual void init()
	{
		type = Archetype::REPAIR_KIT;
	}

	virtual float get_level(const IObjInspect* ship)
	{
		float level = 1.0f;
		ship->get_status(level);
		return level;
	}
};

struct ShieldHelper : public PotionHelper
{
	virtual void init()
	{
		type = Archetype::SHIELD_BATTERY;
	}

	virtual float get_level(const IObjInspect* ship)
	{
		bool up = false;
		float level = 1.0f;
		ship->get_shield_status(level, up);
		return level;
	}
};

// Counts the ship's repair kits and shield batteries (every three seconds)
// and uses them.
class RepairManager : public IObjInspect::CargoEnumerator
{
public:
	virtual bool cargo(const unsigned short& id, const Archetype::Equipment* arch, unsigned int count);
	bool init(PilotState* s);
	void update(float dt);
	bool set_personality();

	PilotState* state;
	HullHelper hull;
	ShieldHelper shield;
	float time;
};

// What an IBehaviorManager keeps of its ship (IBehaviorManager::sys; see
// the comment at the top for SystemManager).
struct PilotState : public SystemManager
{
	PilotState();
	bool init(IObjRW* obj, IBehaviorManager* m);
	void update(float dt);
	void set_db(IObjDB* d);

	// IBehaviorManager::set_personality.
	void update_personality();

	// IBehaviorManager event 3.
	void object_destroyed(unsigned int id);

	unsigned int id;				// the ship's id
	IBehaviorManager* manager;
	Watcher<IObjRW> ship;
	IObjDB* db;
	bool tougher;					// the formation leader's personality is used
	ThrustManager thrust;
	Surroundings surroundings;
	Maneuvers maneuvers;
	Countermeasures countermeasures;
	Formation formation;
	TargetManager targets;			// SystemManager::get_target_manager
	TractorManager tractor;
	RepairManager repair;
	ShipInfo info;
	pub::AI::Personality personality;
};

// A random number from lo to hi.
inline float random_range(float lo, float hi)
{
	return (hi - lo) * (rand() * (1.0f / 32768.0f)) + lo;
}

// The pilot of a behaviour manager: IBehaviorManager::sys as what it is.
inline PilotState* GetPilotState(const IBehaviorManager* mgr)
{
	return static_cast<PilotState*>(mgr->sys);
}

// The base of the AI behaviours. IBehaviorManager::behaviors holds one per
// behaviour type and forwards the update_current_behavior_* calls to the
// current one (update_direction - update_brake_reverse).
class Behavior
{
public:
	Behavior(int type);
	virtual ~Behavior();

	// Pure, with a body: the derived inits call it first.
	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state) = 0;

	// IBehaviorManager::connect's database.
	virtual void set_db(IObjDB* v)
	{
		db = v;
	}

	virtual void activate();
	virtual void deactivate();

	// Sets status.
	virtual int evaluate(float) = 0;
	virtual int check(float);

	// Sets result.
	virtual int update() = 0;

	// Every frame, after update (which runs at the update interval).
	virtual void frame_update()
	{
	}

	virtual int get_result()
	{
		return result;
	}

	virtual bool set_directive(const pub::AI::BaseOp*)
	{
		return true;
	}

	// The player may steer the ship while it runs (IBehaviorManager::port;
	// the HUD reads it).
	virtual bool allow_steering()
	{
		return false;
	}

	virtual void update_direction(const Vector&)
	{
	}

	virtual void update_throttle(float)
	{
	}

	virtual void update_cruise(bool)
	{
	}

	virtual void update_engage_engine(bool)
	{
	}

	virtual void update_afterburner(bool);
	virtual void update_slide_strafe_burst(StrafeDir);

	virtual void update_brake_reverse(bool)
	{
	}

	virtual bool allow_head_tracking()
	{
		return true;
	}

	virtual bool cancel(CancelRequestType)
	{
		return true;
	}

	virtual void object_destroyed(unsigned int)
	{
	}

	virtual void notify(const BehaviorEvent&)
	{
	}

	virtual void clear_directed()
	{
		directed = false;
	}

	virtual IObjRW* get_target()
	{
		return nullptr;
	}

	virtual bool unknown_vf25(int)
	{
		return false;
	}

	virtual IObjRW* get_target2()
	{
		return nullptr;
	}

	// The time step of the next update.
	void set_dt(float t)
	{
		dt = t;
	}

	// How evaluate ends: 3 while unknown29 is set, else the status given.
	int set_status(int s)
	{
		if (unknown29)
		{
			return status = 3;
		}
		return status = s;
	}

	// Finished, not directed.
	void finish();

	// Forwarded to the manager's path finder.
	void set_avoidance(bool enable, int what);

	int type;
	unsigned int owner_id;
	int status;						// evaluate's
	int result;						// update's
	IObjRW* owner;
	IObjDB* db;						// the object database of the ship's system (LaunchBehavior reads its id)
	float dt;						// the time step of this update
	IBehaviorManager* mgr;
	PilotState* state;
	bool finished : 1;
	bool directed : 1;				// has a directive
	bool unknown29;
};

// The parts a behaviour moves the ship with. get_type answers a mask of
// what the idea drives (MoveIdea 6, FaceIdea 0x10, DodgeIdea / IdleIdea
// 0x12, SplineMoveIdea 0x16, BreakAwayIdea 0x52, DodgeMissileIdea 0x56,
// StopIdea / AfterburnerIdea 2). No virtual destructor.
class BaseIdea
{
public:
	BaseIdea()
	{
		owner = nullptr;
		state = nullptr;
		initialized = false;
	}

	// Pure, with a body: every idea's init calls it first.
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr) = 0;

	// 0 running, 1 done, 2 blocked, 3 not initialised.
	virtual int update(float dt) = 0;

	// MatchThrottle2Idea's engages the cruise engine.
	virtual void update_cruise(float)
	{
	}

	virtual unsigned short get_type() = 0;
	virtual void stop() = 0;

	virtual bool unknown_vf5(int, int)
	{
		return false;
	}

	void set_target_object(unsigned int id);

	IObjRW* owner;
	PilotState* state;
	IBehaviorManager* mgr;			// set_target_object: its path finder
	bool initialized;				// init sets it
};

inline bool BaseIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	if (!o || !s)
	{
		return false;
	}
	owner = o;
	state = s;
	mgr = m;
	initialized = true;
	return true;
}

class StopIdea : public BaseIdea
{
public:
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();
};

// Flies the ship to its target (an object, a point or along a direction;
// 'approach' is an offset in the ship's frame), with the main engine (mode
// 0), the nudge thrusters (1) or the cruise engine (2); 'cruise' tells how
// it stops at the target (0: brakes, 1: coasts, 2: not at all).
class MoveIdea : public BaseIdea
{
public:
	MoveIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	// Target type 1 (0 without an object).
	void set_target(IObjRW* obj);
	void set_target_position(const Vector& pos);
	void set_mode(int mode);
	void set_speed_limit(float speed);
	void set_engine_kill_on_turn(bool on);
	void set_approach(const Vector& offset);
	void set_arrive_distance(float distance);
	void set_turn_rate(float rate);
	void set_cruise(int cruise);

	// Target type 3 (the orientation's -k).
	void set_direction(const Vector& dir);
	void set_direction(const Matrix& orient);
	void set_unknown58(bool on);
	void set_throttle(float throttle);

	Watcher<IObjRW> target;			// target type 1
	Vector position;				// target type 2
	Vector direction;				// target type 3, unit length
	int mode;						// 0 main engine, 1 nudge, 2 cruise
	float turn_rate;				// PI: the engine runs while the target is within this angle
	float arrive_distance;			// 200
	float throttle;					// 1
	int cruise;						// how it stops
	int target_type;				// 0 none, 1 object, 2 position, 3 direction
	Vector approach;
	bool unknown58;
	bool engine_kill_on_turn;		// true: the engine is killed while the target is outside turn_rate
	float max_speed;				// init: get_speed(1, 1)
	float max_turn_speed;			// init: get_angular_speed_XY(0, 1)
	StopIdea stopper;
};

// Keeps the ship at an offset from, or a distance behind, an object (the
// trail and follow behaviours).
class MatchThrottle2Idea : public BaseIdea
{
public:
	MatchThrottle2Idea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual void update_cruise(float);
	virtual unsigned short get_type();
	virtual void stop();

	void set_target(IObjRW* obj, const Vector& offset);
	void set_target(IObjRW* obj, float distance);
	void set_match_cruise(bool on);
	void set_keep_throttle(bool on);
	void set_match_nudge(bool on);
	void set_use_afterburner(bool on);
	void set_catch_up_distance(float v);
	void set_angle(float v);

	Watcher<IObjRW> target;
	Vector offset;					// the point flown to, in update
	float distance;
	float correction_scale;			// throttle_correction = the closing distance / this
	float throttle_correction;		// added to the throttle that matches the target's speed
	float angle;					// PI / 4
	bool match_cruise;				// true: match the target's cruise
	bool keep_throttle;				// stop leaves the throttle (and the cruise engine)
	bool match_nudge;				// match the target's nudge
	bool use_afterburner;			// the afterburner may help (above throttle 2)
	bool cruise_to_catch_up;		// true: cruise when farther than catch_up_distance
	bool catching_up;				// cruising to catch up this frame
	float overshoot_distance;		// -200: the closing distance below which (the ship ahead of its point) the correction is overshoot_correction
	float overshoot_correction;		// -0.5
	float unknown48;				// 0.05
	float cruise_correction_scale;	// init: get_time_to_accelerate(0 -> cruise speed) + 300; correction_scale while the target cruises
	float engine_correction_scale;	// init: get_time_to_accelerate(0 -> speed) + 50; correction_scale on the engine
	float correction_dead_zone;		// 5: no correction while the closing distance is within this
	float catch_up_distance;		// 500: farther than this the ship cruises to catch up
};

// Turns the ship: to an object (mode 1), a point (2), a direction (3), an
// orientation (4) or by a turn throttle (5).
class FaceIdea : public BaseIdea
{
public:
	FaceIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	void face_position(const Vector& pos);
	void face_direction(const Vector& dir);
	void face_orientation(const Matrix& orient);
	void set_speed_limit(float speed);
	void set_tolerance(float angle);

	// Mode 1 (0 without an object).
	void face_object(IObjRW* obj);

	// Mode 5.
	void turn(const Vector& throttle);

	// The zero vector: none.
	void set_up(const Vector& up);
	void set_throttle(float throttle);

	Watcher<IObjRW> target;			// mode 1
	Vector position;				// mode 2
	Vector direction;				// mode 3
	Matrix orientation;				// mode 4
	Vector turn_throttle;			// mode 5
	bool use_up;					// take the up direction from up_orientation
	Matrix up_orientation;			// its j column
	float tolerance;				// PI / 32: done within this angle
	float speed_limit;
	float max_throttle;				// 1
	float ease_angle;				// init: get_angular_distance_travelled(0, 0, get_turn_speed(1, 0), 1000); get_turn_throttle's limit (the turn eases off within it)
	float unknown9C;				// PI / 16
	int face_mode;					// 0 none, 1 - 5 above
	unsigned int unknownA4;
	float angle;					// PI: the angle still to turn (get_angular_throttle)
	bool unknownAC;
	bool has_up;					// set_up
	Vector up;
	float unknownBC;				// 0.98
};

// Flies along a spline (start) with a MoveIdea and a FaceIdea.
class SplineMoveIdea : public BaseIdea
{
public:
	SplineMoveIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	// Not const: it asks the segment its length.
	void start(ICRSplineSegment* spline);

	// The face's angle still to turn.
	float get_progress();

	// The move's cruise once the spline is done.
	void set_cruise(int cruise);

	// The move's mode 2 / 0.
	void set_cruise_engine(bool on);
	void set_throttle(float throttle);
	void set_speed_limit(float speed);

	MoveIdea move;
	FaceIdea face;
	ICRSplineSegment* spline;		// start
	bool cruise_engine;
	float throttle;					// 1
	int end_cruise;					// set_cruise
	float speed;					// start: get_speed(1, 1)
	float stop_distance;			// start: get_stop_distance
	float length;					// the spline's length
	float search_step;				// 10: get_t_from_point's step along the spline
	float arrive_distance;			// 50
	float t;						// the spline parameter reached
};

// No members of its own.
class AfterburnerIdea : public BaseIdea
{
public:
	AfterburnerIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();
};

// Keeps the ship within a band of distances from an object (the object and
// the near / far distances of DirectiveDockOp / DirectiveGotoOp, 200 / 500
// by default). Defined in DockBehavior.cpp.
struct PaceKeeper
{
	PaceKeeper();
	void init(PilotState* state, IObjRW* obj, float near_distance, float far_distance, float ratio);
	unsigned int get_object_id();

	// far_distance, times speed_ratio in cruise.
	float get_far_distance(bool cruise);
	float get_near_distance(bool cruise);
	void update(PilotState* state, const Vector& pos);
	float get_speed(const IObjRW* self, PilotState* state, int thrust_type, float throttle);
	void report(PilotState* state, IBehaviorManager* mgr, const Vector& pos);

	Watcher<IObjRW> object;
	float near_distance;
	float far_distance;
	float speed_ratio;				// the object's speed / the ship's (>= 1)
	int zone;						// 1: inside the object's clearance, 2: nearer than near, 4: farther than far
	int last_zone;
};

// The goto behaviour (behaviors[2]); DockBehavior, FleeBehavior,
// GuideBehavior and the followers fly with it.
class GotoBehavior : public Behavior
{
public:
	GotoBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	virtual bool allow_steering()
	{
		return true;
	}

	virtual void update_direction(const Vector& dir);
	virtual void update_throttle(float throttle);
	virtual void update_cruise(bool cruise);
	virtual void update_brake_reverse(bool brake);

	virtual void object_destroyed(unsigned int id)
	{
		if (target.get() && target.get()->get_id() == id)
		{
			target = nullptr;
		}
		if (IObjRW* o = pace.object.get())
		{
			if (o->get_id() == id)
			{
				pace.object = nullptr;
			}
		}
	}

	virtual IObjRW* get_target()
	{
		return target.get();
	}

	bool get_directive(pub::AI::DirectiveGotoOp& op);

	MoveIdea move;
	FaceIdea face;
	SplineMoveIdea spline;
	Vector turn;					// the player's turning input (update_direction)
	float throttle;					// update_throttle; update_cruise: directive_throttle
	bool cruise;					// update_cruise
	bool engine_engaged;			// true at first; update_throttle, update_cruise and FreeFlight's update_engage_engine set it
	bool turning;					// update_direction
	bool throttle_set;				// update_throttle
	bool brake_reverse;				// update_brake_reverse
	float unknown2F0;				// 1.5
	int goto_mode;					// 3; update_direction takes the input in modes 0 and 1
	Vector destination;				// the target's center, the position or the spline's end
	Vector target_position;			// the position flown to (goto_mode 1; DirectiveGotoOp::position)
	Watcher<IObjRW> target;			// goto_mode 0
	ICRSplineSegment path;			// goto_mode 2; the directive's spline
	float arrive_distance;			// 200: DirectiveGotoOp::range
	float speed;					// -1: DirectiveGotoOp::thrust, a speed (none when not above 0.00001); never read
	float directive_throttle;		// 1: the throttle that gives the directive's speed (get_projected_throttle)
	bool far_target;				// the target was farther than CRUISE_DISTANCE (1750) at the first update: cruise
	bool first_update;				// true: the first update is still to come (activate, FreeFlight's activate set it)
	bool no_stop;					// fly through the destination without braking (DirectiveGotoOp::keepMoving: the move's cruise 2)
	bool unknown367;				// DirectiveGotoOp::unknown59 (true at init), handed to MoveIdea::set_unknown58
	bool cruise_engaged;			// the move flies with the cruise engine (its mode 2)
	bool unknown369;				// activate clears it
	bool force_cruise;				// cruise always (DirectiveGotoOp::forceCruise, "goto_cruise")
	bool no_cruise;					// cruise never (DirectiveGotoOp::noCruise, "goto_no_cruise")
	bool wait_for_facing;			// true (DockBehavior::set_dock_state clears it): a player's ship arrives only when the facing is done too
	PaceKeeper pace;				// the object to keep pace with (DirectiveGotoOp::paceObject, paceNearDistance, paceFarDistance)
	pub::AI::DirectiveGotoOp op;	// get_directive
};

// The docking behaviour (behaviors[7]).
class DockBehavior : public Behavior, public IObjAffect::RequestCB
{
public:
	// A point the ship flies through (get_dock_hardpoints' transforms).
	struct Waypoint
	{
		Vector pos;
		Matrix orient;
	};

	DockBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void update_direction(const Vector& dir);
	virtual void update_throttle(float throttle);
	virtual void update_cruise(bool cruise);
	virtual void update_afterburner(bool on);
	virtual void update_slide_strafe_burst(StrafeDir dir);

	virtual void object_destroyed(unsigned int id)
	{
		if (target.get() && target.get()->get_id() == id)
		{
			target = nullptr;
		}
		if (IObjRW* o = pace.object.get())
		{
			if (o->get_id() == id)
			{
				pace.object = nullptr;
			}
		}
	}

	virtual bool allow_steering()
	{
		if (dock_state == 6 || dock_state == 7 || dock_state == 8 || dock_state == 10)
		{
			return false;
		}
		return true;
	}

	virtual void notify(const BehaviorEvent& event);
	virtual IObjRW* get_target();
	virtual IObjRW* get_target2();
	virtual bool response(unsigned int type, unsigned int response, unsigned int param);

	bool get_directive(pub::AI::DirectiveDockOp& op);
	// Sets formation_offset (not mount_offset, the "hpmount" offset).
	void set_formation_offset(const Vector& offset);

protected:
	unsigned int get_target_id();
	void release_port();
	bool can_dock_with(IObjRW* obj);
	bool in_corridor();
	void set_dock_state(int new_state);
	bool is_target_reachable();
	void update_speed();
	int update_docking();
	void get_dock_points();
	void start_spline();

public:
	MoveIdea move;
	FaceIdea face;
	SplineMoveIdea spline;
	AfterburnerIdea afterburner;
	GotoBehavior* approach;			// the manager's behaviors[2], which flies to the target
	pub::AI::DirectiveDockOp op;
	int dock_state;
	Watcher<IObjRW> target;
	unsigned int dock_flags;		// TurnHelper::get_dock_flags of the target
	int port;						// op.index (-1: any)
	bool port_fixed;				// op.useIndex
	unsigned char unknown335[3];	// never used (alignment after port_fixed)
	float approach_distance;
	float arrive_distance;
	float wait_time;
	bool straight_in;
	unsigned char unknown345[3];	// never used (alignment after straight_in)
	ICRSplineSegment path;
	IObjRW* dock_object;			// op.directionRing
	Vector dock_dir;
	bool docked;
	bool left_lane;					// notify: the ship left the lane it entered at the target ring
	bool requested;
	bool disabled;
	Waypoint enter;
	Waypoint approach_point;
	Vector dock_pos;
	float port_radius;				// get_dock_hardpoints
	Matrix dock_orient;
	Vector mount_offset;
	int dock_index;
	TERMINAL_TYPE terminal;
	Vector formation_offset;		// the ship's place relative to its leader in world axes (set_formation_offset), added to the approach point
	PaceKeeper pace;
	float max_speed;
};

// The object types a ship docks with (trade lanes and jump gates through
// their corridor, the others at dock hardpoints).
const unsigned int DOCKABLE_TYPES = OBJ_MINING | OBJ_CAPITAL | OBJ_JUMP_HOLE | OBJ_AIRLOCK_GATE | OBJ_STATION |
	OBJ_TRADELANE_RING | OBJ_JUMP_GATE | OBJ_DOCKING_RING;

// 'value' limited to lo .. hi in place.
inline void clamp(float& value, float lo, float hi)
{
	value = (std::min)((std::max)(value, lo), hi);
}

// The player's turning input (update_direction) as a turn throttle: x and y
// swapped and negated, scaled by the turn sensitivity, limited to -1 .. 1;
// z is 0 (the callers set it as they need).
inline void turn_input(IBehaviorManager* mgr, const Vector& dir, Vector& turn)
{
	turn.x = -dir.y;
	turn.y = -dir.x;
	turn.z = 0.0f;
	const float sensitivity = mgr->get_turn_sensitivity();
	if (sensitivity > 0.0)
	{
		const float scale = 1.0f / sensitivity;
		turn.x *= scale;
		turn.y *= scale;
	}
	clamp(turn.x, -1.0f, 1.0f);
	clamp(turn.y, -1.0f, 1.0f);
}

// Copies a directive operation of one class to another of the same class
// (the const type member rules out the assignment).
template <class Op>
inline void copy_op(Op& to, const Op& from)
{
	memcpy(static_cast<void*>(&to), static_cast<const void*>(&from), sizeof(Op));
}

// The direction a dodge or a break away turns to (a base of DodgeIdea and
// BreakAwayIdea, no vtable).
struct DirectionPicker
{
	DirectionPicker()
	{
		set_weights(1.0f, 1.0f, 1.0f, 1.0f);
		last = 0;
	}

	void set_weights(float left, float right, float up, float down);

	// A direction other than the last, by the weights.
	int pick();

	int last;						// the direction picked last, 1 - 4
	float weight[4];				// left, right, up, down (1)
};

class DodgeIdea : public BaseIdea, public DirectionPicker
{
public:
	DodgeIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	void set_interval_time(float time);
	void set_interval_variance(float percent);
	void set_cone_angle(float angle);
	void set_cone_angle_variance(float percent);
	void set_waggle_axis_cone_angle(float angle);
	void set_roll_angle(float angle);
	void set_distance(float distance);
	void set_direction(const Vector& dir);

	// threat, has_threat = true.
	void set_threat(IObjRW* obj);
	void set_turn_throttle(float throttle);
	void set_throttle(float throttle);
	void set_style(int style);
	void set_slide_throttle(float throttle);

	// corkscrew_throttle.x / corkscrew_throttle.z.
	void set_corkscrew_turn_throttle(float throttle);
	void set_roll_throttle(float throttle);
	void set_roll_flip(bool flip);

	Watcher<IObjRW> threat;
	bool has_threat;
	float interval_time;			// 5
	float interval_variance;
	float cone_angle;				// PI / 3
	float cone_angle_variance;
	float waggle_axis_cone_angle;
	float roll_angle;
	float distance;					// 150: how far ahead of the threat it holds speed
	float distance_factor;			// 1 + rand * distance_variance, per interval
	float distance_variance;		// 0.2
	Vector dodge_direction;			// set_direction
	bool has_direction;
	Matrix orientation;				// the orientation turned to
	float timer;					// the time to the next dodge
	float turn_throttle;			// 1
	float throttle;
	bool use_axis;					// project the direction onto axis (never set)
	Vector axis_origin;
	Vector axis;
	int style;						// 1: 0 waggle, 1 random waggle, 2 slide, 3 corkscrew
	Vector slide_direction;
	float unknownC4;				// 30
	float slide_throttle;			// 1
	Vector corkscrew_throttle;		// (0.1, 0, 1): the corkscrew's turn throttle
	bool roll_flip;
	bool unknownD9;
	bool afterburner;				// the afterburner is on (Surroundings::get_afterburner_active)
	float speed_factor;				// 1
};

class BreakAwayIdea : public BaseIdea, public DirectionPicker
{
public:
	BreakAwayIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	// Style 2: back away; 0 running, 1 done, 2 not possible.
	int reverse();
	void set_style(int style);
	void set_throttle(float throttle);
	void set_attempt_reverse_time(float time);
	void set_reverse_distance(float distance);
	void set_interval_time(float time);
	void set_afterburner_delay(float delay);

	// target, is_threat = false / true.
	void set_target(IObjRW* obj);
	void set_threat(IObjRW* obj);
	void set_turn_throttle(float throttle);
	void set_roll_throttle(float throttle);

	Watcher<IObjRW> target;
	bool is_threat;
	int style;						// 0 sideways, 1 outrun, 2 reverse
	float break_distance;			// 350: styles 0 / 1 are done once the target is farther than this
	bool unknown3C;					// true
	float throttle;					// 1
	bool unknown44;
	float reverse_time;				// the time spent trying to reverse
	float attempt_reverse_time;		// 4
	float reverse_timer;			// the time reversed
	float reverse_distance;			// 100
	float max_reverse_time;			// 6
	bool reversing;
	Matrix orientation;				// the orientation broken to
	float timer;					// 100000: the time since the last direction
	float interval_time;			// 100000
	float afterburner_delay;
	float afterburner_timer;
	float turn_throttle;			// 1
	float roll_throttle;			// 1
};

class DodgeMissileIdea : public BaseIdea
{
public:
	DodgeMissileIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();

	void set_missile(IObjRW* missile);
	void set_style(int style);

	Watcher<IObjRW> missile;
	int style;						// 0, 1, 2: the missile reaction
};

// Stops every engine (IdleBehavior, DelayBehavior). No members of its own.
class IdleIdea : public BaseIdea
{
public:
	IdleIdea();
	virtual bool init(IObjRW* owner, PilotState* state, IBehaviorManager* mgr);
	virtual int update(float dt);
	virtual unsigned short get_type();
	virtual void stop();
};

// BEHAVIOR 1: the head-toward / pass-by attack run.
class BuzzBehavior : public Behavior
{
public:
	// What the ship does (buzz_state).
	enum State
	{
		HEAD_TOWARD,
		PASS_BY,
		HEAD_AWAY
	};

	BuzzBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();

protected:
	void head_away();

public:
	MoveIdea move;
	FaceIdea face;
	AfterburnerIdea afterburner;
	DodgeIdea dodge;				// head toward
	BreakAwayIdea break_away;		// pass by
	Vector unknown2F4;				// a random direction; never read
	float unknown300;				// 300; never read
	bool unknown304;				// never read
	float fly_along_timer;			// the time flown along with a closing target
	float fly_along_time;			// 5: how long the ship flies along with a closing target
	float aligned_timer;			// the time the ship has faced along the target's orientation while flying along
	float afterburner_delay;		// 1.5: the time aligned before the afterburner is lit
	int buzz_state;					// State
	int head_toward_style;			// buzz_head_toward_style_weight: 0 straight to, 1 slide, 2 waggle
	int pass_by_style;				// buzz_pass_by_style_weight: 0 break away, 1 straight by, 2 engine kill
	float head_toward_distance;		// buzz_min_distance_to_head_toward (500)
	float unknown328;				// 1.5; never read
	float pass_by_distance;			// buzz_distance_to_pass_by (100)
	float unknown330;				// 5; never read
	float pass_by_time;				// buzz_pass_by_time (3)
	float pass_by_timer;
	float head_away_time;			// buzz_max_time_to_head_away (6)
	float head_away_timer;
	float fly_along_distance;		// 300: a target closing in within this is flown along with
	float roll_throttle;			// buzz_pass_by_roll_throttle
	float engine_throttle;			// buzz_head_toward_engine_throttle (1)
	float turn_throttle;			// buzz_head_toward_turn_throttle (1)
};

// BEHAVIOR 19: the goto behaviour steered by the player's input.
class FreeFlightBehavior : public GotoBehavior
{
public:
	FreeFlightBehavior(int type);

	virtual void activate();
	virtual void deactivate();

	virtual int check(float)
	{
		return 1;
	}

	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void update_engage_engine(bool engage);

	bool unknown3FC;
};

// BEHAVIOR 4: flies to where the content callback says
// (request_flee_destination) with the manager's goto or dock behaviour, or
// follows its fleeing formation.
class FleeBehavior : public Behavior
{
public:
	FleeBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state)
	{
		return Behavior::init(owner, mgr, state);
	}

	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual void notify(const BehaviorEvent& event);

	bool started;					// the destination was asked for
	int reason;						// ContentCallback::FleeReason (4 at first)
	int destination;				// ContentCallback::FleeDestinationType: 1 object, 2 dock, 3 position
	bool with_leader;				// the formation leader flees (flee_when_leader_flees_style)
	GotoBehavior* go;				// the manager's behaviors[2]
	DockBehavior* dock;				// behaviors[7]
	Behavior* formation;			// behaviors[10]
	bool resume;					// the directive in saved_goto / saved_dock is given back afterwards
	pub::AI::DirectiveGotoOp saved_goto;
	pub::AI::DirectiveDockOp saved_dock;
};

// BEHAVIOR 5: dodges, breaks away from, or turns from a threat or a
// missile.
class EvadeBehavior : public Behavior
{
public:
	// What the ship does (mode).
	enum Mode
	{
		NONE,
		DODGE,
		BREAK,
		FORMATION,					// the surroundings report a missile reaction
		MISSILE
	};

	EvadeBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual void frame_update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	virtual void object_destroyed(unsigned int id)
	{
		if (threat.get() && threat.get()->get_id() == id)
		{
			threat = nullptr;
		}
	}

	virtual IObjRW* get_target()
	{
		return threat.get();
	}

protected:
	int pick_dodge_style();

public:
	int mode;						// Mode
	DodgeIdea dodge;
	BreakAwayIdea break_away;
	DodgeMissileIdea dodge_missile;
	FaceIdea face;
	AfterburnerIdea afterburner;
	Watcher<IObjRW> threat;
	float dodge_time;				// evade_dodge_time
	float break_time;				// evade_break_time (3)
	float timer;
	bool forced;					// the surroundings' evade_break under force_attack_formation
	bool dodge_more;				// the evade_dodge_more damage reaction was seen (until deactivate): dodge harder
	bool no_dodge;
	bool no_break;
	float dodge_ahead_cos;			// cos of the cone ahead in which a threat makes a dodging ship fly straight on (0; -cos 60 for the slide style)
	float threat_ahead_cos;			// cos 45: a threat within this cone ahead of the ship is not evaded
};

// BEHAVIOR 18 (DirectiveDrasticEvadeOp): nudges sideways or brakes for a
// while.
class DrasticEvadeBehavior : public Behavior
{
public:
	DrasticEvadeBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state)
	{
		return Behavior::init(owner, mgr, state);
	}

	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	float timer;
	float time;						// 4
	Vector nudge;					// the direction of type 0
	int evade_type;					// 0 nudge, 1 brake
};

// BEHAVIOR 15 (DirectiveFaceOp): turns to an object, a position, an
// orientation or the player's input, or flies the engine kill.
class FaceBehavior : public Behavior
{
public:
	FaceBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void update_direction(const Vector& dir);
	virtual void update_throttle(float throttle);

	virtual void update_afterburner(bool)
	{
	}

	virtual void object_destroyed(unsigned int id)
	{
		if (target.get() && target.get()->get_id() == id)
		{
			target = nullptr;
		}
	}

	virtual IObjRW* get_target()
	{
		return target.get();
	}

	int face_type;					// 1 object, 2 position, 3 orientation, 4 forward
	Watcher<IObjRW> target;
	Matrix orientation;
	Vector position;
	MoveIdea move;
	FaceIdea face;
	AfterburnerIdea afterburner;
	bool turning;					// the player turns (update_direction)
	Vector turn;
	bool kill_engine;				// DirectiveFaceOp::engineKill (true at first): the engine is turned off while facing
	bool engine_kill;				// the engine kill is on
	float engine_kill_timer;
	float turn_speed;				// init: TurnHelper::get_turn_speed; never read
	float unknown1D0;				// 0.9; never read
	bool throttle_changed;			// update_throttle: the next update ends the behaviour
	float afterburner_timer;
};

// BEHAVIOR 3 "Trail": flies behind the target (the directive's or the
// target manager's) at trail_distance, matching its speed; breaks away
// (rolls) when it has been locked behind it too long; reports the ship in
// its sights.
class TrailBehavior : public Behavior
{
public:
	TrailBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual int update();
	virtual void frame_update();
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void update_direction(const Vector& dir);
	virtual void update_cruise(bool cruise);

	MatchThrottle2Idea match;		// when facing the trail point
	FaceIdea face;
	MoveIdea move;					// when not
	AfterburnerIdea afterburner;
	Watcher<IObjRW> target;			// the directive's target (DirectiveTrailOp)
	unsigned int target_id;			// the target followed (a new one activates again)
	bool has_directive;
	float trail_offset;				// the target's radius + trail_distance
	float trail_distance;			// 50 (DirectiveTrailOp::distance, trail_distance, update_direction's z)
	bool locked;					// the ship is behind the target, within the lock cone
	float lock_cos;					// cos(trail_lock_cone_angle) (cos(PI / 6))
	float break_timer;
	float lock_timer;
	float break_time;				// trail_break_time (2.5)
	float unknown200;				// 5: how long after min_no_lock_time the break roll may still start
	float min_no_lock_time;			// trail_min_no_lock_time (3)
	float break_roll_throttle;		// trail_break_roll_throttle
	bool break_afterburner;			// trail_break_afterburner
	float max_turn_throttle;		// trail_max_turn_throttle (1)
	bool was_locked;				// the ship was locked behind the target (since activate / the last break roll)
	float sights_timer;
	float sights_time;				// 4: the time in the sights before ship_in_sights_event
	float unknown220;				// the target's radius + trail_offset; never read
	float unknown224;				// (PI / 16) * (PI / 16); never read
	float unknown228;				// 400; never read
	bool turning;					// update_direction
	Vector turn;					// update_direction
	bool facing;					// the ship faces the target (update)
	float unknown240;				// 20; never read
	float catch_up_distance;		// 1500 (init: match.set_catch_up_distance)
};

// BEHAVIOR 6 "Idle".
class IdleBehavior : public Behavior
{
public:
	IdleBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	IdleIdea idle;
};

// BEHAVIOR 8 "Launch": flies out of a dock (DirectiveLaunchOp: the object
// and its dock port): waits, then along the port's three dock hardpoints
// from the inside out - skipping the first leg when it is aligned with the
// path already - and turns round at the end for the docks that need it.
class LaunchBehavior : public Behavior
{
public:
	LaunchBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	// False without the object.
	bool read_dock_path();

	MoveIdea move;
	FaceIdea face;
	int launch_state;				// 1 wait, 2 read the path, 3 choose, 4 first leg, 5 second leg, 6 turn round
	Watcher<IObjRW> base;			// the object the ship launches from (the directive's)
	unsigned int system;			// activate: the id of the system it is in
	unsigned int dock_flags;		// activate: TurnHelper::get_dock_flags of the object
	int port;						// the dock port (the directive's index; -1: none yet, -2: give up)
	bool aligned;					// read_dock_path: the ship lies on the path already
	float wait_time;				// 3.5
	float wait_timer;
	float timer;					// the time since activate
	float max_time;					// init: 15 for the player's ship, else 60
	Vector approach;				// the "hpmount" hardpoint relative to the ship's center, in its frame
	Csys outer;						// the port's third dock hardpoint
	Csys middle;					// the second
	Csys inner;						// the first
	float speed_limit;				// 15
	bool throttle_out;				// read_dock_path: terminal type 1 - half throttle on the way out
	bool turn_round;				// read_dock_path: terminal types 2 - 5
};

// BEHAVIOR 9 "InstantTradeLane": enters a trade lane at once
// (DirectiveInstantTradelaneOp: the ring, the next one, the position):
// IObjInspect::get_lane_start finds the next ring when the directive has
// none, IObjAffect::go_tradelane puts the ship in.
class InstantTradeLaneBehavior : public Behavior, private IObjAffect::RequestCB
{
public:
	InstantTradeLaneBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void notify(const BehaviorEvent& event);
	virtual bool response(unsigned int type, unsigned int response, unsigned int param);

	// Gives the ship's request for the ring up.
	void cancel_request()
	{
		if (requested || granted)
		{
			const unsigned int id = ring->get_id();
			owner->request_cancel(2, id, 0);
			requested = false;
			granted = false;
		}
	}

	int itl_state;					// 0 start, 3 go, 4 in the lane, 5 cancelled, 6 out
	IObjRW* ring;					// the directive's ring
	IObjRW* next_ring;				// the directive's next ring (or get_lane_start's)
	Vector lane_pos;				// get_lane_start
	Vector lane_dir;				// get_lane_start
	bool in_lane;
	bool requested;					// response: a request of the ship is open
	bool granted;					// the lane was granted (or entered without a request): cancel_request gives it up
	float position;					// the directive's (go_tradelane's last argument)
};

// The base of FormationBehavior and FollowBehavior: flies to its leader
// (the formation's or the directive's) - into a trade lane after it, docks
// after it, catches up through the manager's goto behaviour (the player's
// ship), leaves the formation.
class BaseFollowerBehavior : public Behavior
{
public:
	BaseFollowerBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int check(float) = 0;
	virtual int update();
	virtual void frame_update();
	virtual bool set_directive(const pub::AI::BaseOp* op) = 0;

	// Does nothing.
	virtual void update_afterburner(bool on);
	virtual void update_slide_strafe_burst(StrafeDir dir);

	// False.
	virtual bool allow_head_tracking();
	virtual void object_destroyed(unsigned int id);
	virtual void notify(const BehaviorEvent& event);

	// The derived behaviour's flight towards its place by the leader.
	virtual void fly_to_leader() = 0;

	// The place relative to the leader, in world axes.
	virtual Vector get_leader_offset() = 0;

protected:
	// formation_exit_mode.
	void exit_formation(float t);

public:
	Watcher<IObjRW> leader;
	MatchThrottle2Idea match;
	FaceIdea face;
	MoveIdea move;
	BreakAwayIdea break_away;		// formation_exit_mode 3
	AfterburnerIdea afterburner;
	DockBehavior* dock;				// the manager's behaviors[7] (follows the leader into a dock)
	GotoBehavior* go;				// behaviors[2] (catches up with the leader: the player's ship)
	bool left_lane;					// notify: the ship itself left its trade lane
	bool in_lane;					// followed the leader into a trade lane
	bool docking;					// dock is active
	bool catch_up;					// the player's ship: catch up with go
	bool going;						// go is active
	bool finished;					// update: the formation's dock request was taken
	int unknown288;					// activate: 0; never read
	bool keep_throttle;				// the match's keep_throttle (set for a player's ship), restored after the leader stops
	Vector offset;					// the place relative to the leader (get_formation_offset / DirectiveFollowOp)
	int unknown29C;					// deactivate: 0; never read
};

// BEHAVIOR 10 "Formation".
class FormationBehavior : public BaseFollowerBehavior
{
public:
	FormationBehavior(int type);

	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void update_direction(const Vector& dir);
	virtual void fly_to_leader();
	virtual Vector get_leader_offset();

	float distance;					// 200: how far ahead of the formation point the ship looks
	float cruise_distance;			// 500: the same while cruising
	bool turning;					// the player turns (update_direction)
	Vector turn;					// update_direction
};

// BEHAVIOR 11 "Large Ship (move)": keeps a large ship away from the hostile
// ships around it - every few seconds it flies to the far side of their
// center, past the other ships in the way.
class LargeShipBehavior : public Behavior
{
public:
	LargeShipBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();

	float weapon_range;				// 1500; activate: Maneuvers::get_gun_range's average
	MoveIdea move;
	FaceIdea face;
	float move_timer;				// 5 s between new goals
	float hold_timer;				// 30 s at a goal
	Vector goal;
	unsigned char unknown17C[4];	// never used
};

// BEHAVIOR 12 "Cruise". No members of its own.
class CruiseBehavior : public Behavior
{
public:
	CruiseBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state)
	{
		return Behavior::init(owner, mgr, state);
	}

	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual int update();
};

// BEHAVIOR 13 "Strafe": flies at the target and away from it again - runs
// (0) to the target (or its subtarget), turns away at the strafe distance,
// runs away (1) to a point strafe_run_away_distance off its side, comes
// back.
class StrafeBehavior : public Behavior
{
public:
	StrafeBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

protected:
	void set_strafe_state(int new_state, IObjRW* target);

	// A target the ship can strafe: not a small ship itself, the ship a small
	// one, the target slower than 20.
	bool can_strafe(IObjRW* target)
	{
		if (TurnHelper::get_dock_flags(target) & (OBJ_FIGHTER | OBJ_FREIGHTER | OBJ_GUNBOAT))
		{
			return false;
		}
		if (!(state->info.get_type() & (OBJ_FIGHTER | OBJ_FREIGHTER | OBJ_GUNBOAT)))
		{
			return false;
		}
		if (target->get_velocity().magnitude_squared() > 400.0f)
		{
			return false;
		}
		return true;
	}

public:
	float turn_distance;			// activate: the distance turning a quarter circle at full throttle takes
	float unknown030;				// never used
	float run_away_distance;		// strafe_run_away_distance
	Vector run_away_dir;			// activate: the ship's heading; the side the ship runs away to
	float front;					// activate: the z of the ship's archetype extents' first corner (its nose)
	int strafe_state;				// 0 run to the target, 1 run away (2 at first)
	Vector strafe_pos;				// where the ship flies to
	float attack_throttle;			// strafe_attack_throttle
	float turn_throttle;			// strafe_turn_throttle
	int unknown060;					// 2; evaluate: 1; never read
	bool unknown064;				// never read
	int unknown068;					// 999; never read
	int unknown06C;					// 0; never read
	MoveIdea move;
	FaceIdea face;
	AfterburnerIdea afterburner;
};

// BEHAVIOR 14 "Guide": leads a ship to a place (DirectiveGuideOp: a goto and
// a follow directive) - with the manager's goto behaviour towards the goal
// while the guided ship keeps up, with its follow behaviour to wait for it
// otherwise; reports the progress to the content callback
// (lead_object_event).
class GuideBehavior : public Behavior
{
public:
	GuideBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void object_destroyed(unsigned int id);

	virtual IObjRW* get_target()
	{
		return target.get();
	}

	Watcher<IObjRW> target;			// the ship guided (the follow directive's)
	float range;					// DirectiveGuideOp::range: is_reachable's range in evaluate
	bool lead;						// true (DirectiveGuideOp::lead): start leading
	float min_range;				// the goto directive's paceNearDistance
	float max_range;				// the goto directive's paceFarDistance
	float follow_range;				// |the follow offset| + 100 (or the follow distance)
	Vector goal;					// where to lead the ship (the goto directive's position or object)
	float arrive_range;				// the goto directive's range
	float closing;					// how much nearer to the goal the guided ship came in the last period
	float angle;					// the angle between its heading and the goal
	GotoBehavior* go;				// the manager's behaviors[2]
	FollowBehavior* follow;			// the manager's behaviors[17]
	pub::AI::DirectiveGotoOp goto_op;
	pub::AI::DirectiveFollowOp follow_op;
	Watcher<IObjRW> goal_object;	// the goto directive's target
	float period;					// 10 (DirectiveGuideOp::period)
	float period_timer;
	float last_distance;			// the guided ship's distance to the goal at the last period
	float unknown110;				// DirectiveGuideOp::unknownAC as a float; never read
	float min_closing;				// -10 (DirectiveGuideOp::minClosing)
	float max_closing;				// 10 (DirectiveGuideOp::maxClosing)
	float max_angle;				// PI / 8 (DirectiveGuideOp::maxAngle)
	bool leading;					// activate: lead
};

// BEHAVIOR 16 "Loot": picks up loot with the tractor beam
// (PilotState::tractor) - the directive's (DirectiveTractorBeamOp) or the
// nearest one the personality wants (loot_preference) that no other
// looting ship has chosen, while the hold has room.
class LootBehavior : public Behavior
{
public:
	struct Loot
	{
		void clear()
		{
			object = nullptr;
			directed = false;
		}

		Watcher<IObjRW> object;
		bool directed;				// the directive named it
	};

	LootBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	bool has_room();

	// The good is one of the personality's loot goods.
	bool is_wanted(unsigned int good)
	{
		for (int i = 0; i < state->personality.job.wanted_good_count; i++)
		{
			if (state->personality.job.wanted_goods[i] == good)
			{
				return true;
			}
		}
		return false;
	}

	// No other looting ship has chosen it.
	bool is_free(IObjRW* loot);

	// The nearest loot wanted.
	bool find_loot(Loot& loot);

	MoveIdea move;
	FaceIdea face;
	bool has_tractor;				// init: the ship has a tractor beam
	float tractor_range;			// init: 0.75 of the tractor's range
	bool unknown16C;				// true; DirectiveTractorBeamOp::unknown10 when it names no loot; never read
	float unknown170;				// 13; never read
	Loot loot;
};

// BEHAVIOR 17 "Follow".
class FollowBehavior : public BaseFollowerBehavior
{
public:
	FollowBehavior(int type);

	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int check(float);
	virtual bool set_directive(const pub::AI::BaseOp* op);
	virtual void fly_to_leader();
	virtual Vector get_leader_offset();

	float distance;					// 150 (DirectiveFollowOp::distance)
	bool in_range;					// true: the leader is within reach (the follow_event reported)
	float offset_length;			// |offset|
	float unknown2AC;				// 150; never read
	float lead_time;				// 2: the leader's speed times this is added to the look-ahead
	float max_range;				// 400 (DirectiveFollowOp::maxRange)
	float range_margin;				// 100: added to distance for the reach test and follow_event's range
};

// BEHAVIOR 20 "Delay": idles for the directive's delay (DirectiveDelayOp).
class DelayBehavior : public Behavior
{
public:
	DelayBehavior(int type);

	virtual bool init(IObjRW* owner, IBehaviorManager* mgr, PilotState* state);
	virtual void activate();
	virtual void deactivate();
	virtual int evaluate(float);
	virtual int update();
	virtual bool set_directive(const pub::AI::BaseOp* op);

	IdleIdea idle;
	float delay;
	float elapsed;
};

#endif // AIINTERNAL_H
