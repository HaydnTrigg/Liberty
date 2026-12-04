#pragma once

#ifndef IOBJINSPECTIMPL_H
#define IOBJINSPECTIMPL_H

#include "CBase.h"
#include "Common.h"
#include "IObjRW.h"

/*
 * IObjInspectImpl.h
 *
 * Common.dll's implementation of the read side of the object interface on
 * top of the CObject the CBase part points to. The server's and the client's
 * objects derive from it and implement the write side (IObjAffect)
 * themselves.
 *
 * The members are exported one by one; the destructor is inline (it ends
 * CBase, then the Watchable, which clears its watchers).
 */

struct EquipStatus;
struct EquipmentVal;
class CEquip;

struct IObjInspectImpl : public IObjRW, public CBase
{
	COMMON_DEC IObjInspectImpl();

	virtual ~IObjInspectImpl()
	{
	}

	// IObjInspect
	COMMON_DEC virtual const Vector& get_position() const;
	COMMON_DEC virtual Vector get_velocity() const;
	COMMON_DEC virtual Vector get_angular_velocity() const;
	COMMON_DEC virtual const Matrix& get_orientation() const;
	COMMON_DEC virtual const Transform& get_transform() const;
	COMMON_DEC virtual Vector get_center_of_mass() const;
	COMMON_DEC virtual int get_sub_obj_center_of_mass(unsigned short sub_obj, Vector& center) const;
	COMMON_DEC virtual INSTANCE_INDEX get_index() const;
	COMMON_DEC virtual const unsigned int get_id() const;
	COMMON_DEC virtual int get_good_id(unsigned int& good) const;
	COMMON_DEC virtual int get_archetype_extents(Vector& min, Vector& max) const;
	COMMON_DEC virtual int get_physical_radius(float& radius, Vector& center) const;
	COMMON_DEC virtual float get_mass() const;
	COMMON_DEC virtual bool is_targetable() const;
	COMMON_DEC virtual bool is_dying() const;
	COMMON_DEC virtual int get_status(float& hit_pts) const;
	COMMON_DEC virtual int get_status(float& hit_pts, float& max_hit_pts) const;
	COMMON_DEC virtual int get_shield_status(float& health, bool& online) const;
	COMMON_DEC virtual int get_shield_status(float& health, float& max_health, bool& online) const;
	COMMON_DEC virtual int get_throttle(float& throttle) const;
	COMMON_DEC virtual int get_axis_throttle(Vector& throttle) const;
	COMMON_DEC virtual int get_nudge_vec(Vector& nudge) const;
	COMMON_DEC virtual int get_strafe_dir(StrafeDir& direction) const;
	COMMON_DEC virtual int is_cruise_active(bool& active) const;
	COMMON_DEC virtual int is_cruise_active(bool& active, bool& charging) const;
	COMMON_DEC virtual int are_thrusters_active(bool& active) const;
	COMMON_DEC virtual int get_attitude_towards(float& attitude, const IObjInspect* other) const;
	COMMON_DEC virtual int get_attitude_towards_symmetrical(float& attitude, const IObjInspect* other,
		float& other_attitude) const;
	COMMON_DEC virtual int get_reputation(float& feeling, const unsigned int& group) const;
	COMMON_DEC virtual int get_target(IObjRW*& target) const;
	COMMON_DEC virtual int get_subtarget(unsigned short& sub_obj) const;
	COMMON_DEC virtual int get_subtarget_center_of_mass(Vector& center) const;
	COMMON_DEC virtual int get_rank(unsigned int& rank) const;
	COMMON_DEC virtual int get_affiliation(unsigned int& group) const;
	COMMON_DEC virtual int get_type(unsigned int& type) const;
	COMMON_DEC virtual int get_base(unsigned int& base) const;
	COMMON_DEC virtual int get_dock_target(unsigned int& target) const;
	COMMON_DEC virtual int get_power(float& power) const;
	COMMON_DEC virtual int get_zone_props(unsigned long& properties) const;
	COMMON_DEC virtual float get_scanner_interference() const;
	COMMON_DEC virtual int get_hold_left(float& volume) const;
	COMMON_DEC virtual int enumerate_cargo(CargoEnumerator* enumerator) const;
	COMMON_DEC virtual int get_data(const void*& data) const;
	COMMON_DEC virtual int get_formation_offset(Vector& offset) const;
	COMMON_DEC virtual int get_formation_leader(IObjRW*& leader) const;
	COMMON_DEC virtual int get_follow_offset(Vector& offset) const;
	COMMON_DEC virtual int get_follow_leader(IObjRW*& leader) const;
	COMMON_DEC virtual bool is_player() const;
	COMMON_DEC virtual int get_hardpoint(const char* name, Vector* position, Matrix* orientation) const;
	COMMON_DEC virtual bool has_dock_hardpoints() const;
	COMMON_DEC virtual int get_dock_hardpoints(int index, TERMINAL_TYPE* type, Transform* dock, Transform* approach1,
		Transform* approach2, float* radius) const;
	COMMON_DEC virtual float get_time_to_accelerate(float from, float to, float drag,
		IObject::ThrustEquipType thrust) const;
	COMMON_DEC virtual float get_distance_travelled(float from, float to, float drag,
		IObject::ThrustEquipType thrust) const;
	COMMON_DEC virtual float get_projected_throttle(float speed, IObject::ThrustEquipType thrust) const;
	COMMON_DEC virtual float get_speed(float throttle, IObject::ThrustEquipType thrust) const;
	COMMON_DEC virtual float get_initial_speed_to_coast_distance(float distance, bool cruise) const;
	COMMON_DEC virtual float get_time_to_accelerate_angularly(float, float, float, float) const;
	COMMON_DEC virtual float get_time_to_accelerate_angularly(float, float, float) const;
	COMMON_DEC virtual float get_angular_distance_travelled(float, float, float, float) const;
	COMMON_DEC virtual float get_angular_distance_travelled(float, float, float) const;
	COMMON_DEC virtual float get_angular_speed_XY(float, float) const;
	COMMON_DEC virtual float get_angular_speed_Z(float) const;
	COMMON_DEC virtual float get_projected_axis_throttle_XY(float) const;
	COMMON_DEC virtual float get_projected_axis_throttle_Z(float) const;
	COMMON_DEC virtual float get_max_bank_angle() const;
	COMMON_DEC virtual int get_scanlist(const ScanList*& list, unsigned int types, bool all) const;
	COMMON_DEC virtual int get_tgt_lead_fire_pos(const unsigned short& gun, Vector& position) const;
	COMMON_DEC virtual int is_pointing_at(bool& pointing, const unsigned short& gun, float tolerance) const;
	COMMON_DEC virtual int can_point_at(bool& can, const unsigned short& gun, const Vector& position,
		float tolerance) const;
	COMMON_DEC virtual int find_equipment(unsigned short* const ids, unsigned int max_ids, unsigned int types) const;
	COMMON_DEC virtual int get_equipment_status(EquipStatus& status, const unsigned short& id) const;
	COMMON_DEC virtual int get_equipment_val(EquipmentVal& value, const unsigned short& id, EquipmentValType type,
		float time) const;
	COMMON_DEC virtual int scan_cargo(IObjRW* scanner, EquipDescVector& cargo) const;
	COMMON_DEC virtual int enumerate_subtargets(SubtargetEnumerator* enumerator) const;
	COMMON_DEC virtual int get_lane_direction(const Transform& transform, bool* forward) const;
	COMMON_DEC virtual int get_ring_side(const Transform& transform, bool* side) const;
	COMMON_DEC virtual int traverse_rings(unsigned int& ring, bool forward) const;
	COMMON_DEC virtual int is_using_tradelane(bool* using_lane) const;
	COMMON_DEC virtual int get_lane_start(const IObjInspect* lane, const IObjInspect*& start, Vector& position,
		Vector& direction) const;
	COMMON_DEC virtual bool generate_follow_offset(const IObjInspect* leader, Transform& offset) const;
	COMMON_DEC virtual int get_atmosphere_range(float& range) const;
	COMMON_DEC virtual int get_toughness() const;
	COMMON_DEC virtual int get_behavior_id() const;
	COMMON_DEC virtual int get_formation_followers(IObjRW** const followers, unsigned int max_followers) const;
	COMMON_DEC virtual const CObject* cobject() const;

private:
	COMMON_DEC int find_equipment(const CEquip*& equipment, const unsigned short& id) const;
};

#endif // IOBJINSPECTIMPL_H
