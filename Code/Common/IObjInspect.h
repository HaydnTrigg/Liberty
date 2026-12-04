#pragma once

#ifndef IOBJINSPECT_H
#define IOBJINSPECT_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * IObjInspect.h
 *
 * The read side of the object interface the server and the AI use to look
 * at objects in space (IObjRW, <Common/IObjRW.h>). Functions that can fail
 * return an int result. The order is that of the vtables (IObjInspectImpl,
 * <Common/IObjInspectImpl.h>, implements it on top of a CObject).
 *
 * Overloaded virtual functions take their vtable slots in reverse order of
 * declaration, so every overload pair below is declared in the opposite
 * order of its slots.
 */

struct IObjRW;
struct CObject;
struct EquipDescVector;
struct EquipStatus;
struct ScanList;

namespace Archetype
{
	struct Equipment;
}

// The direction of a strafe (the enumerators are not known).
enum StrafeDir : int
{
};

// The kind of a dock (Archetype::DockHardpointInfo::type, the docking_sphere
// names; pub::SpaceObj::TerminalInfo::type).
enum TERMINAL_TYPE : int
{
	TERMINAL_NONE = 0,
	TERMINAL_BERTH = 1,					// "berth"
	TERMINAL_UNNAMED_2 = 2,				// no name gives it (the AI docks as at a moor, the content as at a berth)
	TERMINAL_MOOR_SMALL = 3,			// "moor_small"
	TERMINAL_MOOR_MEDIUM = 4,			// "moor_medium"
	TERMINAL_MOOR_LARGE = 5,			// "moor_large"
	TERMINAL_RING = 6,					// "ring", "pad": a docking ring's bay
	TERMINAL_JUMP = 7,					// "jump": jump gates and holes
	TERMINAL_AIRLOCK = 8,				// "airlock": airlock gates
};

// What get_equipment_val asks for (the enumerators are not known).
enum EquipmentValType : int
{
};

namespace IObject
{
	// The engines a movement prediction counts on: the engine, the engine and
	// the thrusters, the nudge force, the cruise engine.
	enum ThrustEquipType : int
	{
		ThrustEquipType_Normal = 1,
		ThrustEquipType_Thruster = 2,
		ThrustEquipType_Nudge = 3,
		ThrustEquipType_Cruise = 4,
	};
}

// The answer of get_equipment_val: one value whose type depends on the
// EquipmentValType (a scanner's or tractor's range is a float, a count an
// int, a state a bool).
struct EquipmentVal
{
	union
	{
		float f;
		int i;
		unsigned int u;
		bool b;
	};
};

struct IObjInspect
{
	// What enumerate_cargo calls for every cargo item (its id, archetype and
	// count) until it answers false.
	struct CargoEnumerator
	{
		virtual bool cargo(const unsigned short& id, const Archetype::Equipment* archetype, unsigned int count) = 0;
	};

	// What enumerate_subtargets calls for every piece of equipment (its id
	// and CEquip type bits) and every collision group (its id and type),
	// each until it answers false.
	struct SubtargetEnumerator
	{
		virtual bool equipment(unsigned short id, unsigned int type) = 0;
		virtual bool collision_group(unsigned short id, unsigned int type) = 0;
	};

	virtual const Vector& get_position() const = 0;
	virtual Vector get_velocity() const = 0;
	virtual Vector get_angular_velocity() const = 0;
	virtual const Matrix& get_orientation() const = 0;
	virtual const Transform& get_transform() const = 0;
	virtual Vector get_center_of_mass() const = 0;
	virtual int get_sub_obj_center_of_mass(unsigned short sub_obj, Vector& center) const = 0;
	virtual INSTANCE_INDEX get_index() const = 0;
	virtual const unsigned int get_id() const = 0;
	virtual int get_good_id(unsigned int& good) const = 0;
	virtual int get_archetype_extents(Vector& min, Vector& max) const = 0;
	virtual int get_physical_radius(float& radius, Vector& center) const = 0;
	virtual float get_mass() const = 0;
	virtual bool is_targetable() const = 0;
	virtual bool is_dying() const = 0;
	virtual int get_status(float& hit_pts) const = 0;
	virtual int get_status(float& hit_pts, float& max_hit_pts) const = 0;
	virtual int get_shield_status(float& health, bool& online) const = 0;
	virtual int get_shield_status(float& health, float& max_health, bool& online) const = 0;
	virtual int get_throttle(float& throttle) const = 0;
	virtual int get_axis_throttle(Vector& throttle) const = 0;
	virtual int get_nudge_vec(Vector& nudge) const = 0;
	virtual int get_strafe_dir(StrafeDir& direction) const = 0;
	virtual int is_cruise_active(bool& active) const = 0;
	virtual int is_cruise_active(bool& active, bool& charging) const = 0;
	virtual int are_thrusters_active(bool& active) const = 0;
	virtual int get_attitude_towards(float& attitude, const IObjInspect* other) const = 0;
	virtual int get_attitude_towards_symmetrical(float& attitude, const IObjInspect* other, float& other_attitude) const = 0;
	virtual int get_reputation(float& feeling, const unsigned int& group) const = 0;
	virtual int get_target(IObjRW*& target) const = 0;
	virtual int get_subtarget(unsigned short& sub_obj) const = 0;
	virtual int get_subtarget_center_of_mass(Vector& center) const = 0;
	virtual int get_rank(unsigned int& rank) const = 0;
	virtual int get_affiliation(unsigned int& group) const = 0;
	virtual int get_type(unsigned int& type) const = 0;
	virtual int get_base(unsigned int& base) const = 0;
	virtual int get_dock_target(unsigned int& target) const = 0;
	virtual int get_power(float& power) const = 0;
	virtual int get_zone_props(unsigned long& properties) const = 0;
	virtual float get_scanner_interference() const = 0;
	virtual int get_hold_left(float& volume) const = 0;
	virtual int enumerate_cargo(CargoEnumerator* enumerator) const = 0;
	virtual int get_data(const void*& data) const = 0;
	virtual int get_formation_offset(Vector& offset) const = 0;
	virtual int get_formation_leader(IObjRW*& leader) const = 0;
	virtual int get_follow_offset(Vector& offset) const = 0;
	virtual int get_follow_leader(IObjRW*& leader) const = 0;
	virtual bool is_player() const = 0;
	virtual int get_hardpoint(const char* name, Vector* position, Matrix* orientation) const = 0;
	virtual bool has_dock_hardpoints() const = 0;
	virtual int get_dock_hardpoints(int index, TERMINAL_TYPE* type, Transform* dock, Transform* approach1,
		Transform* approach2, float* radius) const = 0;
	virtual float get_time_to_accelerate(float from, float to, float drag, IObject::ThrustEquipType thrust) const = 0;
	virtual float get_distance_travelled(float from, float to, float drag, IObject::ThrustEquipType thrust) const = 0;
	virtual float get_projected_throttle(float speed, IObject::ThrustEquipType thrust) const = 0;
	virtual float get_speed(float throttle, IObject::ThrustEquipType thrust) const = 0;
	virtual float get_initial_speed_to_coast_distance(float distance, bool cruise) const = 0;
	virtual float get_time_to_accelerate_angularly(float, float, float, float) const = 0;
	virtual float get_time_to_accelerate_angularly(float, float, float) const = 0;
	virtual float get_angular_distance_travelled(float, float, float, float) const = 0;
	virtual float get_angular_distance_travelled(float, float, float) const = 0;
	virtual float get_angular_speed_XY(float, float) const = 0;
	virtual float get_angular_speed_Z(float) const = 0;
	virtual float get_projected_axis_throttle_XY(float) const = 0;
	virtual float get_projected_axis_throttle_Z(float) const = 0;
	virtual float get_max_bank_angle() const = 0;
	virtual int get_scanlist(const ScanList*& list, unsigned int types, bool all) const = 0;
	virtual int get_tgt_lead_fire_pos(const unsigned short& gun, Vector& position) const = 0;
	virtual int is_pointing_at(bool& pointing, const unsigned short& gun, float tolerance) const = 0;
	virtual int can_point_at(bool& can, const unsigned short& gun, const Vector& position, float tolerance) const = 0;
	virtual int find_equipment(unsigned short* const ids, unsigned int max_ids, unsigned int types) const = 0;
	virtual int get_equipment_status(EquipStatus& status, const unsigned short& id) const = 0;
	virtual int get_equipment_val(EquipmentVal& value, const unsigned short& id, EquipmentValType type, float time) const = 0;
	virtual int scan_cargo(IObjRW* scanner, EquipDescVector& cargo) const = 0;
	virtual int enumerate_subtargets(SubtargetEnumerator* enumerator) const = 0;
	virtual int get_lane_direction(const Transform& transform, bool* forward) const = 0;
	virtual int get_ring_side(const Transform& transform, bool* side) const = 0;
	virtual int traverse_rings(unsigned int& ring, bool forward) const = 0;
	virtual int is_using_tradelane(bool* using_lane) const = 0;
	virtual int get_lane_start(const IObjInspect* lane, const IObjInspect*& start, Vector& position, Vector& direction) const = 0;
	virtual bool generate_follow_offset(const IObjInspect* leader, Transform& offset) const = 0;
	virtual int get_atmosphere_range(float& range) const = 0;
	virtual int get_toughness() const = 0;
	virtual int get_behavior_id() const = 0;
	virtual int get_formation_followers(IObjRW** const followers, unsigned int max_followers) const = 0;
	virtual const CObject* cobject() const = 0;
};

#endif // IOBJINSPECT_H
