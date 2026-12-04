#include <float.h>
#include <math.h>
#include <stdlib.h>

#include <algorithm>

#include <x86math/3dMath.h>

#include <Common/Archetype.h>
#include <Common/CELauncher.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjDB.h>
#include <Common/IObjRW.h>
#include <Common/PathfindManager.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/ScanList.h>
#include <Common/SubObjectID.h>
#include <Common/ThrustManager.h>
#include <Common/Universe.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"
#include "AiMisc.h"
#include "BehaviorEvents.h"

/*
 * PilotState.cpp
 *
 * The parts of an AI pilot (PilotState, what an IBehaviorManager keeps of
 * its ship): the engines (ThrustManager), the surroundings (the scanned
 * ships, the damage taken, the missiles), the weapons (Maneuvers), the
 * countermeasures, the formation, the tractor beam and the repairs
 * (RepairManager with its PotionHelpers). TargetManager.cpp has the target
 * choice.
 */

namespace
{
	// The attitude below which a ship that chases this one counts for
	// get_closest_trailing_ship.
	const float TRAILING_ATTITUDE = -0.2f;

	// The cruise engine's throttle limit.
	const float CRUISE_THROTTLE_MAX = 1.2f;

	// The turrets choose their targets once per period.
	const float TURRET_PERIOD = 1.0f;

	// A gun's line of fire to a target is checked again after a second and
	// forgotten after ten.
	const float SLOT_CHECK_TIME = 1.0f;
	const float SLOT_LIFETIME = 10.0f;

	// The repair kits and shield batteries are counted every three seconds.
	const float CARGO_CHECK_TIME = 3.0f;

	// How fast ramp_nudge_vec grows the nudge.
	const float NUDGE_GAIN = 1.5f;

	// The angle within which a gun points at its target.
	const float POINTING_TOLERANCE = PI / 60.0f;

	// The object types the surroundings look at.
	const unsigned int SCAN_TYPES = 0x7FFDFF;
	const unsigned int OBSTACLE_TYPES = 0x207F8010;

	// The launcher (gun, missile, mine) of a ship by its id.
	const CELauncher* find_launcher(IObjRW* ship, unsigned short id)
	{
		CEqObj* eqobj = CEqObj::cast(const_cast<CObject*>(ship->cobject()));
		return CELauncher::cast(eqobj->equipManager.FindByID(id));
	}

	// The pilot whose personality a ship uses: the formation leader's when
	// the personality says the leader makes it tougher (and 'state' is told).
	PilotState* get_personality_source(PilotState* state)
	{
		if (!state->info.is_player() && state->personality.formation.leader_makes_me_tougher)
		{
			if (IObjRW* leader = state->formation.get_leader())
			{
				if (CEqObj* eqobj = CEqObj::cast(const_cast<CObject*>(leader->cobject())))
				{
					if (IBehaviorManager* manager = eqobj->get_behavior_interface())
					{
						state->tougher = true;
						return GetPilotState(manager);
					}
				}
			}
		}
		return state;
	}
}

// SystemManager

void SystemManager::set_maneuvers_enabled(bool enabled)
{
	static_cast<PilotState*>(this)->maneuvers.enabled = enabled;
}

TargetManager& SystemManager::get_target_manager()
{
	return static_cast<PilotState*>(this)->targets;
}

// PilotState

PilotState::PilotState()
{
	ship = nullptr;
	manager = nullptr;
	db = nullptr;
	tougher = false;
}

bool PilotState::init(IObjRW* obj, IBehaviorManager* m)
{
	ship = obj;
	manager = m;
	id = ship.get()->get_id();
	surroundings.init(this);
	if (ship.get())
	{
		info.set(ship.get(), ship.get());
	}
	thrust.init(this);
	maneuvers.init(this);
	formation.init(this);
	targets.init(this);
	tractor.init(this);
	repair.init(this);
	countermeasures.init(this);
	return true;
}

void PilotState::update(float dt)
{
	if (ship.get())
	{
		info.set(ship.get(), ship.get());
	}
	surroundings.invalidate();
	targets.update(dt);
	maneuvers.update(dt);
	countermeasures.update(dt);
	thrust.update();
	surroundings.update(dt);
	tractor.update(dt);
	repair.update(dt);
	formation.update(dt);

	// Without its leader the ship is on its own personality again.
	if (tougher && !info.is_player() && personality.formation.leader_makes_me_tougher && !formation.get_leader())
	{
		tougher = false;
		personality.formation.leader_makes_me_tougher = false;
		update_personality();
	}
}

void PilotState::set_db(IObjDB* d)
{
	db = d;
	surroundings.set_db(d);
	targets.set_db(d);
}

void PilotState::update_personality()
{
	maneuvers.set_personality();
	surroundings.set_personality();
	repair.set_personality();
	formation.update_personality();
}

void PilotState::object_destroyed(unsigned int object)
{
	formation.object_destroyed(object);
}

bool DamageTrigger::update(float dt, float damage)
{
	if (damage > 0.0f && damage > threshold)
	{
		active = true;
	}
	if (active)
	{
		elapsed += dt;
		if (elapsed <= duration)
		{
			return true;
		}
		elapsed = 0.0f;
		active = false;
	}
	return false;
}

void ShipInfo::get_attitude(float& mine, float& theirs)
{
	if (!attitude_valid)
	{
		attitude = 0.0f;
		their_attitude = 0.0f;
		if (!observer || !ship || observer->get_attitude_towards_symmetrical(attitude, ship, their_attitude) != 0)
		{
			attitude = 0.0f;
			their_attitude = 0.0f;
		}
		attitude_valid = true;
	}
	mine = attitude;
	theirs = their_attitude;
}

// Surroundings

Surroundings::Surroundings() : scanlist_held(false)
{
	state = nullptr;
	db = nullptr;
	damage = 0.0f;
	max_hit_points = 0.0f;
	damage_fade = 0.5f;
	missile_time = FLT_MAX;
}

bool Surroundings::init(PilotState* s)
{
	if (!s || !s->ship.get())
	{
		return false;
	}
	state = s;
	if (state->ship.get()->find_equipment(&scanner, 1, 0x80000) != 0)
	{
		return false;
	}

	float hit_pts = 0.0f;
	float max_hit_pts = 0.0f;
	state->ship.get()->get_status(hit_pts, max_hit_pts);
	float max_shield = 0.0f;
	bool up = false;
	state->ship.get()->get_shield_status(hit_pts, max_shield, up);
	ships_valid = false;
	scanlist_held = false;
	max_hit_points = max_shield + max_hit_pts;
	return true;
}

void Surroundings::set_db(IObjDB* d)
{
	db = d;
	if (state->ship.get() && d)
	{
		invalidate();
	}
}

// The closest missile flying at the ship within evade_missile_distance, and
// the time until it hits.
void Surroundings::update_missiles(float)
{
	missile = nullptr;
	bool found = false;
	float best = FLT_MAX;
	Vector velocity;

	auto it = missiles.begin();
	while (it != missiles.end())
	{
		IObjRW* m = it->get();
		if (!m)
		{
			it = missiles.erase(it);
			continue;
		}
		const Vector to = state->info.get_center() - m->get_position();
		if (dot_product(to, m->get_velocity()) > 0.0f)
		{
			const float distance = to.magnitude();
			if (distance < state->personality.missile_reaction.evade_missile_distance && distance < best)
			{
				best = distance;
				velocity = m->get_velocity();
				missile = m;
				found = true;
			}
		}
		++it;
	}

	if (found)
	{
		const Vector own_dir = normalized(state->info.get_velocity());
		const Vector missile_dir = normalized(velocity);
		const float cosine = TurnHelper::clamped_dot(own_dir, missile_dir);
		const float time = best / (velocity.magnitude() - state->info.get_velocity().magnitude() * cosine);
		if (time < missile_time && time > 0.0f)
		{
			missile_time = time;
		}
	}
	else
	{
		missile_time = FLT_MAX;
	}
}

// The damage reactions, and the damage fading by damage_fade of the hit
// points per second.
void Surroundings::update(float dt)
{
	update_missiles(dt);
	evade_break.update(dt, damage);
	evade_dodge_more.update(dt, damage);
	brake_reverse.update(dt, damage);
	engine_kill_face.update(dt, damage);
	afterburner.update(dt, damage);
	roll.update(dt, damage);
	fire_guns.update(dt, damage);
	drop_mines.update(dt, damage);
	fire_missiles.update(dt, damage);
	break_formation.update(dt, damage);
	break_apart_formation.update(dt, damage);
	if (damage > 0.0f)
	{
		damage -= damage_fade * max_hit_points * dt;
		if (damage < 0.0f)
		{
			damage = 0.0f;
		}
	}
}

bool Surroundings::set_personality()
{
	if (state)
	{
		const pub::AI::Personality& p = state->personality;
		evade_break.set(p.damage_reaction.evade_break_damage_trigger_percent * max_hit_points, 1.0f);
		evade_dodge_more.set(p.damage_reaction.evade_dodge_more_damage_trigger_percent * max_hit_points, 1.0f);
		brake_reverse.set(p.damage_reaction.brake_reverse_damage_trigger_percent * max_hit_points, 1.0f);
		engine_kill_face.set(p.damage_reaction.engine_kill_face_damage_trigger_percent * max_hit_points,
			p.damage_reaction.engine_kill_face_damage_trigger_time);
		afterburner.set(p.damage_reaction.afterburner_damage_trigger_percent * max_hit_points,
			p.damage_reaction.afterburner_damage_trigger_time);
		roll.set(p.damage_reaction.roll_damage_trigger_percent * max_hit_points, p.damage_reaction.roll_damage_trigger_time);
		fire_guns.set(p.damage_reaction.fire_guns_damage_trigger_percent * max_hit_points,
			p.damage_reaction.fire_guns_damage_trigger_time);
		drop_mines.set(p.damage_reaction.drop_mines_damage_trigger_percent * max_hit_points,
			p.damage_reaction.drop_mines_damage_trigger_time);
		fire_missiles.set(p.damage_reaction.fire_missiles_damage_trigger_percent * max_hit_points,
			p.damage_reaction.fire_missiles_damage_trigger_time);
		break_formation.set(p.formation.break_formation_damage_trigger_percent * max_hit_points,
			p.formation.break_formation_damage_trigger_time);
		break_apart_formation.set(p.formation.break_apart_formation_damage_trigger_percent * max_hit_points,
			p.formation.break_apart_formation_damage_trigger_time);
	}
	return true;
}

// The base obj docks with, when obj is a docking ring or the like (dock
// flags 1 / 2): the object of type 0x20 whose dock target is obj's base.
IObjRW* Surroundings::get_dock_parent(IObjRW* obj)
{
	if (!obj || !(TurnHelper::get_dock_flags(obj) & 3))
	{
		return nullptr;
	}

	unsigned int base = 0;
	obj->get_base(base);
	IObjDB::Iterator it;
	it.list = nullptr;
	it.node = nullptr;
	it.types = 0x20;
	for (IObjRW* parent = db->traverse(it); parent; parent = db->traverse(it))
	{
		unsigned int target = 0;
		parent->get_dock_target(target);
		if (target == base)
		{
			return parent;
		}
	}
	return nullptr;
}

IObjRW* Surroundings::find(const unsigned int& object)
{
	if (object && db)
	{
		IObjRW* obj = db->find_object(object);
		if (obj && obj->get_id() == object)
		{
			return obj;
		}
	}
	return nullptr;
}

bool Surroundings::get_scanlist(const ScanList*& list, unsigned int types)
{
	if (!state->ship.get())
	{
		return false;
	}
	EquipStatus status;
	state->ship.get()->get_equipment_status(status, scanner);
	if (status.destroyed)
	{
		return false;
	}
	return state->ship.get()->get_scanlist(list, types, scanlist_held) == 0;
}

// While the list is held (scanlist_held, IBehaviorManager::update) it is
// collected once per frame, else at every call.
std::vector<ShipInfo>& Surroundings::get_ships()
{
	if (!scanlist_held)
	{
		ships.clear();
	}
	if (!ships_valid || !scanlist_held)
	{
		ships_valid = true;
		const ScanList* list = nullptr;
		if (get_scanlist(list, SCAN_TYPES))
		{
			ships.reserve(list->count);
			for (int i = 0; i < list->count; i++)
			{
				if (IObjRW* obj = list->list[i].get())
				{
					ShipInfo info(state->ship.get(), obj);
					if (info.get_type() & SCAN_TYPES)
					{
						ships.push_back(info);
					}
				}
			}
		}
	}
	return ships;
}

void Surroundings::invalidate()
{
	ships_valid = false;
	ships.clear();
}

// The distance to the closest ship that chases this one: a ship of types
// 0x7F0000, not a player's, its target this ship, closing in and hostile.
float Surroundings::get_closest_trailing_ship()
{
	float closest = FLT_MAX;
	for (ShipInfo& other : state->surroundings.get_ships())
	{
		if (!(other.get_type() & 0x7F0000) || other.is_player())
		{
			continue;
		}
		IObjRW* target = other.get_target();
		if (target && target->get_id() == state->info.get_id() && TurnHelper::is_closing(&other, &state->info, 0.0f) &&
			other.get_my_attitude() <= TRAILING_ATTITUDE)
		{
			closest = (std::min)(closest, fast_length(other.get_center() - state->info.get_center()));
		}
	}
	return closest;
}

// The nearest object of 'types' ahead of the ship that it would hit within
// the time it needs to stop (and 6 seconds more): the ships of its own
// formation and the objects of type 0x20000000 by their boxes (the ship's
// grown by half), the others as moving spheres; not 'ignore'.
IObjRW* Surroundings::find_obstacle(unsigned int ignore, unsigned int types)
{
	const float speed = state->info.get_speed();
	if (speed < 5.0f)
	{
		return nullptr;
	}

	IObjRW* obstacle = nullptr;
	float closest = 1.0e12f;
	const Transform& xform = state->info.get_transform();
	const Vector& position = xform.get_position();
	const float radius = state->info.get_radius();
	const Vector forward = TurnHelper::get_heading(state->ship.get());
	if (TurnHelper::get_speed(state->ship.get(), 1.0f, IObject::ThrustEquipType_Nudge) * 0.5f <= 1.0f)
	{
		return nullptr;
	}

	const float time = TurnHelper::get_acceleration_distance(state->ship.get(), 0.0f, IObject::ThrustEquipType_Nudge) / speed + 6.0f;
	const float range = time * speed;
	const float range_squared = range * range;

	// (As shipped the box is left unset when the ship has no extents; the
	// port starts it at zero.)
	BoxExtents box = {};
	Vector lo, hi;
	if (state->ship.get()->get_archetype_extents(lo, hi) == 0)
	{
		box.x0 = lo.x * 1.5f;
		box.y0 = lo.y * 1.5f;
		box.z0 = lo.z * 1.5f;
		box.x1 = hi.x * 1.5f;
		box.y1 = hi.y * 1.5f;
		box.z1 = hi.z * 1.5f;
	}

	IObjRW* leader = nullptr;
	state->ship.get()->get_formation_leader(leader);
	const ScanList* list = nullptr;
	get_scanlist(list, OBSTACLE_TYPES);
	if (!list)
	{
		return nullptr;
	}

	for (int i = 0; i < list->count; i++)
	{
		if (!list->list[i].get())
		{
			continue;
		}

		ShipInfo other(state->ship.get(), list->list[i].get());
		if (!(other.get_type() & types))
		{
			continue;
		}
		const Vector to = other.get_center() - position;
		if (dot_product(to, forward) < 0.0f || to.magnitude_squared() > range_squared || other.get_id() == ignore ||
			other.get_id() == state->info.get_id())
		{
			continue;
		}
		if (!(other.get_type() & OBSTACLE_TYPES) || other.get_radius() > 1000.0f)
		{
			continue;
		}

		float t = time;
		bool boxes = (other.get_type() & 0x20000000) != 0;
		IObjRW* other_leader = nullptr;
		other.get_ship()->get_formation_leader(other_leader);
		if (other_leader && leader && other_leader->get_id() == leader->get_id())
		{
			boxes = true;
			t = 0.3f;
		}

		// Both moved on by t: the boxes stretched forwards, the spheres swept.
		const Vector center = other.get_center();
		const float ahead = t * speed;
		const float other_ahead = other.get_speed() * t;
		bool hit = false;
		if (boxes)
		{
			Vector other_lo, other_hi;
			if (other.get_ship()->get_archetype_extents(other_lo, other_hi) != 0)
			{
				continue;
			}
			BoxExtents swept = box;
			swept.z0 -= ahead;
			BoxExtents other_box;
			other_box.x0 = other_lo.x;
			other_box.y0 = other_lo.y;
			other_box.z0 = other_lo.z - other_ahead;
			other_box.x1 = other_hi.x;
			other_box.y1 = other_hi.y;
			other_box.z1 = other_hi.z;
			hit = boxes_collide(xform, swept, other.get_transform(), other_box) == 1;
		}
		else
		{
			float when = 0.0f;
			const float other_radius = TurnHelper::get_radius(&other);
			const Vector other_end = center + other.get_heading() * other_ahead;
			const Vector end = forward * ahead + position;
			hit = TurnHelper::get_collision_time(radius, position, end, other_radius, center, other_end, when);
		}

		if (hit)
		{
			const float distance = fast_length(center - position);
			if (distance < closest)
			{
				closest = distance;
				obstacle = other.get_ship();
			}
		}
	}
	return obstacle;
}

// The nearest hostile ship (within 'range' of the surface; any distance for
// a negative range) under 100000.
IObjRW* Surroundings::find_threat(float range)
{
	IObjRW* threat = nullptr;
	float closest = 100000.0f;
	const Vector position = TurnHelper::get_center(state->ship.get());
	for (ShipInfo& other : get_ships())
	{
		if (!(other.get_type() & 0x7F0000))
		{
			continue;
		}
		if (other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION &&
			(range < 0.0f || TurnHelper::get_distance(&state->info, &other) < range))
		{
			const float distance = TurnHelper::get_distance(position, other.get_center());
			if (distance < closest)
			{
				closest = distance;
				threat = other.ship;
			}
		}
	}
	return threat;
}

// A hostile ship behind this one within range, moving, heading the same way,
// and this ship within 'angle' of its heading.
bool Surroundings::is_enemy_behind(float angle, float range)
{
	for (ShipInfo& other : get_ships())
	{
		if (!(other.get_type() & 0x7F0000))
		{
			continue;
		}
		const Vector to = state->info.get_center() - other.get_center();
		const float along = dot_product(to, state->info.get_heading());
		if (along > 0.0f && to.magnitude_squared() < range * range && other.get_velocity().magnitude_squared() > 100.0f &&
			dot_product(other.get_heading(), state->info.get_heading()) > 0.95f &&
			other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION)
		{
			const float cosine = (std::min)(along / to.magnitude(), 1.0f);
			if (acosf(cosine) <= angle)
			{
				return true;
			}
		}
	}
	return false;
}

// Damage of the types 2 - 7 to the ship itself.
void Surroundings::on_damage(const DamageEvent* event)
{
	if (event && event->ship == state->info.get_id() && event->type >= 2 && event->type <= 7)
	{
		damage += event->amount;
	}
}

void Surroundings::add_missile(const MissileEvent* event)
{
	if (event)
	{
		missiles.push_back(Watcher<IObjRW>(db->find_object(event->missile)));
	}
}

void Surroundings::object_added(unsigned int)
{
}

bool Surroundings::evade_break_active()
{
	return evade_break.active;
}

bool Surroundings::evade_dodge_more_active()
{
	return evade_dodge_more.active;
}

bool Surroundings::engine_kill_face_active()
{
	return engine_kill_face.active;
}

bool Surroundings::roll_active()
{
	return roll.active;
}

bool Surroundings::afterburner_active()
{
	return afterburner.active;
}

bool Surroundings::brake_reverse_active()
{
	return brake_reverse.active;
}

bool Surroundings::is_missile_near()
{
	return missile_time > 0.0f && (is_missile_break_time() || is_missile_slide_time() || is_missile_afterburn_time());
}

bool Surroundings::is_missile_break_time()
{
	return missile_time > 0.0f && missile_time <= state->personality.missile_reaction.evade_break_missile_reaction_time;
}

bool Surroundings::is_missile_slide_time()
{
	return missile_time > 0.0f && missile_time <= state->personality.missile_reaction.evade_slide_missile_reaction_time;
}

bool Surroundings::is_missile_afterburn_time()
{
	return missile_time > 0.0f && missile_time <= state->personality.missile_reaction.evade_afterburn_missile_reaction_time;
}

bool Surroundings::is_missile_break_formation_time()
{
	return missile_time > 0.0f && missile_time <= state->personality.formation.break_formation_missile_reaction_time;
}

bool Surroundings::is_missile_break_apart_formation_time()
{
	return missile_time > 0.0f && missile_time <= state->personality.formation.break_apart_formation_missile_reaction_time;
}

// ThrustManager

bool ThrustManager::init(PilotState* pilot)
{
	if (!pilot->ship.get())
	{
		return false;
	}
	state = pilot;
	auto_level = true;
	auto_avoidance = !state->ship.get()->is_player();
	engine_on = false;
	cruise_on = false;
	max_throttle = 5.0f;
	axis_throttle.set(0.0f, 0.0f, 0.0f);
	cruise_allowed = true;
	return true;
}

// Cruise is allowed while the path finder sees the way clear; it is turned
// off when not.
void ThrustManager::update()
{
	cruise_allowed = state->manager->pathfindManager->is_clear();
	bool cruise = false;
	state->ship.get()->is_cruise_active(cruise);
	if (cruise && !cruise_allowed)
	{
		engage_cruise(false);
	}
}

// Type 0: the engine (-1 .. 1, cruise off); type 2: the cruise engine (0 ..
// 1.2, turned on above 0), the engine when cruising is not allowed.
bool ThrustManager::set_throttle(float throttle, int type)
{
	if (!state->ship.get())
	{
		return false;
	}

	float value = (std::min)(throttle, max_throttle);
	if (!cruise_allowed && type == 2)
	{
		type = 0;
	}

	IObjRW* ship = state->ship.get();
	switch (type)
	{
	case 0:
	{
		value = std::clamp(value, -1.0f, 1.0f);
		set_engine(true);
		bool cruise = false;
		bool charging = false;
		ship->is_cruise_active(cruise, charging);
		if (cruise || cruise_on)
		{
			ship->toggle_cruise(false, false, -1);
			cruise_on = false;
		}
		set_engine(true);
		ship->set_throttle(value);
		break;
	}

	case 2:
	{
		value = (std::max)((std::min)(value, CRUISE_THROTTLE_MAX), 0.0f);
		bool cruise = false;
		bool charging = false;
		ship->is_cruise_active(cruise, charging);
		if (!cruise || charging)
		{
			ship->set_throttle(value);
		}
		if (value > 0.0f && cruise_allowed)
		{
			set_engine(true);
			bool active = false;
			bool active_charging = false;
			ship->is_cruise_active(active, active_charging);
			if (!active || !cruise_on)
			{
				ship->toggle_cruise(true, false, -1);
				cruise_on = true;
			}
		}
		if (cruise && !charging)
		{
			ship->set_throttle(value);
		}
		break;
	}
	}
	return true;
}

// Handed to the ship only when it changes.
void ThrustManager::set_axis_throttle(const Vector& throttle)
{
	if (state->ship.get() && state->ship.get()->get_axis_throttle(axis_throttle) == 0 && !throttle.equal(axis_throttle, 0.001f))
	{
		state->ship.get()->set_axis_throttle(throttle);
		axis_throttle = throttle;
	}
}

// 'nudge' in world space, at most 1 long; handed to the ship in its own
// frame when it changes.
void ThrustManager::set_nudge_vec(const Vector& nudge)
{
	set_engine(true);
	Vector n = nudge;
	if (n.magnitude_squared() > 1.0f)
	{
		n = normalized(n);
	}
	const Vector local = transpose_mul(TurnHelper::get_orientation(state->ship.get()), n);
	Vector current;
	if (state->ship.get()->get_nudge_vec(current) == 0 && !local.equal(current, 0.001f))
	{
		state->ship.get()->set_nudge_vec(local);
	}
}

// The nudge grows from the current one while that points the same way.
void ThrustManager::ramp_nudge_vec(const Vector& nudge, float scale)
{
	Vector n = nudge;
	Vector current;
	state->ship.get()->get_nudge_vec(current);
	current = state->info.get_orientation() * current;
	if (TurnHelper::clamped_dot(normalized(current), normalized(n)) < 0.99f)
	{
		current.set(0.0f, 0.0f, 0.0f);
	}
	const float length = n.magnitude();
	if (length > current.magnitude())
	{
		n = current + n * NUDGE_GAIN * scale * length;
	}
	set_nudge_vec(n);
}

// Handed to the ship only when it changes.
void ThrustManager::set_strafe_dir(StrafeDir dir)
{
	set_engine(true);
	StrafeDir current;
	if (state->ship.get()->get_strafe_dir(current) == 0 && current != dir)
	{
		state->ship.get()->set_strafe_dir(dir);
	}
}

// Not on while cruising is not allowed.
void ThrustManager::engage_cruise(bool on)
{
	if (!on || cruise_allowed)
	{
		set_engine(true);
		bool active = false;
		bool charging = false;
		state->ship.get()->is_cruise_active(active, charging);
		if (active != on || cruise_on != on)
		{
			state->ship.get()->toggle_cruise(on, false, -1);
			cruise_on = on;
		}
	}
}

// Not while cruising.
void ThrustManager::engage_afterburner(bool on)
{
	bool cruise = false;
	bool charging = false;
	state->ship.get()->is_cruise_active(cruise, charging);
	if (!cruise || charging)
	{
		if (on)
		{
			set_engine(true);
		}
		bool active = false;
		state->ship.get()->are_thrusters_active(active);
		if (active != on)
		{
			state->ship.get()->toggle_thrusters(on, -1);
		}
	}
}

// For a player's ship every time, else when it changes.
void ThrustManager::set_engine(bool on)
{
	if (!state->ship.get())
	{
		return;
	}
	if (state->info.is_player() || engine_on != on)
	{
		unsigned short engine = SUBOBJ_ID_NONE;
		state->ship.get()->find_equipment(&engine, 1, 0x20000);
		if (engine != SUBOBJ_ID_NONE)
		{
			EquipStatus status;
			state->ship.get()->get_equipment_status(status, engine);
			if (!status.destroyed && on != status.active)
			{
				state->ship.get()->toggle_item(engine, on, -1);
			}
		}
		engine_on = on;
	}
}

void ThrustManager::set_auto_level(bool on)
{
	auto_level = on;
}

// The camera levels the ship, a player's ship levels in formation and when
// docking, else the auto-level setting.
bool ThrustManager::get_level_status()
{
	if (state->manager->get_camera_level_status())
	{
		return true;
	}
	if (state->info.is_player())
	{
		const int behavior = state->manager->behaviorID;
		if (behavior == 10 || behavior == 7)
		{
			return true;
		}
	}
	return auto_level;
}

bool ThrustManager::get_auto_avoidance()
{
	return auto_avoidance;
}

void ThrustManager::set_auto_avoidance(bool on)
{
	auto_avoidance = on;
}

// Maneuvers

Maneuvers::Maneuvers()
{
	state = nullptr;
	enabled = true;
	target = nullptr;
	target_type = 0;
	cruise_time = 0.0f;
	gun_count = 0;
	unknown834 = -1;
	fire_multiple = 0;
	unknown108C = PI / 32.0f;
	gun_fire_interval_time = 0.5f;
	auto_turret_interval_time = 0.5f;
	gun_fire_interval_variance_percent = 0.2f;
	gun_fire_burst_interval_time = 4.0f;
	gun_fire_burst_interval_variance_percent = 0.3f;
	gun_fire_no_burst_interval_time = 2.0f;
	auto_turret_burst_interval_time = 4.0f;
	auto_turret_burst_interval_variance_percent = 0.3f;
	auto_turret_no_burst_interval_time = 2.0f;
	unknown107C = 0.0f;
	missile_launch_allow_out_of_range = 0.0f;
	unguided_cone_angle = PI / 32.0f;
	aim_time = 0.0f;
	missile_launch_interval_time = 3.0f;
	missile_launch_interval_variance_percent = 0.5f;
	missile_launch_cone_angle = PI;
	mine_launch_interval = 5.0f;
	mine_launch_cone_angle = PI / 8.0f;
	gun_fire_accuracy_cone_angle = 0.05f;
	gun_range = 1100.0f;
	missile_launch_range = 800.0f;
}

bool Maneuvers::init(PilotState* s)
{
	if (!s->ship.get())
	{
		return false;
	}
	state = s;
	gun_count = 0;
	unknown834 = -1;
	find_weapons();
	for (int i = 0; i < gun_count; i++)
	{
		randomize(guns[i]);
	}
	turret_timer.start(TURRET_PERIOD);
	return true;
}

// The next firing intervals of a weapon, from the personality's gun /
// missile keys and their variances, and a random start into its cycle.
void Maneuvers::randomize(WeaponInfo& weapon)
{
	switch (weapon.kind)
	{
	case 0:
		if (weapon.auto_turret)
		{
			// A turret.
			weapon.interval = auto_turret_burst_interval_time + random_range(-auto_turret_burst_interval_variance_percent,
				auto_turret_burst_interval_variance_percent) * auto_turret_burst_interval_time;
			weapon.burst = auto_turret_no_burst_interval_time + random_range(-auto_turret_burst_interval_variance_percent,
				auto_turret_burst_interval_variance_percent) * auto_turret_no_burst_interval_time;
			weapon.cycle = (rand() * (1.0f / 32768.0f) * 0.5f + 0.75f) * auto_turret_interval_time;
		}
		else
		{
			weapon.interval = gun_fire_burst_interval_time + random_range(-gun_fire_burst_interval_variance_percent,
				gun_fire_burst_interval_variance_percent) * gun_fire_burst_interval_time;
			weapon.burst = gun_fire_no_burst_interval_time + random_range(-gun_fire_burst_interval_variance_percent,
				gun_fire_burst_interval_variance_percent) * gun_fire_no_burst_interval_time;
			weapon.cycle = gun_fire_interval_time + random_range(-gun_fire_interval_variance_percent,
				gun_fire_interval_variance_percent) * gun_fire_interval_time;
		}
		break;

	case 1:
		weapon.cycle = missile_launch_interval_time + random_range(-missile_launch_interval_variance_percent,
			missile_launch_interval_variance_percent) * missile_launch_interval_time;
		break;

	case 4:
		weapon.cycle = state->personality.missile.anti_cruise_missile_interval_time;
		break;

	case 2:
	case 3:
		weapon.interval = 0.0f;
		weapon.burst = 0.0f;
		weapon.cycle = (rand() * (1.0f / 32768.0f) * 0.4f + 0.8f) * missile_launch_interval_time;
		break;
	}
	weapon.timer = random_range(-weapon.cycle, 0.0f);
}

// The weapons of 'ids' (up to max, until SUBOBJ_ID_NONE): a gun's kind from
// its equipment value 6 (0 gun, 1 missile, 2 torpedo, 3 anti-cruise
// missile: kind 4), mine droppers kind 3. An AI ship turns them on.
unsigned int Maneuvers::init_weapons(const unsigned short* ids, int max, WeaponInfo* weapons, bool mines)
{
	if (!ids || !weapons)
	{
		return 0;
	}

	unsigned int count = 0;
	for (; static_cast<int>(count) < max && ids[count] != SUBOBJ_ID_NONE; count++)
	{
		weapons[count].id = ids[count];
		weapons[count].auto_turret = false;
		weapons[count].kind = 5;
	}

	IObjRW* ship = state->ship.get();
	for (unsigned int i = 0; i < count; i++)
	{
		WeaponInfo& weapon = weapons[i];
		EquipmentVal value;
		if (mines)
		{
			weapon.kind = 3;
		}
		else if (ship->get_equipment_val(value, weapon.id, static_cast<EquipmentValType>(6), 0.0f) == 0)
		{
			switch (value.i)
			{
			case 0:
				weapon.kind = 0;
				break;

			case 1:
				weapon.kind = 1;
				break;

			case 2:
				weapon.kind = 2;
				break;

			case 3:
				weapon.kind = 4;
				break;
			}
		}
		if (ship->get_equipment_val(value, weapon.id, static_cast<EquipmentValType>(9), 0.0f) == 0 && value.b)
		{
			weapon.auto_turret = true;
		}
		if (ship->get_equipment_val(value, weapon.id, static_cast<EquipmentValType>(10), 0.0f) == 0)
		{
			weapon.seeker = value.b;
		}
		EquipStatus status;
		if (ship->get_equipment_status(status, weapon.id) == 0 && !ship->is_player() && !status.active)
		{
			ship->toggle_item(ids[i], true, -1);
		}
	}
	return count;
}

// The guns (CEGun, 0x80) and the mine droppers (CEMineDropper, 0x20).
bool Maneuvers::find_weapons()
{
	if (!state->ship.get())
	{
		return false;
	}

	unsigned short gun_ids[64];
	gun_count = 0;
	if (state->ship.get()->find_equipment(gun_ids, 64, 0x80) == 0)
	{
		gun_count = init_weapons(gun_ids, 64, guns, false);
	}

	unsigned short mine_ids[64];
	mine_count = 0;
	if (state->ship.get()->find_equipment(mine_ids, 64, 0x20) == 0)
	{
		mine_count = init_weapons(mine_ids, 64, mines, true);
	}
	return true;
}

bool Maneuvers::enable_avoidance(bool on)
{
	if (!state->ship.get())
	{
		return false;
	}
	unsigned short shield = SUBOBJ_ID_NONE;
	if (state->ship.get()->find_equipment(&shield, 1, 0x100) == 0)
	{
		state->ship.get()->toggle_item(shield, on, -1);
	}
	return true;
}

// The ship's target and its type, and an AI ship's guns follow it.
bool Maneuvers::set_target(IObjRW* new_target)
{
	if (!new_target)
	{
		return false;
	}
	if (new_target != target.get())
	{
		target = new_target;
		target_type = 0;
		new_target->get_type(target_type);
		state->ship.get()->set_target(target.get(), SUBOBJ_ID_NONE, -1);
		if (!state->ship.get()->is_player())
		{
			for (int i = 0; i < gun_count; i++)
			{
				state->ship.get()->set_gun_target(guns[i].id, new_target, SUBOBJ_ID_NONE, -1);
			}
		}
	}
	return true;
}

void Maneuvers::clear_gun_targets()
{
	for (int i = 0; i < gun_count; i++)
	{
		state->ship.get()->set_gun_target(guns[i].id, nullptr, SUBOBJ_ID_NONE, -1);
	}
}

// Once per turret period each turret aims at the closest hostile of the
// attack order it can point at (with the player's subtarget for the
// player's own target). Ships without guns or mines leave the escorts of
// creation type 2 alone. A ship that is not a fighter tells the target
// manager whether hostiles are about.
void Maneuvers::update_turrets(float dt)
{
	if (!turret_timer.update(dt))
	{
		return;
	}

	unsigned short subtarget = SUBOBJ_ID_NONE;
	const float range = gun_range * 1.2f;
	const float range_squared = range * range;
	IObjRW* player_target = nullptr;
	if (state->info.is_player())
	{
		player_target = state->info.get_target();
		if (player_target)
		{
			subtarget = state->info.get_subtarget();
		}
	}

	const bool no_guns = (state->info.get_type() & 0xA0) == 0;
	bool hostile = false;
	for (int i = 0; i < gun_count; i++)
	{
		WeaponInfo& gun = guns[i];
		if (!gun.auto_turret)
		{
			continue;
		}

		float closest = FLT_MAX;
		IObjRW* best = nullptr;
		for (ShipInfo& other : state->surroundings.get_ships())
		{
			if (!state->targets.in_attack_order(&other))
			{
				continue;
			}
			const CELauncher* launcher = find_launcher(state->ship.get(), gun.id);
			if (!launcher)
			{
				continue;
			}

			const Vector barrel = launcher->GetBarrelPosWS(0);
			const float distance_squared = (other.ship->get_position() - barrel).magnitude_squared();
			CShip* ship = CShip::cast(const_cast<CObject*>(other.ship->cobject()));
			IBehaviorManager* manager;
			if (ship && (manager = ship->get_behavior_interface()) != nullptr && manager->creationType == 2 && !no_guns)
			{
				continue;
			}

			if (other.get_my_attitude() <= Reputation::HOSTILE_REPUTATION)
			{
				hostile = true;
				if (distance_squared > range_squared)
				{
					continue;
				}
				bool pointing = false;
				state->ship.get()->can_point_at(pointing, gun.id, other.ship->get_position(), 0.3f);
				if (pointing && distance_squared < closest)
				{
					closest = distance_squared;
					best = other.ship;
				}
			}
		}
		state->ship.get()->set_gun_target(gun.id, best, best == player_target ? subtarget : SUBOBJ_ID_NONE, -1);
	}
	if (!(state->info.get_type() & 0x7F0000))
	{
		state->targets.set_mode(hostile ? 0 : 2);
	}
}

// The turrets fire at the targets their guns have, while the target manager
// attacks (a player's turrets without the accuracy cone).
bool Maneuvers::fire_turrets()
{
	if (!enabled || state->targets.mode != 0)
	{
		return false;
	}

	const float cone = state->info.is_player() ? 0.0f : gun_fire_accuracy_cone_angle;
	const bool fire = state->surroundings.fire_guns.active;
	for (int i = 0; i < gun_count; i++)
	{
		WeaponInfo& gun = guns[i];
		if (!(((gun.timer >= 0.0f && gun.ready) || fire) && gun.auto_turret))
		{
			continue;
		}
		EquipmentVal value;
		if (state->ship.get()->get_equipment_val(value, gun.id, static_cast<EquipmentValType>(11), 0.0f) != 0 ||
			!(value.u & 0x3FFFFFFF))
		{
			continue;
		}
		IObjRW* gun_target = state->db->find_object(value.u);
		if (gun_target && can_fire(gun.id, gun_target, gun_range) == 1)
		{
			bool pointing = false;
			state->ship.get()->is_pointing_at(pointing, gun.id, POINTING_TOLERANCE);
			if (pointing)
			{
				const Vector aim = get_aim(gun_target, SUBOBJ_ID_NONE, true, cone, gun.id);
				state->ship.get()->fire_weapons(&gun.id, 1, &aim, -1);
				if (gun.kind)
				{
					gun.timer = -gun.cycle;
				}
			}
		}
	}
	return true;
}

void Maneuvers::update(float dt)
{
	aim_time -= dt;
	for (FireSlot& slot : slots)
	{
		slot.update(dt);
	}

	// How long the target has been cruising.
	if (target.get())
	{
		bool cruise = false;
		target.get()->is_cruise_active(cruise);
		cruise_time = cruise ? cruise_time + dt : 0.0f;
	}
	else
	{
		cruise_time = 0.0f;
	}

	for (int i = 0; i < gun_count; i++)
	{
		guns[i].update(dt);
	}
	for (int i = 0; i < mine_count; i++)
	{
		mines[i].update(dt);
	}
}

// A ship or a solar between the gun and the target (checked once a second
// per target and gun, in sixteen slots).
bool Maneuvers::is_blocked(IObjRW* blocked_target, unsigned short gun)
{
	const unsigned int target_id = blocked_target->get_id();
	const CObject* object = blocked_target->cobject();

	int free = -1;
	for (int i = 0; i < 16; i++)
	{
		FireSlot& slot = slots[i];
		if (!slot.used)
		{
			if (free == -1)
			{
				free = i;
			}
			continue;
		}
		if (slot.target != target_id || slot.gun != gun)
		{
			continue;
		}

		if (slot.clear)
		{
			slot.clear = false;
			slot.blocked = false;
			slot.time = 0.0f;

			// The first ship or solar the barrel's ray meets, if it is
			// nearer than the target.
			const CELauncher* launcher = find_launcher(state->ship.get(), gun);
			if (launcher && !launcher->IsDestroyed() && !launcher->IsDisabled())
			{
				const Vector position = launcher->GetBarrelPosWS(0);
				const Vector direction = launcher->GetBarrelDirWS(0);
				const unsigned int system = state->db->get_system()->get_id();
				const Vector target_position = blocked_target->get_position();
				PhySys::RayHit hits[8];
				const int count = PhySys::FindRayCollisions(system, position + direction * 20.0f, position + direction * 2000.0f,
					hits, 8);
				for (int j = 0; j < count; j++)
				{
					const CObject* hit = hits[j].object;
					if (hit && (hit->objectClass & CObject::CEQOBJ_MASK) == CObject::CEQOBJ_MASK &&
						(hit->objectClass == CObject::CSOLAR_OBJECT || hit->objectClass == CObject::CSHIP_OBJECT) && hit != object)
					{
						if ((hits[j].position - position).magnitude_squared() < (target_position - position).magnitude_squared())
						{
							slot.blocked = true;
						}
						break;
					}
				}
			}
		}
		return slot.blocked;
	}
	if (free != -1)
	{
		slots[free].set(target_id, gun);
	}
	return false;
}

// 1 the gun can fire at the target; 0 it is off, 2 no target, 3 / 4 its
// status flags 8 / 4, 5 out of range, 7 the line of fire is blocked.
int Maneuvers::can_fire(unsigned short id, IObjRW* fire_target, float range)
{
	if (!fire_target || !state->ship.get())
	{
		return 2;
	}

	int result = 2;
	EquipStatus status;
	if (state->ship.get()->get_equipment_status(status, id) == 0 && status.active && !status.destroyed && !status.disabled &&
		(status.flags & 0xA))
	{
		const Vector position = TurnHelper::get_center(fire_target);
		const CELauncher* launcher = find_launcher(state->ship.get(), id);
		if (!launcher)
		{
			return 0;
		}
		result = fast_length(position - launcher->GetBarrelPosWS(0)) < range ? 1 : 5;
	}
	else
	{
		if (!status.active)
		{
			result = 0;
		}
		if (status.flags & 4)
		{
			result = 4;
		}
		if (status.flags & 8)
		{
			result = 3;
		}
	}
	if (result == 1 && is_blocked(fire_target, id))
	{
		result = 7;
	}
	return result;
}

// Where to shoot at: the target (with the lead of the gun 'id', or of the
// ship without one), off by a random angle up to 'cone' (the personality's
// accuracy power; a slow player is hit exactly).
Vector Maneuvers::get_aim(IObjRW* aim_target, unsigned short, bool lead, float cone, unsigned short id)
{
	Transform xform = aim_target->get_transform();
	if (lead)
	{
		if (id != SUBOBJ_ID_NONE)
		{
			state->ship.get()->get_tgt_lead_fire_pos(id, xform.translation);
		}
		else
		{
			CShip* ship = CShip::cast(const_cast<CObject*>(state->ship.get()->cobject()));
			if (!ship || !ship->get_tgt_lead_fire_pos(xform.translation))
			{
				xform.translation = aim_target->get_position();
			}
		}
	}

	const Vector to = xform.translation - state->info.get_center();
	const float r = rand() * (1.0f / 32768.0f);
	float angle;
	if (aim_target->is_player())
	{
		if (aim_target->get_velocity().magnitude_squared() < 10.0f)
		{
			return xform.get_position();
		}
		angle = powf(r, state->personality.gun.gun_fire_accuracy_power) * cone;
	}
	else
	{
		angle = powf(r, state->personality.gun.gun_fire_accuracy_power_npc) * cone;
	}

	const Vector random = RandomVector(1.0f);
	if (angle > 0.01f)
	{
		Vector axis = normalized(cross_product(random, to));
		axis *= to.magnitude() * tanf(angle);
		return xform.get_position() + axis;
	}
	return xform.get_position();
}

// The guns that can fire at the target fire together (one gun unless
// fire_style is multiple), at a point of the target that is chosen anew
// every gun_target_point_switch_time. 8 when the attack order allows no
// guns, else the last can_fire answer.
int Maneuvers::fire_guns(float)
{
	if (!(state->targets.weapons & 1))
	{
		return 8;
	}
	if (!state->ship.get() || !target.get())
	{
		return 0;
	}

	bool forced = false;
	float cone = gun_fire_accuracy_cone_angle;
	if (target_type & 0x30000000)
	{
		forced = true;
		cone = 0.0f;
	}
	int result = 2;
	const bool fire = state->surroundings.fire_guns.active;

	// The aim point in the target's frame.
	if (aim_time <= 0.0f)
	{
		const Transform xform = target.get()->get_transform();
		const Vector aim = get_aim(target.get(), SUBOBJ_ID_NONE, false, cone, SUBOBJ_ID_NONE);
		aim_offset = xform.inverse_rotate_translate(aim);
		aim_time = state->personality.gun.gun_target_point_switch_time;
	}

	unsigned short ids[64];
	int count = 0;
	for (int i = 0; i < gun_count; i++)
	{
		WeaponInfo& gun = guns[i];
		if (((gun.timer >= 0.0f && gun.ready) || forced || fire) && gun.kind == 0 && !gun.auto_turret)
		{
			result = can_fire(gun.id, target.get(), gun_range);
			if (result == 1 || fire)
			{
				state->ship.get()->set_gun_target(gun.id, target.get(), SUBOBJ_ID_NONE, -1);
				bool pointing = false;
				state->ship.get()->is_pointing_at(pointing, gun.id, POINTING_TOLERANCE);
				if (pointing || fire)
				{
					ids[count++] = gun.id;
				}
				if (!fire_multiple)
				{
					break;
				}
			}
		}
	}

	// The aim point moved with the target's lead.
	if (count > 0)
	{
		Transform xform = target.get()->get_transform();
		Vector lead;
		CShip* ship = CShip::cast(const_cast<CObject*>(state->ship.get()->cobject()));
		if (!ship || !ship->get_tgt_lead_fire_pos(lead))
		{
			lead = target.get()->get_position();
		}
		xform.translation = lead;
		const Vector point = xform.rotate_translate(aim_offset);
		state->ship.get()->fire_weapons(ids, count, &point, -1);
	}
	return result;
}

// The missiles the attack order allows (guided 2, unguided 4, torpedoes 8),
// and anti-cruise missiles at a target that has cruised long enough within
// their distances.
int Maneuvers::fire_missiles(float)
{
	if (!target.get() || !state->ship.get())
	{
		return 0;
	}
	if (target_type & 0x30000000)
	{
		return 2;
	}

	int result = 0;
	const unsigned int allowed = state->targets.weapons;
	const bool fire = state->surroundings.fire_missiles.active;
	for (int i = 0; i < gun_count; i++)
	{
		WeaponInfo& weapon = guns[i];
		if (!(weapon.timer >= 0.0f && weapon.ready))
		{
			continue;
		}

		bool unguided = false;
		if (weapon.kind == 1)
		{
			if (weapon.seeker)
			{
				if (!(allowed & 2))
				{
					continue;
				}
			}
			else
			{
				unguided = true;
				if (!(allowed & 4))
				{
					continue;
				}
			}
		}
		else if (weapon.kind == 2)
		{
			unguided = true;
			if (!(allowed & 8))
			{
				continue;
			}
		}
		else if (weapon.kind == 4)
		{
			if (!(cruise_time > state->personality.missile.anti_cruise_missile_pre_fire_delay))
			{
				continue;
			}
			const float distance = fast_length(target.get()->get_position() - state->info.get_center());
			if (!(distance > state->personality.missile.anti_cruise_missile_min_distance &&
				distance < state->personality.missile.anti_cruise_missile_max_distance))
			{
				continue;
			}
		}
		else
		{
			continue;
		}

		result = can_fire(weapon.id, target.get(), missile_launch_range);
		if (result != 1)
		{
			continue;
		}
		state->ship.get()->set_gun_target(weapon.id, target.get(), SUBOBJ_ID_NONE, -1);
		bool pointing = false;
		state->ship.get()->is_pointing_at(pointing, weapon.id, unguided ? unguided_cone_angle : missile_launch_cone_angle);
		if (pointing || fire)
		{
			state->ship.get()->fire_weapons(&weapon.id, 1, nullptr, -1);
			if (weapon.kind)
			{
				weapon.timer = -weapon.cycle;
			}
		}
	}
	return result;
}

// Mines while the ship is faster than 20 and an enemy is behind it (within
// mine_launch_cone_angle and mine_launch_range), or the damage reaction says
// so: 1 when one was dropped.
int Maneuvers::drop_mines_behind(float)
{
	if (!target.get() || !state->ship.get())
	{
		return 0;
	}
	if (target_type & 0x30000000)
	{
		return 2;
	}

	int result = 0;
	const bool drop = state->surroundings.drop_mines.active;
	if (state->info.get_velocity().magnitude() > 20.0f &&
		(drop || state->surroundings.is_enemy_behind(mine_launch_cone_angle, state->personality.mine.mine_launch_range)))
	{
		EquipStatus status;
		for (int i = 0; i < mine_count; i++)
		{
			WeaponInfo& mine = mines[i];
			if (drop || (mine.timer >= 0.0f && mine.ready))
			{
				state->ship.get()->get_equipment_status(status, mine.id);
				if ((status.flags & 0xA) == 0xA)
				{
					result = 1;
					state->ship.get()->fire_weapons(&mine.id, 1, nullptr, -1);
					if (mine.kind)
					{
						mine.timer = -mine.cycle;
					}
				}
			}
		}
	}
	return result;
}

void Maneuvers::drop_mines()
{
	for (int i = 0; i < mine_count; i++)
	{
		state->ship.get()->fire_weapons(&mines[i].id, 1, nullptr, -1);
	}
}

bool Maneuvers::get_gun_range(float& average, float& longest)
{
	float max = 0.0f;
	float total = 0.0f;
	int count = 0;
	for (int i = 0; i < gun_count; i++)
	{
		if (guns[i].kind != 0)
		{
			continue;
		}
		EquipmentVal range;
		if (state->ship.get()->get_equipment_val(range, guns[i].id, static_cast<EquipmentValType>(5), 0.0f) == 0)
		{
			count++;
			total += range.f;
			max = (std::max)(max, range.f);
		}
	}
	if (count > 0)
	{
		average = total / count;
		longest = max;
		return true;
	}
	return false;
}

bool Maneuvers::update_weapons(IObjRW* new_target, float dt, unsigned short)
{
	if (!enabled || !set_target(new_target))
	{
		return false;
	}
	fire_guns_result = fire_guns(dt);
	fire_missiles(dt);
	drop_mines_behind(dt);
	return true;
}

// The gun / missile / mine keys of the personality (the formation leader's
// when it makes this ship tougher); the gun range is the longest gun's,
// scaled by gun_range_threshold and its variance.
bool Maneuvers::set_personality()
{
	if (!state)
	{
		return false;
	}

	const pub::AI::Personality& p = get_personality_source(state)->personality;
	gun_fire_interval_time = p.gun.gun_fire_interval_time;
	gun_fire_interval_variance_percent = p.gun.gun_fire_interval_variance_percent;
	auto_turret_interval_time = p.gun.auto_turret_interval_time;
	gun_fire_burst_interval_time = p.gun.gun_fire_burst_interval_time;
	gun_fire_burst_interval_variance_percent = p.gun.gun_fire_burst_interval_variance_percent;
	auto_turret_burst_interval_time = p.gun.auto_turret_burst_interval_time;
	auto_turret_burst_interval_variance_percent = p.gun.auto_turret_burst_interval_variance_percent;
	gun_fire_no_burst_interval_time = p.gun.gun_fire_no_burst_interval_time;
	auto_turret_no_burst_interval_time = p.gun.auto_turret_no_burst_interval_time;
	gun_fire_accuracy_cone_angle = p.gun.gun_fire_accuracy_cone_angle;
	const float variance = p.gun.gun_range_threshold_variance_percent;
	const float range = (random_range(-variance, variance) + 1.0f) * p.gun.gun_range_threshold;
	float average, longest;
	if (get_gun_range(average, longest))
	{
		gun_range = longest * range;
	}
	missile_launch_range = p.missile.missile_launch_range;
	missile_launch_allow_out_of_range = p.missile.missile_launch_allow_out_of_range;
	switch (p.gun.fire_style)
	{
	case 0:
		fire_multiple = 1;
		break;

	case 1:
		fire_multiple = 0;
		break;
	}
	missile_launch_interval_time = p.missile.missile_launch_interval_time;
	missile_launch_interval_variance_percent = p.missile.missile_launch_interval_variance_percent;
	missile_launch_cone_angle = p.missile.missile_launch_cone_angle;
	mine_launch_interval = p.mine.mine_launch_interval;
	mine_launch_cone_angle = p.mine.mine_launch_cone_angle;
	for (int i = 0; i < gun_count; i++)
	{
		randomize(guns[i]);
	}
	for (int i = 0; i < mine_count; i++)
	{
		randomize(mines[i]);
	}
	return true;
}

// A gun, missile launcher or torpedo launcher (equipment value 6: 0 - 2)
// that works.
bool Maneuvers::has_weapons()
{
	for (int i = 0; i < gun_count; i++)
	{
		EquipmentVal kind;
		if (state->ship.get()->get_equipment_val(kind, guns[i].id, static_cast<EquipmentValType>(6), 0.0f) == 0 && kind.i >= 0 &&
			kind.i <= 2)
		{
			EquipStatus status;
			state->ship.get()->get_equipment_status(status, guns[i].id);
			if (!status.destroyed && !status.disabled)
			{
				return true;
			}
		}
	}
	return false;
}

void FireSlot::update(float dt)
{
	if (!used)
	{
		return;
	}
	time += dt;
	if (!clear)
	{
		check_time += dt;
		if (check_time >= SLOT_CHECK_TIME)
		{
			check_time = 0.0f;
			clear = true;
		}
	}
	if (time > SLOT_LIFETIME)
	{
		used = false;
		target = 0;
		gun = SUBOBJ_ID_NONE;
		clear = true;
		time = 0.0f;
		check_time = 0.0f;
		blocked = false;
	}
}

// Countermeasures

// An AI ship's countermeasure droppers (CECounterMeasureDropper, 0x40),
// turned on (the first eight of them).
bool Countermeasures::init(PilotState* s)
{
	if (!s || !s->ship.get())
	{
		return false;
	}

	state = s;
	if (!state->info.is_player())
	{
		active = false;
		time = 0.0f;
		count = 0;
		if (state->ship.get()->find_equipment(ids, 8, 0x40) == 0)
		{
			for (int i = 0; i < 8 && ids[i]; i++)
			{
				count++;
			}
		}
		activate(true);
	}
	return true;
}

// On for countermeasure_active_time, then off until
// countermeasure_unactive_time.
void Countermeasures::update(float dt)
{
	if (state->info.is_player())
	{
		return;
	}

	time += dt;
	if (time >= state->personality.countermeasure.countermeasure_unactive_time)
	{
		time = 0.0f;
	}
	if (time < state->personality.countermeasure.countermeasure_active_time)
	{
		activate(true);
	}
	else if (time < state->personality.countermeasure.countermeasure_unactive_time && !state->ship.get()->is_player())
	{
		activate(false);
	}
}

void Countermeasures::activate(bool on)
{
	if (active == on)
	{
		return;
	}
	for (int i = 0; i < count; i++)
	{
		EquipStatus status;
		if (state->ship.get()->get_equipment_status(status, ids[i]) == 0 && status.active != on)
		{
			state->ship.get()->toggle_item(ids[i], on, -1);
		}
	}
	active = on;
}

// Formation

Formation::Formation() : free_turn_angle(0.1f), slow_turn_angle(0.2f), unknownA4(200.0f), exiting(false)
{
	exit_time = 0.0f;
	attack_time = 0.0f;
	in_lane = false;
	leader_gone = false;
	leader_gate = 0;
	lane_instant = false;
	leader = nullptr;
	follow_leader = nullptr;
	leader_docking = false;
	leader_dock = 0;
	lane_position = 0.0f;
	lane_ring = 0;
	lane_next_ring = 0;
	leader_holds_fire = false;
	force_attack = false;
	leader_dying = false;
	breaking_apart = false;
	left_formation = false;
}

bool Formation::init(PilotState* s)
{
	if (!s->ship.get())
	{
		return false;
	}
	state = s;
	return true;
}

void Formation::update_personality()
{
	if (state)
	{
		force_attack = state->personality.job.force_attack_formation;
	}
}

void Formation::object_destroyed(unsigned int id)
{
	if (leader.get() && leader.get()->get_id() == id)
	{
		leader = nullptr;
	}
	if (follow_leader.get() && follow_leader.get()->get_id() == id)
	{
		follow_leader = nullptr;
	}
}

// The formation reactions: out of the lane with the leader, the cycle of
// force_attack_formation, break_formation (exits the formation) and
// break_apart_formation (the followers leave) by damage and missiles.
void Formation::update(float dt)
{
	if (in_lane && !leader_dying)
	{
		if (IObjRW* l = follow_leader.get() ? follow_leader.get() : leader.get())
		{
			bool lane = false;
			l->is_using_tradelane(&lane);
			if (!lane)
			{
				in_lane = false;
			}
		}
	}

	const pub::AI::Personality& p = state->personality;
	if (force_attack)
	{
		attack_time += dt;
		if (attack_time > p.formation.force_attack_formation_unactive_time + p.formation.force_attack_formation_active_time)
		{
			attack_time = 0.0f;
		}
	}
	if (force_attack && get_leader())
	{
		exiting = false;
	}

	Surroundings& surroundings = state->surroundings;
	if (surroundings.break_formation.active && force_attack && get_leader())
	{
		exiting = true;
	}
	if (surroundings.is_missile_break_formation_time() && force_attack && get_leader())
	{
		exiting = true;
	}

	if (surroundings.break_apart_formation.active)
	{
		if (!breaking_apart)
		{
			breaking_apart = true;
			break_formation(p.formation.break_formation_damage_trigger_time);
		}
	}
	else if (surroundings.is_missile_break_apart_formation_time())
	{
		if (!breaking_apart)
		{
			breaking_apart = true;
			break_formation(p.formation.break_apart_formation_missile_reaction_time);
		}
	}
	else
	{
		breaking_apart = false;
	}

	if (exiting)
	{
		exit_time += dt;
	}
	else
	{
		exit_time = 0.0f;
	}
}

// What the formation leader may fly so that its followers keep up: the
// speed of the slowest follower (less while one lags behind) and its turn
// speed while the followers are not aligned; false without followers.
bool Formation::get_speed_limit(SpeedLimit& limit)
{
	if (!state->ship.get())
	{
		return false;
	}

	bool cruise = false;
	state->ship.get()->is_cruise_active(cruise);
	const int thrust = cruise ? IObject::ThrustEquipType_Cruise : IObject::ThrustEquipType_Normal;
	float speed = TurnHelper::get_speed(state->ship.get(), 1.0f, thrust);
	float turn_speed = FLT_MAX;
	limit.speed = speed;
	limit.throttle = 1.0f;
	limit.turn_throttle = 1.0f;
	limit.followers_in_place = true;

	const unsigned int count = CShip::cast(const_cast<CObject*>(state->ship.get()->cobject()))->get_formation_followers(followers, 32);
	if (count == 0)
	{
		return false;
	}

	// The slowest follower, how far behind its place the farthest one lags
	// and how far off the leader's heading the worst one is.
	const Matrix& orientation = state->info.get_orientation();
	const Vector forward = TurnHelper::get_heading(state->ship.get());
	float behind = -10000.0f;
	float aligned = 1.0f;
	for (unsigned int i = 0; i < count; i++)
	{
		IObjRW* f = followers[i];
		if (!f)
		{
			continue;
		}

		speed = (std::min)(speed, f->get_speed(1.0f, static_cast<IObject::ThrustEquipType>(thrust)));
		turn_speed = (std::min)(turn_speed, f->get_angular_speed_XY(1.0f, 0.0f));

		Vector offset;
		f->get_formation_offset(offset);
		const Vector place = orientation * offset + state->info.get_center();
		const Vector d = place - TurnHelper::get_center(f);
		const Vector back = -state->info.get_orientation().get_k();
		const float cosine = TurnHelper::clamped_dot(normalized(d), back);
		behind = (std::max)(behind, cosine * d.magnitude());
		aligned = (std::min)(aligned, TurnHelper::clamped_dot(forward, TurnHelper::get_heading(f)));
	}

	if (behind > -20.0f)
	{
		// Slower the more the followers lag (by the square under 20).
		const float slow = !cruise ? 300.0f : 1000.0f;
		float f = behind / slow;
		if (behind < 20.0f)
		{
			f = f * f;
			if (f < 0.01f)
			{
				f = 0.0f;
			}
		}
		const float v = (std::max)(speed - f * speed, speed * 0.5f);
		limit.speed = v;
		limit.throttle = TurnHelper::get_projected_throttle(state->ship.get(), v, thrust);

		// The turn speed: unlimited while the followers are aligned, then
		// down to a fifth of the slowest follower's.
		const float angle = acosf(aligned);
		float d;
		if (angle < free_turn_angle)
		{
			d = FLT_MAX;
		}
		else if (angle < slow_turn_angle)
		{
			d = (std::max)(turn_speed / slow_turn_angle * (slow_turn_angle - angle), turn_speed * 0.5f);
		}
		else
		{
			d = turn_speed * 0.2f;
		}
		d = (std::min)(d, turn_speed);
		limit.distance = d;
		limit.turn_throttle = TurnHelper::get_projected_turn_throttle(state->ship.get(), d);
	}
	else
	{
		limit.speed = TurnHelper::get_speed(state->ship.get(), 1.0f, thrust);
		limit.throttle = 1.0f;
		limit.distance = TurnHelper::get_turn_speed(state->ship.get(), 1.0f, 1.0f);
		limit.turn_throttle = 1.0f;
	}

	if (!cruise)
	{
		limit.followers_in_place = behind < 20.0f && aligned > 0.995f;
	}
	return true;
}

bool Formation::is_follower(unsigned int id)
{
	if (!state->ship.get())
	{
		return false;
	}
	const unsigned int count = state->ship.get()->get_formation_followers(followers, 32);
	for (unsigned int i = 0; i < count; i++)
	{
		if (followers[i] && followers[i]->get_id() == id)
		{
			return true;
		}
	}
	return false;
}

void Formation::set_leader_dock(int value, bool flag)
{
	leader_dock = value;
	leader_docking = flag;
}

bool Formation::get_leader_dock(int& value)
{
	if (leader_docking)
	{
		value = leader_dock;
	}
	return leader_docking;
}

void Formation::set_formation_info(bool new_in_lane, int new_ring, int new_next_ring, bool new_instant,
	float new_position)
{
	in_lane = new_in_lane;
	lane_ring = new_ring;
	lane_next_ring = new_next_ring;
	lane_instant = new_instant;
	lane_position = new_position;
}

void Formation::get_formation_info(FormationInfo& info)
{
	info.ring = lane_ring;
	info.next_ring = lane_next_ring;
	info.in_lane = in_lane;
	info.instant = lane_instant;
	info.position = lane_position;
}

void Formation::set_leader_gate(int value)
{
	leader_gate = value;
	leader_gone = value != 0;
}

bool Formation::get_leader_gate(int& value)
{
	if (leader_gone)
	{
		value = leader_gate;
	}
	return leader_gone;
}

void Formation::set_leader_dying()
{
	leader_dying = true;
}

// Follows the ship's formation leader; a dying leader, or one lost while
// the ship did not leave, cancels the ship's formation (dock request 5).
void Formation::update_leader()
{
	IObjRW* l = nullptr;
	if (state && state->ship.get())
	{
		state->ship.get()->get_formation_leader(l);
	}
	if (l && l->get_id() != state->info.get_id() && !l->is_dying())
	{
		set_leader(l);

		// The leader follows a directive that holds fire.
		leader_holds_fire = false;
		if (IBehaviorManager* manager = CEqObj::cast(const_cast<CObject*>(l->cobject()))->get_behavior_interface())
		{
			const IDirectiveInfo* directive = manager->get_current_directive();
			leader_holds_fire = directive->kind == 1 && directive->fireWeapons == 0;
		}
	}
	else
	{
		if ((l && l->is_dying()) || (!left_formation && !leader_dying && leader.get() && !leader_gone))
		{
			state->ship.get()->request_dock_cancel(5, 0);
		}
		set_leader(nullptr);
	}
	left_formation = false;
}

// A new leader (not the ship itself) clears the state flags.
void Formation::set_leader(IObjRW* l)
{
	if (l)
	{
		if (l->get_id() == state->info.get_id())
		{
			return;
		}
		if (leader.get() && leader.get()->get_id() != l->get_id())
		{
			leader_dying = false;
		}
		if (!leader.get() || l->get_id() != leader.get()->get_id())
		{
			reset();
		}
	}
	else
	{
		leader_dying = false;
	}
	leader = l;
}

int Formation::set_follow_leader(IObjRW* l)
{
	if (l && l->get_id() == state->info.get_id())
	{
		follow_leader = nullptr;
	}
	else
	{
		if (l)
		{
			if (follow_leader.get() && follow_leader.get()->get_id() != l->get_id())
			{
				leader_dying = false;
			}
			if (!follow_leader.get() || l->get_id() != follow_leader.get()->get_id())
			{
				reset();
			}
		}
		else
		{
			leader_dying = false;
		}
		follow_leader = l;
	}
	return state->ship.get()->set_follow_leader(follow_leader.get());
}

IObjRW* Formation::get_leader()
{
	return leader_dying ? nullptr : leader.get();
}

IObjRW* Formation::get_follow_leader()
{
	return leader_dying ? nullptr : follow_leader.get();
}

IObjRW* Formation::get_formation_leader()
{
	if (leader_dying)
	{
		return nullptr;
	}
	return follow_leader.get() ? follow_leader.get() : leader.get();
}

// An AI ship with force_attack_formation and a leader keeps out of the
// formation behaviour: while it exits the formation (and is in it), or
// while the forced attack is active and the leader does not face anything.
bool Formation::is_following()
{
	if (state->info.is_player() || !state->personality.job.force_attack_formation)
	{
		return false;
	}
	IObjRW* l = get_leader();
	if (!l)
	{
		return false;
	}
	if (exiting || !force_attack)
	{
		return state->manager->behaviorID == 10 && exiting &&
			exit_time < state->personality.formation.formation_exit_max_time;
	}
	IBehaviorManager* manager = GetBehaviorManager(l);
	return (!manager || manager->behaviorID != 15) &&
		attack_time <= state->personality.formation.force_attack_formation_active_time;
}

bool Formation::is_exiting()
{
	return !state->info.is_player() && exiting && exit_time < state->personality.formation.formation_exit_max_time;
}

void Formation::set_force_attack(bool on)
{
	force_attack = on;
}

// The followers leave the formation, and come back after 'time'.
void Formation::break_formation(float time)
{
	IObjRW* l = nullptr;
	state->ship.get()->get_formation_leader(l);
	if (l)
	{
		state->manager->notify_followers(l, 1, 0.0f);
		if (time > 0.0f)
		{
			state->manager->notify_followers(l, 2, time);
		}
	}
}

void Formation::regroup()
{
	IObjRW* l = nullptr;
	state->ship.get()->get_formation_leader(l);
	if (l)
	{
		state->manager->notify_followers(l, 2, 0.0f);
	}
}

int Formation::leave()
{
	left_formation = true;
	const unsigned int id = state->info.get_id();
	return state->ship.get()->request_cancel(1, id, static_cast<unsigned int>(-1));
}

// TractorManager

bool TractorManager::init(PilotState* s)
{
	if (!s->ship.get())
	{
		return false;
	}
	state = s;
	state->ship.get()->find_equipment(&tractor, 1, 0x100000);
	return true;
}

bool TractorManager::tractor_in(IObjRW* l)
{
	if (!l || tractor == SUBOBJ_ID_NONE)
	{
		return false;
	}
	if (loot.get() && l->get_id() == loot.get()->get_id())
	{
		return false;
	}
	loot = l;
	return state->ship.get()->tractor_single(tractor, loot.get(), -1) == 0;
}

bool TractorManager::stop()
{
	if (!loot.get() || tractor == SUBOBJ_ID_NONE)
	{
		return false;
	}
	loot = nullptr;
	return state->ship.get()->toggle_item(tractor, false, -1) == 0;
}

// RepairManager

// An AI ship below at_damage_percent waits pre_delay, uses one, waits
// post_delay.
void PotionHelper::update(float dt, IObjRW* ship)
{
	if (ship->is_player())
	{
		return;
	}

	time += dt;
	switch (state)
	{
	case 0:
		if (count > 0 && get_level(ship) <= at_damage_percent)
		{
			time = 0.0f;
			state = 1;
		}
		break;

	case 1:
		if (time >= pre_delay)
		{
			ship->use_item(id, 1, -1);
			time = 0.0f;
			state = 2;
		}
		break;

	case 2:
		if (time >= post_delay)
		{
			state = 0;
			time = 0.0f;
		}
		break;
	}
}

bool RepairManager::cargo(const unsigned short& id, const Archetype::Equipment* arch, unsigned int count)
{
	const Archetype::AClassType type = arch->get_class_type();
	if (type == Archetype::REPAIR_KIT)
	{
		hull.id = id;
		hull.count += count;
	}
	else if (type == Archetype::SHIELD_BATTERY)
	{
		shield.id = id;
		shield.count += count;
	}
	return true;
}

bool RepairManager::init(PilotState* s)
{
	if (!s->ship.get())
	{
		return false;
	}
	state = s;
	time = 0.0f;
	hull.count = 0;
	shield.count = 0;
	state->ship.get()->enumerate_cargo(this);
	return true;
}

void RepairManager::update(float dt)
{
	time += dt;
	if (time > CARGO_CHECK_TIME)
	{
		time = 0.0f;
		hull.count = 0;
		shield.count = 0;
		state->ship.get()->enumerate_cargo(this);
	}
	hull.update(dt, state->ship.get());
	shield.update(dt, state->ship.get());
}

// The repair keys of the personality (the formation leader's when it makes
// this ship tougher).
bool RepairManager::set_personality()
{
	if (state)
	{
		const pub::AI::Personality& p = get_personality_source(state)->personality;
		hull.pre_delay = p.repair.use_hull_repair_pre_delay;
		hull.post_delay = p.repair.use_hull_repair_post_delay;
		hull.at_damage_percent = p.repair.use_hull_repair_at_damage_percent;
		shield.pre_delay = p.repair.use_shield_repair_pre_delay;
		shield.post_delay = p.repair.use_shield_repair_post_delay;
		shield.at_damage_percent = p.repair.use_shield_repair_at_damage_percent;
	}
	return true;
}
