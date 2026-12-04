#pragma once

#ifndef CSHIP_H
#define CSHIP_H

#include <vector>

#include <x86math/3dMath.h>

#include "ActionDB.h"
#include "Archetype.h"
#include "BaseWatcher.h"
#include "CBase.h"
#include "CEqObj.h"
#include "CNudgeEngine.h"
#include "CSteering.h"
#include "CStrafeEngine.h"
#include "Common.h"
#include "ContinualAnimHandle.h"
#include "IObjAffect.h"
#include "IObjInspect.h"
#include "IObjRW.h"
#include "PhySys.h"
#include "ShipGunStats.h"

/*
 * CShip.h
 *
 * A ship: a CEqObj that steers itself (its steering, nudge and strafe
 * controllers; a private PhySys::Controller at +0x1A4), with a throttle, a
 * target, a formation (leader and followers), the ships that follow it, a
 * cargo bay that opens, trade lanes, and the player group of its pilot.
 *
 * The watchers watch an IObjRW through its Watchable (8 into it).
 */

struct CSolar;
struct IObjInspect;
class CEquip;
class Transform;

namespace Archetype
{
	struct Equipment;
	struct Ship;
}

// The state of a ship's cargo bay (get_bay_state).
enum BayState : int
{
	BAY_CLOSED = 0,
	BAY_CLOSING = 1,
	BAY_OPEN = 2,
	BAY_OPENING = 3,
};

struct COMMON_DEC CShip : public CEqObj, private PhySys::Controller
{
	// What a CShip is made with: CEqObj's parameters and a few of its own.
	struct CreateParms : public CEqObj::CreateParms
	{
		CreateParms() : unknownE8(0), groupName(0), rank(0), usingTradelane(false)
		{
		}

		unsigned short name[24];			// the player's name (UTF-16)
		unsigned int unknownE8;
		unsigned int groupName;				// init: CShip::groupName
		unsigned int rank;					// init: Reputation::Vibe::SetRank
		bool usingTradelane;				// init: CShip::usingTradelane
	};

	virtual void init(const CreateParms& parms);

	CShip();
	virtual ~CShip();

	bool is_player() const
	{
		return player;
	}

	BayState get_bay_state() const
	{
		return bayState;
	}

	float get_throttle() const
	{
		return throttle;
	}

	const Vector& get_axis_throttle() const
	{
		return steering.GetAxisThrottle();
	}

	void set_axis_throttle(const Vector& v)
	{
		steering.SetAxisThrottle(v);
	}

	void set_angular_drag_factor(float factor)
	{
		angularDragFactor = factor;
	}

	float get_max_bank_angle() const
	{
		return shiparch()->maxBankAngle;
	}

	void VerifyTarget();

	float get_thrust_power() const
	{
		return thrustPower;
	}

	void set_thrust_power(float power)
	{
		thrustPower = power;
	}

	float get_max_thrust_power() const
	{
		return maxThrustPower;
	}

	float get_thrust_power_ratio() const
	{
		if (maxThrustPower <= 0.0f)
		{
			return 0.0f;
		}

		return thrustPower / maxThrustPower;
	}

	void set_gun_stats_dirty()
	{
		gunStatsDirty = true;
	}

	FORMATION_RTYPE add_follow_follower(IObjRW* follower);
	FORMATION_RTYPE add_formation_follower(IObjRW* follower);
	void airlock_in(const Vector& position, const Matrix& orientation);
	bool any_thrusters_on() const;
	bool check_formation_follower_status(float delta);
	float close_bay();
	virtual void disable_controllers();
	virtual void enable_controllers();
	virtual void flush_animations();
	bool generate_follow_offset(const IObjInspect* leader, Transform& offset) const;
	int get_ammo_capacity_remaining(unsigned int arch_id) const;
	int get_ammo_capacity_remaining(const Archetype::Equipment* equipment) const;
	float get_angular_distance_travelled(float, float, float) const;
	float get_angular_distance_travelled(float, float, float, float) const;
	Vector get_angular_drag() const;
	float get_angular_speed_XY(float, float) const;
	float get_angular_speed_Z(float) const;
	float get_cargo_hold_remaining() const;
	float get_distance_travelled(float, float, float, IObject::ThrustEquipType) const;
	bool get_farthest_active_gun_range(float& range) const;
	IObjRW* get_follow_leader();
	const Vector& get_follow_offset();
	int get_formation_follower_count();
	int get_formation_followers(IObjRW** const followers, unsigned int count);
	unsigned int get_group_name() const;
	const ShipGunStats& get_gun_stats() const;
	float get_initial_speed_to_coast_distance(float, bool) const;
	float get_linear_drag() const;
	virtual unsigned int get_name() const;
	Vector get_nudge_vec() const;
	const unsigned short* get_pilot_name() const;
	float get_projected_axis_throttle_XY(float) const;
	float get_projected_axis_throttle_Z(float) const;
	float get_projected_throttle(float, IObject::ThrustEquipType) const;
	INSTANCE_INDEX get_renderable_subtarget() const;
	int get_repair_kit_capacity_remaining() const;
	int get_shield_battery_capacity_remaining() const;
	int get_space_for_cargo_type(const Archetype::Equipment* equipment) const;
	float get_speed(float, IObject::ThrustEquipType) const;
	int get_status(char* buffer, int size) const;
	StrafeDir get_strafe_dir() const;
	unsigned short get_sub_target() const;
	IObjRW* get_target() const;
	int get_targeted_enemy_count();
	bool get_tgt_lead_fire_pos(Vector& position) const;
	bool get_tgt_lead_fire_pos(const IObjInspect* target, Vector& position) const;
	float get_time_to_accelerate(float, float, float, IObject::ThrustEquipType) const;
	float get_time_to_accelerate_angularly(float, float, float) const;
	float get_time_to_accelerate_angularly(float, float, float, float) const;
	unsigned int get_tradelane_entrance_ring();
	unsigned int get_tradelane_exit_ring();
	float get_tradelane_speed();
	int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, IObjRW* self, bool instant, float position);
	bool is_cruise_active() const;
	bool is_enemy(IObjInspect* object);
	bool is_jumping() const;
	bool is_launching() const;
	bool is_using_tradelane() const;
	void jump_in(IObjRW* gate, const Vector& position, const Matrix& orientation, float delay);
	void launch(IObjRW* dock, CEqObj* base, int index);
	bool leaving_system_update(unsigned int& system);
	IObjRW* next_enemy();
	IObjRW* next_target(bool forward);
	void notify_set_target(CShip* ship, bool targeting);
	float open_bay();
	IObjRW* previous_enemy();
	FORMATION_RTYPE remove_follow_follower(IObjRW* follower);
	FORMATION_RTYPE remove_formation_follower(IObjRW* follower);
	void request_exit_tradelane();
	void set_follow_leader(IObjRW* leader);
	void set_follow_offset(const Vector& offset);
	void set_nudge_vec(const Vector& nudge);
	void set_strafe_dir(StrafeDir direction);
	void set_sub_target(unsigned short sub_obj);
	void set_target(IObjRW* target);
	void set_throttle(float throttle);
	void set_tradelane_speed(float speed);

	const Archetype::Ship* shiparch() const
	{
		return static_cast<const Archetype::Ship*>(archetype);
	}

	void stop_tradelane();
	virtual int update(float delta, unsigned int flags);
	void use_tradelane(bool on);

	// How long jettisoned cargo is kept clear of the ship's collisions.
	static const float JETTISON_CLEARANCE_TIME;

protected:
	virtual CEquip* alloc_equip(unsigned short id, Archetype::Equipment* archetype, bool temporary);
	virtual void init_physics(const Vector& velocity, const Vector& angular_velocity);

private:
	void collect_angular_force_components(unsigned int, float, float&, float&) const;
	void collect_force_components(float, IObject::ThrustEquipType, float&, float&) const;

	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores)
	{
	}

	float get_distance_travelled(float, float, float, float, float) const;
	float get_initial_speed_to_coast_distance(float, float, float) const;
	float get_time_to_accelerate(float, float, float, float, float) const;
	void recalculate_formation_speed();

public:
	static CShip* cast(CObject* object)
	{
		return object != nullptr && (object->objectClass & CSHIP_OBJECT) == CSHIP_OBJECT ? static_cast<CShip*>(object) : nullptr;
	}

	static CShip* cast(CBase* base)
	{
		return base != nullptr ? cast(base->cobj) : nullptr;
	}

	unsigned int groupID;					// the player group of the pilot (0: none)
	Watcher<IObjRW> formationLeader;
	Vector formationOffset;
	float formationSpeed;					// the slowest follower's full-throttle speed (1e8 without); written, never read
	std::vector<Watcher<IObjRW>> formationFollowers;
	Watcher<IObjRW> followLeader;
	Vector followOffset;
	std::vector<Watcher<IObjRW>> followers;
	std::vector<Watcher<CShip>> targetedBy;	// the ships that target it
	bool launchClear;						// single player: clear of the dock it launched from
	CSolar* atmosphereSolar;				// the solar whose atmosphere the ship is in
	unsigned int groupName;					// 0: the affiliation's name
	Watcher<IObjRW> target;
	unsigned short subTarget;				// SUBOBJ_ID_NONE: the target itself
	ContinualAnimHandle bayAnimation;		// the bay's animation script (-1: none)
	CSteering steering;
	CNudgeEngine nudgeEngine;
	CStrafeEngine strafeEngine;
	float throttle;
	float thrustPower;
	float maxThrustPower;
	unsigned int bayOpenCount;				// the open_bay calls not closed yet (close_bay counts down)
	BayState bayState;
	ActionDB actions;						// is_launching / is_jumping look for "launch" / "jumpin"
	float tradelaneSpeed;
	bool usingTradelane;
	bool player;
	float angularDragFactor;				// 1
	bool gunStatsDirty;						// get_gun_stats recomputes gunStats while it is set
	ShipGunStats gunStats;
};

#endif // CSHIP_H
