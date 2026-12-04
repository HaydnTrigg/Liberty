#pragma once

#ifndef PATHFINDMANAGER_H
#define PATHFINDMANAGER_H

#include <float.h>
#include <math.h>
#include <stdlib.h>

#include <x86math/3dMath.h>

#include "BaseWatcher.h"
#include "Common.h"
#include "IObjRW.h"

/*
 * PathfindManager.h
 *
 * The path finder of a ship's AI (IBehaviorManager::pathfindManager): it
 * keeps the ship to its user zone (a sphere around a position or an
 * object, or a box, which the server sets: pub::AI::SubmitState), steers it
 * round the obstacles in its way and towards its goal (a point, a dock).
 * Only the user zone's members are exported; the rest is Common.dll's (the
 * pilot's code).
 */

class IBehaviorManager;
struct IObjDB;

// A random number from 0 up to 'scale'.
inline float random_fraction(float scale)
{
	return rand() * (1.0f / 32768.0f) * scale;
}

// The steering of an AI pilot by probe rays. Every update casts one ray
// ahead of the ship (circling round its axis); while it meets an obstacle
// three random rays more are cast and their hits remembered for a second;
// the way to steer is off the remembered hits.
class PathfindRay
{
public:
	// A remembered hit: its life (seconds left, 0 when free), position and
	// normal.
	struct Hit
	{
		Hit()
		{
			life = 0.0f;
		}

		float life;
		Vector position;
		Vector normal;
	};

	// The hits of the last second.
	struct Memory
	{
		Memory() : next(0)
		{
		}

		// Away from the hits, along their normals.
		bool get_direction(const Transform& xform, Vector& dir);

		// The hits age by dt.
		void update(float dt);

		// A free hit, else the one that dies first.
		Hit* get_hit();

		Hit hits[25];
		int next;					// where update looks for a free hit first
	};

	// What the rays found.
	struct Blocker
	{
		Blocker()
		{
			reset();
		}

		// No obstacle and no avoidance.
		void reset()
		{
			avoiding = false;
			blocked = false;
			obstacle = 0;
			speed_ratio = 0.0f;
			hold_time = 0.0f;
		}

		bool avoiding;				// nothing to report without it
		Vector hit_position;		// the obstacle hit within range
		Vector hit_normal;
		unsigned int obstacle;		// the id of the object in the way
		Vector direction;			// the way to steer (get_direction)
		Vector point;				// the point to steer at (get_point)
		bool blocked;				// an obstacle is in the ray
		float hold_time;			// 1 while avoiding
		float speed_ratio;			// the obstacle's distance against the speed (get_throttle)
	};

	PathfindRay()
	{
	}

	// Something is in the way.
	bool is_blocked() const
	{
		return blocker.avoiding || blocker.blocked;
	}

	void init(IBehaviorManager* m);
	void update(float dt);

	// 1 unless avoiding: 0.4 - 0.8 by the speed ratio.
	float get_throttle();

	// While avoiding: the way to steer / the point to steer at.
	bool get_direction(Vector& dir, unsigned int& obstacle);
	bool get_point(Vector& point, unsigned int& obstacle);

	IBehaviorManager* manager;
	unsigned int system;			// the system the rays are cast in (0: none; PathfindManager::connect)
	float length;					// how far the nose is ahead of the center
	float width;					// the larger of the ship's x and y sizes
	float time;
	Memory memory;
	Blocker blocker;
};

class PathfindManager
{
public:
	// A box in its frame (the user zone's type 1; the zones of a system use
	// the same geometry).
	struct Box
	{
		// The point of the box nearest to p (p in the box's frame): p
		// clamped to the box when it is outside (true), else p moved onto the
		// nearest face (false).
		bool get_closest_point(const Vector& p, Vector& q) const
		{
			bool outside = false;

			const float dx = fabsf(p.x) - extent.x;
			if (dx >= 0.0f)
			{
				q.x = static_cast<float>(_copysign(extent.x, p.x));
				outside = true;
			}
			else
			{
				q.x = p.x;
			}

			const float dy = fabsf(p.y) - extent.y;
			if (dy >= 0.0f)
			{
				q.y = static_cast<float>(_copysign(extent.y, p.y));
				outside = true;
			}
			else
			{
				q.y = p.y;
			}

			const float dz = fabsf(p.z) - extent.z;
			if (dz >= 0.0f)
			{
				q.z = static_cast<float>(_copysign(extent.z, p.z));
				outside = true;
			}
			else
			{
				q.z = p.z;
			}

			if (!outside)
			{
				if (dx >= dy)
				{
					if (dx >= dz)
					{
						q.x = static_cast<float>(_copysign(extent.x, p.x));
					}
					else
					{
						q.z = static_cast<float>(_copysign(extent.z, p.z));
					}
				}
				else if (dy >= dz)
				{
					q.y = static_cast<float>(_copysign(extent.y, p.y));
				}
				else
				{
					q.z = static_cast<float>(_copysign(extent.z, p.z));
				}
			}
			return outside;
		}

		// The squared distance of p (world frame) from the box, negative
		// inside.
		float get_distance_squared(const Vector& p) const
		{
			const Vector local = (p - xform.get_position()) * xform.get_orientation();
			Vector closest;
			const bool outside = get_closest_point(local, closest);
			const Vector delta = local - closest;
			float distance = delta.magnitude_squared();
			if (!outside)
			{
				distance = -distance;
			}
			return distance;
		}

		bool contains(const Vector& p) const
		{
			return get_distance_squared(p) < 0.0f;
		}

		Transform xform;
		Vector extent;				// half the edge lengths
	};

	// A sphere (the user zone's types 0 and 2).
	struct Sphere
	{
		// The distance of p from the surface, negative inside.
		float get_distance(const Vector& p) const
		{
			const Vector d = p - center;
			return d.magnitude() - radius;
		}

		Vector center;
		float radius;
	};

	struct UserZone
	{
		int type;					// 0 a sphere, 1 a box, 2 a sphere around an object
		int exclude;				// keep out of the zone, not in it
		Sphere sphere;				// types 0 and 2
		Box box;					// type 1
		unsigned int object;		// type 2
	};

	// A segment: a start and the vector to the end.
	struct Segment
	{
		Segment()
		{
		}

		Vector start;
		Vector delta;
	};

	// The swept sphere an obstacle is taken for.
	struct Capsule
	{
		// The midpoint of the axis.
		Vector get_center() const
		{
			return axis.start + axis.delta * 0.5f;
		}

		float radius;
		Segment axis;
	};

	// The last eight obstacles and their capsules.
	struct ObstacleCache
	{
		ObstacleCache()
		{
			for (int i = 0; i < 8; i++)
			{
				ids[i] = 0;
			}
			next = 0;
		}

		int next;					// the slot the next new obstacle takes
		unsigned int ids[8];
		Capsule capsules[8];
	};

	// The way round the obstacle found last.
	struct Avoidance
	{
		Avoidance()
		{
			reset();
		}

		void reset()
		{
			state = 3;
			object = 0;
			direction.zero();
			sharp_turn = false;
			in_atmosphere = false;
		}

		int state;					// 0 / 1 / 2 a way found, 3 none (find_path)
		unsigned int object;		// the obstacle
		Vector direction;
		bool sharp_turn;			// the way round is far off the heading (no cruise meanwhile)
		bool in_atmosphere;			// the ship is inside the obstacle ship's atmosphere
		Capsule capsule;			// the obstacle's
	};

	// A period and the time into it.
	struct Timer
	{
		Timer()
		{
			time = 0.0f;
			period = 1.0f;
		}

		// A new period, and a random time into it.
		void set(float p)
		{
			period = p;
			time = random_fraction(period);
		}

		// True when a period ended.
		bool update(float interval)
		{
			time += interval;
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

	// What the pilot steers for.
	struct Goal
	{
		Goal()
		{
			type = 0;
			object.set(nullptr);
			nudge.zero();
			point.zero();
			blocked = false;
			throttle = 1.0f;
			kind = 0;
		}

		int type;					// flags (1: the nudge is in use)
		Watcher<IObjRW> object;
		Vector nudge;				// towards a dock target (update_goal)
		Vector point;				// the point to steer for (get_steering)
		bool blocked;				// get_steering found a way round
		float throttle;				// get_steering's
		int kind;					// get_steering's kind (4: a dock target)
	};

	COMMON_DEC void clear_user_zone();

	COMMON_DEC bool get_user_zone(UserZone& zone)
	{
		if (has_user_zone)
		{
			zone = user_zone;
			return true;
		}
		return false;
	}

	COMMON_DEC void submit_user_zone(const UserZone& zone);

	// 'what': bit 0 / bit 1 select the switches give_way / avoid_obstacles.
	void set_avoidance(bool enable, int what);

	// The obstacle the path finder steers round.
	bool get_obstacle(unsigned int& id)
	{
		if (obstacle == 0)
		{
			return false;
		}
		id = obstacle;
		return avoiding;
	}

	PathfindManager(IBehaviorManager* mgr);
	void measure_speeds();
	void connect(IObjDB* db);

	// True without a user zone ('radius' is not read).
	bool in_user_zone(const Vector& position, const float& radius);
	bool get_obstacle_capsule(IObjRW* obj, Capsule& capsule);
	int get_way_round(const Capsule& capsule, const Vector& goal, const Transform& xform, Vector& way, bool facing);
	void update_avoidance(float interval);
	int find_path();
	void update_goal();
	void update(float interval);
	int get_steering(Vector& position, float& throttle, int& kind);

	// 0 while the ship has to fly back into its user zone ('direction' the
	// way back), 2 without a user zone.
	int get_user_zone_direction(Vector& direction);
	int get_zone_direction(Vector& direction);
	int find_dock_target(Vector& position, IObjRW*& target, unsigned int id);

	// Whether the ship may cruise.
	bool is_clear();

	int flags;						// 1: the system's properties at the ship (0x7000), 8: blocked
	unsigned long properties;		// the system's properties at the ship
	bool has_user_zone;
	UserZone user_zone;
	unsigned int target;			// the object flown at
	ObstacleCache cache;
	Avoidance avoidance;
	float avoid_time;
	Vector avoid_direction;
	bool path_valid;
	Vector destination;				// the destination find_path worked for
	IBehaviorManager* owner;
	unsigned int ship_type;			// IObjInspect::get_type of the ship
	Watcher<IObjRW> unknown1C8;
	Vector unknown1D0;
	int unknown1DC;
	Timer properties_timer;
	Timer rays_timer;
	int unknown1F0;
	float top_speed;				// the ship's speed at full throttle
	float stop_distance;			// the distance to stop from top_speed
	float stop_distance_300;		// the distance to stop from 300 (half of it widens the obstacle capsules)
	Vector goal_position;
	Timer goal_timer;
	Goal goal;
	bool ramp_nudge;				// the give-way nudge is ramped (else set at once: a cruising ship giving way to a non-ship)
	bool enabled;					// SetFlagParams' flag 0: the path finder works
	int dock_id;
	bool give_way;					// set_avoidance bit 0: giving way to the object ahead (find_dock_target)
	int unknown250;					// object types (0x7F0000)
	bool avoid_obstacles;			// set_avoidance bit 1: steering round obstacles (find_path, rays)
	bool dock_found;
	unsigned int dock_object;
	int steering;					// the kind get_steering handed out last
	unsigned int obstacle;			// the object found in the way
	bool avoiding;
	PathfindRay rays;
};

#endif // PATHFINDMANAGER_H
