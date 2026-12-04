#include <float.h>
#include <math.h>

#include <algorithm>

#include <x86math/3dMath.h>

#include <Common/CObject.h>
#include <Common/CSimple.h>
#include <Common/Geometry.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjDB.h>
#include <Common/IObjRW.h>
#include <Common/ISpatialPartition.h>
#include <Common/PathfindManager.h>
#include <Common/PhySys.h>
#include <Common/ScanList.h>
#include <Common/Universe.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"
#include "AiMisc.h"

/*
 * PathfindManager.cpp
 *
 * An AI pilot's path finder (IBehaviorManager::pathfindManager): the user
 * zone the server sets, the obstacle in the way to the destination and the
 * way round it, the object to give way to (the dock target), and what the
 * pilot steers for (get_steering): the way back into the user zone, the way
 * round the obstacle or the probe rays' escape.
 */

namespace
{
	// The time the ship's stop distances are measured over.
	const float STOP_TIME = 1000.0f;

	// How long a way round an obstacle is kept after it was found.
	const float AVOID_TIME = 4.0f;

	// The behaviours that fly on without a destination (2000 ahead of the
	// ship is taken for it).
	const int FREE_FLIGHT_BEHAVIORS[] = { 1, 3, 5, 11, 13, 18 };

	// v turned towards 'to' by the fraction t of the angle between them,
	// about their common normal; 'to' itself when they are (nearly) parallel.
	Vector turn_toward(const Vector& from, const Vector& to, float t)
	{
		const float cosine = dot_product(from, to);
		if (cosine > 0.999f)
		{
			return to;
		}
		const Quaternion q(cross_product(from, to), acosf(cosine) * t);
		return Matrix(q) * from;
	}

	// v turned towards 'to' by 'angle' (radians), about their common normal;
	// 'to' itself when they are (nearly) parallel.
	Vector rotate_toward(const Vector& v, const Vector& to, float angle)
	{
		if (dot_product(v, to) > 0.999f)
		{
			return to;
		}
		const Quaternion q(cross_product(v, to), angle);
		return Matrix(q) * v;
	}

	// The behaviours the path finder rests in: idle, launch, the player's
	// free flight, none.
	bool without_pathfinding(int behavior)
	{
		return behavior == BEHAVIOR_IDLE || behavior == BEHAVIOR_LAUNCH || behavior == BEHAVIOR_FREE_FLIGHT ||
			behavior == BEHAVIOR_NONE;
	}
}

PathfindManager::PathfindManager(IBehaviorManager* mgr) : has_user_zone(false), obstacle(0), avoiding(false)
{
	owner = mgr;
	unknown1F0 = 0;
	enabled = true;
	dock_id = -1;
	give_way = true;
	unknown250 = 0x7F0000;
	avoid_obstacles = true;
	target = 0;
	unknown1C8 = nullptr;
	unknown1D0.zero();
	unknown1DC = 0;
	flags = 0;
	top_speed = 80.0f;
	stop_distance = 0.0f;
	stop_distance_300 = 0.0f;
	owner->owner.get()->get_type(ship_type);
	rays.init(owner);
	rays.system = 0;
	goal_position.zero();
	properties_timer.set(1.0f);
	rays_timer.set(0.5f);
	goal_timer.set(0.1f);
	ramp_nudge = false;
	properties = 0;
	dock_found = false;
	dock_object = 0;
	steering = 0;
	avoid_time = 0.0f;
	path_valid = false;
	measure_speeds();
	avoid_direction.set(0.0f, 1.0f, 0.0f);
}

// The ship's top speed and its stop distances.
void PathfindManager::measure_speeds()
{
	const IObjRW* ship = owner->owner.get();
	const float speed = ship->get_speed(1.0f, IObject::ThrustEquipType_Normal);
	top_speed = speed;
	if (speed == -1.0f)
	{
		stop_distance = 0.0f;
		stop_distance_300 = 0.0f;
	}
	else
	{
		stop_distance = ship->get_distance_travelled(0.0f, speed, STOP_TIME, IObject::ThrustEquipType_Normal);
		stop_distance_300 = ship->get_distance_travelled(0.0f, 300.0f, STOP_TIME, IObject::ThrustEquipType_Normal);
	}
}

void PathfindManager::connect(IObjDB* db)
{
	rays.system = db ? db->get_system()->get_id() : 0;
}

void PathfindManager::submit_user_zone(const UserZone& zone)
{
	has_user_zone = true;
	user_zone = zone;
}

void PathfindManager::clear_user_zone()
{
	has_user_zone = false;
}

// The sphere zones test the ship's center, the box the position given.
bool PathfindManager::in_user_zone(const Vector& position, const float&)
{
	if (!has_user_zone)
	{
		return true;
	}

	const Vector ship = TurnHelper::get_center(owner->owner.get());
	const float radius_squared = user_zone.sphere.radius * user_zone.sphere.radius;
	bool inside = false;
	switch (user_zone.type)
	{
	case 0:
		inside = (ship - user_zone.sphere.center).magnitude_squared() < radius_squared;
		break;

	case 1:
		inside = user_zone.box.contains(position);
		break;

	case 2:
	{
		IObjDB* db = owner->db;
		if (!db)
		{
			return false;
		}
		IObjRW* obj = db->find_object(user_zone.object);
		if (!obj)
		{
			return false;
		}
		inside = (ship - obj->get_position()).magnitude_squared() < radius_squared;
		break;
	}
	}

	return user_zone.exclude ? !inside : inside;
}

// The obstacle as a capsule along the longest axis of its extents (in the
// world frame), or the sphere of its physical radius (or atmosphere) when it
// has no extents.
bool PathfindManager::get_obstacle_capsule(IObjRW* obj, Capsule& capsule)
{
	const Transform& xform = obj->get_transform();
	Vector mn, mx;
	if (obj->get_archetype_extents(mn, mx) != 0)
	{
		float radius = 0.0f;
		Vector center;
		obj->get_physical_radius(radius, center);
		capsule.axis.start = center;
		capsule.axis.delta.set(0.0f, 1.0f, 0.0f);
		capsule.radius = radius;

		float atmosphere = 0.0f;
		obj->get_atmosphere_range(atmosphere);
		if (atmosphere > radius)
		{
			capsule.radius = atmosphere;
		}
		return true;
	}

	const Vector center = (mn + mx) * 0.5f;
	const float sx = mx.x - mn.x;
	const float sy = mx.y - mn.y;
	const float sz = mx.z - mn.z;
	if (sx > sy && sx > sz)
	{
		capsule.axis.start = Vector(mn.x, center.y, center.z);
		capsule.axis.delta = Vector(mx.x, center.y, center.z) - capsule.axis.start;
		capsule.radius = (std::max)(sy, sz) * 0.5f;
	}
	else if (sy > sx && sy > sz)
	{
		capsule.axis.start = Vector(center.x, mn.y, center.z);
		capsule.axis.delta = Vector(center.x, mx.y, center.z) - capsule.axis.start;
		capsule.radius = (std::max)(sx, sz) * 0.5f;
	}
	else
	{
		capsule.axis.start = Vector(center.x, center.y, mn.z);
		capsule.axis.delta = Vector(center.x, center.y, mx.z) - capsule.axis.start;
		capsule.radius = (std::max)(sx, sy) * 0.5f;
	}
	capsule.axis.start = xform.rotate_translate(capsule.axis.start);
	capsule.axis.delta = xform.rotate(capsule.axis.delta);
	return true;
}

// A way past the capsule from the ship (xform) to the goal: 0 ('way' set),
// 1 nothing in the way, 2 the goal is nearer than the obstacle, 3 none found.
int PathfindManager::get_way_round(const Capsule& capsule, const Vector& goal, const Transform& xform, Vector& way,
	bool facing)
{
	const Vector mid = capsule.get_center();
	Vector dir = xform.translation - mid;
	dir.normalize();
	Vector hit;
	if (!intersect_capsule(mid, dir, capsule, hit))
	{
		return 3;
	}

	// The directions from the obstacle to the ship and to the goal, and from
	// the ship to the goal; nothing in the way when one of them is too short.
	Vector to_ship = xform.translation - mid;
	const float ship_dist = to_ship.magnitude();
	if (ship_dist < 1.0f)
	{
		return 1;
	}
	to_ship /= ship_dist;

	Vector to_goal = goal - mid;
	const float goal_dist = to_goal.magnitude();
	if (goal_dist < 1.0f)
	{
		return 1;
	}
	to_goal /= goal_dist;

	Vector ahead = goal - xform.get_position();
	const float ahead_dist = ahead.magnitude();
	if (ahead_dist < 1.0f)
	{
		return 1;
	}
	ahead /= ahead_dist;

	// The ship and the goal on the same side (and the ship heading for it).
	if (dot_product(to_ship, to_goal) > 0.9f)
	{
		if (!facing || !(dot_product(ahead, -xform.get_k()) < 0.85f))
		{
			return 1;
		}
	}

	if (fast_length(xform.translation - mid) > fast_length(hit - mid) * 1.2f)
	{
		return 2;
	}

	if (fast_length(goal - xform.translation) > 100.0f)
	{
		const Vector side = rotate_toward(to_ship, to_goal, 0.3f);
		if (!intersect_capsule(mid, side, capsule, way))
		{
			return 3;
		}
	}
	else
	{
		way = goal;
	}
	return 0;
}

// A way round lasts AVOID_TIME and turns back towards the destination as it
// runs out.
void PathfindManager::update_avoidance(float interval)
{
	const int found = find_path();
	const Transform& xform = owner->owner.get()->get_transform();
	if (found == 0)
	{
		avoid_direction = avoidance.direction;
		avoid_time = AVOID_TIME;
	}
	else if (found == 1 || (avoid_time -= interval) < 0.0f || !path_valid)
	{
		avoid_time = 0.0f;
		avoidance.reset();
	}
	else
	{
		Vector dir = destination - xform.translation;
		dir.normalize();
		const float t = (AVOID_TIME - avoid_time) * (1.0f / AVOID_TIME);
		avoidance.object = 0;
		avoidance.sharp_turn = false;
		avoidance.state = 2;
		avoidance.direction = turn_toward(avoid_direction, dir, t);
	}
}

// The obstacle in the way to the destination and the way round it
// (avoidance): 0 a way round, 2 / 3 get_way_round's, 4 nothing to avoid.
int PathfindManager::find_path()
{
	avoidance.reset();
	obstacle = 0;
	avoiding = false;

	Vector dest = goal_position;
	destination = dest;
	const int behavior = owner->behaviorID;
	if (behavior == BEHAVIOR_FORMATION)
	{
		return 4;
	}

	const bool free_flight =
		std::find(std::begin(FREE_FLIGHT_BEHAVIORS), std::end(FREE_FLIGHT_BEHAVIORS), behavior) != std::end(FREE_FLIGHT_BEHAVIORS);

	const Transform& xform = owner->owner.get()->get_transform();
	if (dest.magnitude_squared() < 1.0f)
	{
		if (!free_flight)
		{
			path_valid = false;
			return 4;
		}
		dest = xform.rotate_translate(Vector(0.0f, 0.0f, -2000.0f));
	}
	path_valid = true;

	float throttle = 1.0f;
	owner->owner.get()->get_throttle(throttle);
	if (throttle < 0.1f)
	{
		return 4;
	}

	const ScanList* scan = nullptr;
	GetPilotState(owner)->surroundings.get_scanlist(scan, 0xFD58);
	if (!scan)
	{
		return 4;
	}

	ISpatialPartition::Result<0x800> found;
	if (ISpatialPartition* spatial = owner->db->get_spatial(7))
	{
		spatial->query(ISpatialPartition::Sphere(xform.translation, 20000.0f), found);
	}

	// The obstacle (of the scanned objects and the large ones within 20000)
	// whose capsule, grown by a margin and half the stop distance, holds the
	// ship, and the one nearest the destination of those. (As shipped, the
	// capsule cache is never filled - the ids are not stored -, so every
	// capsule is computed anew here.)
	float best = FLT_MAX;
	IObjRW* best_obj = nullptr;
	Capsule best_capsule;
	for (int pass = 0; pass < 2; pass++)
	{
		const unsigned int count = pass == 0 ? scan->count : found.count;
		const unsigned int types = pass == 0 ? 0xFD58 : 7;
		for (unsigned int i = 0; i < count; i++)
		{
			IObjRW* obj = pass == 0 ? scan->list[i].get() : found[i];
			if (!obj)
			{
				continue;
			}
			unsigned int type = 0;
			obj->get_type(type);
			if (!(type & types))
			{
				continue;
			}
			const bool ship = (type & 7) != 0;

			Capsule capsule;
			get_obstacle_capsule(obj, capsule);
			if (capsule.radius < 100.0f || capsule.radius > 20000.0f)
			{
				continue;
			}

			const float clearance = capsule.radius * 0.15f;
			const float margin = (std::max)(ship && free_flight ? 750.0f : 250.0f, clearance);
			capsule.radius += margin;
			capsule.radius += stop_distance_300 * 0.5f;
			if (in_capsule(xform.translation, capsule))
			{
				const float dist = fast_length(capsule.get_center() - dest);
				if (dist < best)
				{
					best = dist;
					best_capsule = capsule;
					best_obj = obj;
				}
			}
		}
	}

	if (!best_obj)
	{
		return 4;
	}

	// The goto behaviour's goal itself is no obstacle.
	if (behavior == 2 && fast_length(best_obj->get_position() - dest) <= 1.0f)
	{
		return 4;
	}

	obstacle = best_obj->get_id();
	avoiding = true;

	unsigned int type = 0;
	best_obj->get_type(type);
	const bool ship = (type & 7) != 0;
	if (ship)
	{
		// Inside a ship's atmosphere.
		const float dist = fast_length(best_obj->get_position() - xform.translation);
		float atmosphere = 0.0f;
		best_obj->get_atmosphere_range(atmosphere);
		if (dist <= atmosphere)
		{
			avoidance.in_atmosphere = true;
		}

		// In free flight the target is the destination; when it is close,
		// away from the obstacle.
		if (free_flight)
		{
			IObjRW* target_obj = nullptr;
			owner->owner.get()->get_target(target_obj);
			if (target_obj)
			{
				const Vector& pos = target_obj->get_position();
				if (fast_length(pos - xform.translation) > 500.0f)
				{
					dest = pos;
				}
				else
				{
					avoidance.capsule = best_capsule;
					avoidance.state = 1;
					avoidance.object = best_obj->get_id();
					avoidance.sharp_turn = true;
					Vector away = best_capsule.get_center() - xform.translation;
					away.normalize();
					avoidance.direction = -away;
					return 0;
				}
			}
		}
	}

	Vector way;
	if (in_capsule(dest, best_capsule) == 1)
	{
		const int result = get_way_round(best_capsule, dest, xform, way, avoidance.in_atmosphere);
		if (result)
		{
			return result;
		}
	}
	else
	{
		// The destination is outside the capsule: only an obstacle on the way
		// to it counts (a ship by its sphere and atmosphere plus 200, another
		// object by its geometry).
		if (ship)
		{
			float radius = 0.0f;
			float atmosphere = 0.0f;
			Vector center;
			best_obj->get_physical_radius(radius, center);
			best_obj->get_atmosphere_range(atmosphere);
			radius = (std::max)(radius, atmosphere) + 200.0f;
			Vector dir = dest - xform.translation;
			dir.normalize();
			if (intersect_sphere(xform.translation, dir, center, radius, nullptr) != 1)
			{
				return 4;
			}
		}
		else
		{
			PhySys::RayHit hit;
			CSimple* simple = CSimple::cast(const_cast<CObject*>(best_obj->cobject()));
			if (!PhySys::FindRayIntersect(simple, xform.translation, dest, &hit, 1))
			{
				return 4;
			}
		}

		const int result = get_way_round(best_capsule, dest, xform, way, false);
		if (result)
		{
			return result;
		}
	}

	avoidance.capsule = best_capsule;
	avoidance.state = 0;
	avoidance.object = best_obj->get_id();
	avoidance.sharp_turn = false;
	avoidance.direction = way - xform.translation;
	avoidance.direction.normalize();
	if (dot_product(-xform.get_k(), avoidance.direction) < 0.5f)
	{
		avoidance.sharp_turn = true;
	}
	return 0;
}

void PathfindManager::set_avoidance(bool enable, int what)
{
	if (what & 2)
	{
		avoid_obstacles = enable;
	}
	if (what & 1)
	{
		give_way = enable;
	}
	if (!enable)
	{
		if ((what & 1) && (goal.type & 1))
		{
			GetPilotState(owner)->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		}
		goal = Goal();
	}
}

// What to steer for: get_steering's point (type 2), else for the ships of
// types 0x130000 the nudge off the object to give way to (type 1).
void PathfindManager::update_goal()
{
	goal.object = nullptr;
	goal.type = 0;
	goal.point.zero();
	goal.nudge.zero();
	goal.throttle = 1.0f;
	goal.kind = 0;

	int kind;
	if (get_steering(goal.point, goal.throttle, kind) == 0)
	{
		goal.blocked = rays.blocker.blocked;
		goal.object = nullptr;
		goal.type = 2;
		goal.kind = kind;
	}
	else if (ship_type & 0x130000)
	{
		IObjRW* dock = nullptr;
		Vector nudge;
		if (find_dock_target(nudge, dock, target) == 0)
		{
			goal.object = dock;
			goal.kind = 4;
			bool cruise = false;
			owner->owner.get()->is_cruise_active(cruise);
			unsigned int type = 0;
			if (goal.object.get())
			{
				goal.object.get()->get_type(type);
			}

			// A cruising ship gives way to a ship with the nudge at once; the
			// others ramp it (update).
			ramp_nudge = !cruise || (type & 0x7F0000);
			if (!ramp_nudge)
			{
				GetPilotState(owner)->thrust.set_nudge_vec(nudge);
			}
			goal.type = 1;
			goal.nudge = nudge;
		}
	}
}

void PathfindManager::update(float interval)
{
	if (!(ship_type & 0x7F0000))
	{
		return;
	}

	const int behavior = owner->behaviorID;
	if (properties_timer.update(interval))
	{
		const Universe::ISystem* system = owner->db->get_system();
		properties = system->get_zone_properties(Geometry::Sphere(owner->owner.get()->get_position(), 20.0f));
		flags = 0;
		if (properties & 0x7000)
		{
			flags = 1;
		}
		if (rays.blocker.blocked)
		{
			flags |= 8;
		}
	}

	if (without_pathfinding(behavior))
	{
		rays.blocker.reset();
		avoidance.reset();
		return;
	}

	const int type = goal.type;
	if (goal_timer.update(interval))
	{
		update_goal();
	}
	if (goal.type & 1)
	{
		if (ramp_nudge)
		{
			GetPilotState(owner)->thrust.ramp_nudge_vec(goal.nudge, interval);
		}
	}
	else if (type & 1)
	{
		GetPilotState(owner)->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	}

	if (enabled && avoid_obstacles)
	{
		update_avoidance(interval);
		if (rays_timer.update(interval))
		{
			rays.update(rays_timer.period);
			rays_timer.period = rays.is_blocked() ? 0.1f : 0.5f;
		}
	}
}

// Where to steer for and how fast: the user zone first (kind 2), then the
// way round the obstacle (kind 3), then the rays' escape (kind 1). 0 when
// there is something to steer for, else 2.
int PathfindManager::get_steering(Vector& position, float& throttle, int& kind)
{
	if (!enabled || !avoid_obstacles)
	{
		return 2;
	}

	IObjRW* ship = owner->owner.get();
	Vector dir;
	if (get_user_zone_direction(dir) == 0)
	{
		kind = 2;
		steering = 2;
		position = dir * 100.0f + ship->get_transform().translation;
		return 0;
	}

	if (avoidance.state != 3)
	{
		const Transform& xform = ship->get_transform();
		position = avoidance.direction * 100.0f + xform.translation;
		throttle = TurnHelper::get_approach_throttle(ship, position, 0.0f, 0.0f);

		// In a ship's atmosphere the engine stops until the ship faces the
		// way round.
		if (avoidance.in_atmosphere && dot_product(-xform.get_k(), avoidance.direction) < 0.93f)
		{
			throttle = 0.0f;
		}
		kind = 3;
		steering = 3;
		if (position.magnitude_squared() > 1.0f)
		{
			return 0;
		}
	}
	else
	{
		Vector escape;
		unsigned int object;
		if (rays.get_point(escape, object) && object != target)
		{
			position = escape;
			throttle = rays.get_throttle();
			kind = 1;
			steering = 1;
			return 0;
		}
		kind = 0;
		steering = 0;
	}
	return 2;
}

int PathfindManager::get_user_zone_direction(Vector& direction)
{
	if (!has_user_zone)
	{
		return 2;
	}

	const Vector ship = TurnHelper::get_center(owner->owner.get());
	float dist = 0.0f;
	Vector dir;
	switch (user_zone.type)
	{
	case 1:
	{
		// Negative inside the box, as for a sphere.
		const float squared = user_zone.box.get_distance_squared(ship);
		dist = squared < 0.0f ? -sqrtf(-squared) : sqrtf(squared);
		dir = user_zone.box.xform.translation - ship;
		dir.normalize();
		break;
	}

	case 2:
	{
		// The sphere follows its object.
		IObjDB* db = owner->db;
		if (!db)
		{
			return 2;
		}
		IObjRW* obj = db->find_object(user_zone.object);
		if (!obj)
		{
			return 2;
		}
		user_zone.sphere.center = obj->get_position();
	}
		[[fallthrough]];

	case 0:
		dist = user_zone.sphere.get_distance(ship);
		dir = user_zone.sphere.center - ship;
		dir.normalize();
		break;

	default:
		// Another type: nothing to steer for (the distance stays 0).
		break;
	}

	if (!user_zone.exclude)
	{
		if (dist > 0.0f)
		{
			direction = dir;
			return 0;
		}
	}
	else if (dist < 0.0f)
	{
		direction = -dir;
		return 0;
	}
	return 2;
}

int PathfindManager::get_zone_direction(Vector& direction)
{
	return get_user_zone_direction(direction);
}

// The object to give way to (the surroundings' obstacle ahead, else what the
// rays are blocked by) and the direction away from it: 0, else 2.
int PathfindManager::find_dock_target(Vector& position, IObjRW*& dock, unsigned int id)
{
	if (!enabled || !give_way)
	{
		return 2;
	}

	PilotState* state = GetPilotState(owner);
	position.zero();
	dock_found = false;
	if (IObjRW* obj = state->surroundings.find_obstacle(id, dock_id))
	{
		position = TurnHelper::get_away_direction(&state->info, obj);
		dock = obj;
		dock_found = true;
		dock_object = obj->get_id();
		return 0;
	}

	unsigned int blocker = 0;
	if (rays.get_direction(position, blocker))
	{
		dock = owner->db->find_object(blocker);
		dock_found = true;
		dock_object = blocker;
		return 0;
	}
	return 2;
}

bool PathfindManager::is_clear()
{
	if (rays.blocker.blocked)
	{
		return false;
	}
	return !(avoidance.state != 3 && avoidance.sharp_turn);
}
