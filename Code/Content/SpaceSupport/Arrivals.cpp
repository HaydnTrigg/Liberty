#include "Directives.h"
#include "SpaceSupport/SpaceSupport.h"

/*
 * Arrivals.cpp
 *
 * Where a new group of NPC ships starts and how it arrives: on its zone's
 * patrol path or near the spawn (the random population), or by one of the
 * arrival methods an encounter's formation allows - out of a trade lane,
 * launched from a base or a large ship, flying in from far away - and the
 * home and destination of a new ship's route behaviour.
 */

namespace
{
	// The players' ships are kept this far from a new group, and a group
	// that docks or cruises in from the spawn.
	const float PLAYER_CLEARANCE = 2500.0f;

	// The objects a new ship may have as its home or destination: the
	// docking rings, jump gates and holes, stations and the large ships.
	const unsigned int ROUTE_OBJECT_TYPES = OBJ_DOCKING_RING | OBJ_GATES | OBJ_STATION | OBJ_CAPITAL | OBJ_MINING;

	// How far around the trade lane's ends the bases of a lane route are
	// looked for.
	const float LANE_BASE_RANGE = 20000.0f;

	// Any reputation, any object type (SystemInfo's pickers).
	const int ANY_REPUTATION = -1;
	const unsigned int ANY_TYPE = static_cast<unsigned int>(-1);

	// A path flown one way only, from its start in its direction
	// (SystemPatrolPath::usage).
	const unsigned int PATH_ONE_WAY = 0x10;

	// The obstacles of a new group: the players' ships of the system (but the
	// spawn's own) and the spawn's.
	void CollectObstacles(const SpawnLocation& spawn, SystemInfo* system, std::vector<SpawnObstacle>& obstacles,
		bool spawn_first)
	{
		if (spawn_first)
		{
			obstacles.insert(obstacles.end(), spawn.obstacles.begin(), spawn.obstacles.end());
		}
		for (MPlayer* player : system->get_players())
		{
			if (player->ship != nullptr && player->ship->get_id() != spawn.object->id)
			{
				obstacles.push_back(SpawnObstacle(player->ship->get_position(), PLAYER_CLEARANCE));
			}
		}
		if (!spawn_first)
		{
			obstacles.insert(obstacles.end(), spawn.obstacles.begin(), spawn.obstacles.end());
		}
	}

	// The orientation of ships at 'place' that face 'target' (their -z axis
	// points at it).
	Matrix FacingOrientation(const Vector& place, const Vector& target)
	{
		Vector back = place - target;

		back.normalize();

		Vector right = cross_product(Vector(0.0f, 1.0f, 0.0f), back);

		right.normalize();

		const Vector up = cross_product(back, right).normalize();

		return Matrix(right, up, back);
	}

	// The first ship of a group flies to its target first.
	void AddFirstGoto(std::list<NpcShipInfo>& ships, const Vector& target, float range)
	{
		COMPTR<NpcGotoDirective> directive;

		NewDirective(NPC_DIRECTIVE_GOTO_VEC, directive, 1);
		directive->set_target(target, range, -1.0f, 0, false, false);
		directive->op.keepMoving = true;
		ships.front().directives.add_front(directive);
	}

	// Method 8: the ships come in from far away along the spawn's direction
	// (or from near it, at random) and fly to a place clear of the obstacles
	// and the players' ships.
	bool ArriveCruise(const SpawnLocation& spawn, SystemInfo* system, const SystemZone* zone, const double& radius,
		MetaBehaviorRoute& arrival, std::list<NpcShipInfo>& ships)
	{
		const Vector& origin = spawn.transform.translation;
		std::vector<SpawnObstacle> obstacles;
		std::vector<const SystemZone*> zones;

		zones.push_back(zone);
		CollectObstacles(spawn, system, obstacles, true);

		Vector start;
		Vector end;
		float distance;

		if (spawn.velocity.fast_magnitude() <= 5.0f)
		{
			start = origin;
			distance = static_cast<float>(RandomFraction() * 50.0 + 2500.0);
			end = origin;
		}
		else
		{
			Vector direction = spawn.velocity;

			direction.normalize();
			start = origin + direction * static_cast<float>(spawn.velocity.fast_magnitude() * 2.5 + 2500.0);
			end = origin - direction * 5000.0f;

			const Vector way = (start - end).normalize();
			Vector side = cross_product(Vector(0.0f, 1.0f, 0.0f), way);

			if (side.x == 0.0 && side.y == 0.0 && side.z == 0.0)
			{
				start = origin;
				distance = static_cast<float>(RandomFraction() * 50.0 + 2500.0);
			}
			else
			{
				side.normalize();
				start += cross_product(way, side).normalize() * 150.0f;
				distance = 45.0f;
			}
		}

		if (!spawn.flag)
		{
			obstacles.push_back(SpawnObstacle(origin, PLAYER_CLEARANCE));
		}

		Vector position;
		Vector target;

		if (!FindOpenSpawnPlace(&obstacles, nullptr, nullptr, &zones, static_cast<float>(radius), start, distance, end, 50.0f,
			50.0f, position, target, system))
		{
			return false;
		}

		arrival.type = 8;
		arrival.patrol.start = position;
		arrival.patrol.target = target;
		ships.front().position = position;

		const Vector back = (position - target).normalize();
		const Vector right = cross_product(Vector(0.0f, 1.0f, 0.0f), back).normalize();
		const Vector up = cross_product(back, right).normalize();
		const Matrix orientation(right, up, back);

		for (NpcShipInfo& ship : ships)
		{
			ship.orientation = orientation;
		}

		// The first ship comes 50 above the others.
		ships.front().position += cross_product(back, right).normalize() * 50.0f;
		AddFirstGoto(ships, target, 401.0f);
		return true;
	}

	// Methods 2 - 6: a single ship launches from a base (a moor, a berth, a
	// jump gate) near the spawn; three bases are tried.
	bool ArriveDock(const SpawnLocation& spawn, SystemInfo* system, const std::vector<bool>& methods,
		MetaBehaviorRoute& arrival, unsigned int affiliation, std::list<NpcShipInfo>& ships)
	{
		if (ships.size() != 1)
		{
			return false;
		}

		unsigned int types = (methods[3] ? OBJ_DOCKING_RING : 0) | (methods[4] ? OBJ_JUMP_GATE : 0) |
			(methods[6] ? OBJ_CAPITAL : 0) | (methods[5] ? OBJ_STATION : 0);

		// Away from the spawn: no gates, no docking rings.
		if (spawn.flag)
		{
			types &= ~(OBJ_GATES | OBJ_DOCKING_RING);
		}

		VectorSet<unsigned int>& members = ships.front().members;
		bool usable = true;
		float radius = 0.0f;
		bool near_only = false;

		if (members.contains(SHIPCLASS_CAN_USE_SMALL_MOORS) || members.contains(SHIPCLASS_CAN_USE_MEDIUM_MOORS) ||
			members.contains(SHIPCLASS_CAN_USE_LARGE_MOORS))
		{
			radius = 4000.0f;
		}
		else if (members.contains(SHIPCLASS_CAN_USE_BERTHS) && !spawn.flag)
		{
			radius = g_dock_arrival_range;
			near_only = true;
		}
		else if (!spawn.flag && (types & OBJ_GATES) != 0)
		{
			radius = g_dock_arrival_range;
			near_only = true;
		}
		else
		{
			usable = false;
		}

		const Vector& origin = spawn.transform.translation;
		const float near_squared = g_dock_arrival_range * g_dock_arrival_range;
		const float far_squared = 3500.0f * 3500.0f;
		std::vector<SpawnObstacle> obstacles;
		bool found = false;

		arrival.home = 0;
		for (int tries = 0; tries < 3 && !found && usable; tries++)
		{
			arrival.home = system->pick_dock_target(members, ANY_REPUTATION, affiliation, arrival.home, origin, radius,
				types);
			if (IsNullID(arrival.home))
			{
				continue;
			}

			Vector position;
			Matrix orientation;

			pub::SpaceObj::GetLocation(arrival.home, position, orientation);
			if (obstacles.empty())
			{
				CollectObstacles(spawn, system, obstacles, true);
			}
			if (!CheckObstacles(position, &obstacles, true, false))
			{
				continue;
			}

			// A berth or gate near the spawn; a moor farther away, or near
			// it for a spawn away from the players.
			const float distance = (position - origin).magnitude_squared();

			if (near_only ? distance > near_squared : (spawn.flag ? distance > far_squared : distance < far_squared))
			{
				continue;
			}
			arrival.type = 2;
			found = true;
		}
		return found;
	}

	// Method 1: the ships come out of a trade lane clear of the obstacles.
	bool ArriveLaunch(const SpawnLocation& spawn, SystemInfo* system, const SystemZone* zone, MetaBehaviorRoute& arrival,
		std::list<NpcShipInfo>& ships)
	{
		const float range = spawn.zone_kind != 2 ? 3750.0f : 0.0f;
		unsigned int entry;
		unsigned int exit;
		Vector position;
		Matrix orientation;

		FindLaneSpawn(system, zone, &spawn, entry, exit, position, orientation, range);
		if (entry == 0)
		{
			return false;
		}

		Vector entry_position;
		Matrix entry_orientation;

		pub::SpaceObj::GetLocation(entry, entry_position, entry_orientation);
		if (!CheckObstacles(entry_position, &spawn.obstacles, true, false))
		{
			return false;
		}

		arrival.ring = entry;
		arrival.ring2 = exit;
		arrival.type = 1;
		ships.front().position = position;
		ships.front().orientation = orientation;

		COMPTR<NpcInstantTradelaneDirective> directive;

		CreateDirective(NPC_DIRECTIVE_INSTANT_TRADELANE, directive);
		directive->set_target(entry, range, exit);
		ships.front().directives.add_front(directive);
		return true;
	}

	// A random one of the points of a patrol path an object is near, among
	// those from 'min' to 'max'. As shipped, when none of them is in the
	// range the object's last point is taken (what the emptied list still
	// held).
	int PickObjectPoint(PatrolPath* path, unsigned int object, int min, int max, int point)
	{
		std::vector<int> points;
		std::vector<int> inside;

		path->get_object_points(object, points);
		for (int index : points)
		{
			if (index >= min && index <= max)
			{
				inside.push_back(index);
			}
		}

		const int pick = RandomIndex(static_cast<int>(inside.size()));

		if (!inside.empty())
		{
			return inside[pick];
		}
		// (The shipped code reads a list without points here; the port
		// keeps 'point'.)
		return !points.empty() ? points.back() : point;
	}
}

void SetNpcRoute(SystemInfo* system, MetaBehaviorRoute* route, NpcShipInfo* info)
{
	MetaBehaviorParams* params = static_cast<MetaBehaviorParams*>(info->behavior.ptr);
	const bool wander = params->type == MB_WANDER;
	VectorSet<unsigned int>& classes = info->members;
	const unsigned int affiliation = info->rep->get_affiliation();
	const Vector anywhere(0.0f, 0.0f, 0.0f);
	unsigned int home = 0;
	unsigned int destination = 0;

	if (route->type == 2)
	{
		// From a base: the destination one of the path's objects, or any
		// object of the system.
		home = route->home;
		if (wander)
		{
			destination = home;
		}
		else if (route->patrol.path != nullptr)
		{
			PatrolPath* path = route->patrol.path;
			int min = -1;
			int max = -1;

			// As shipped: -1 stands for the path's last point in pick_target,
			// but the points of the destination are compared with it as a
			// number.
			if ((path->usage & PATH_ONE_WAY) != 0)
			{
				if (route->patrol.path_direction == 1)
				{
					min = route->patrol.path_start;
				}
				else
				{
					min = 0;
					max = route->patrol.path_start;
				}
			}

			destination = system->pick_target(classes, ANY_REPUTATION, affiliation, home, *path, min, max, 0.0f, ANY_TYPE);
			route->patrol.path_end = PickObjectPoint(path, destination, min, max, route->patrol.path_end);
			if (destination == 0)
			{
				destination = home;
			}
		}
		else
		{
			destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, home, anywhere, -1.0f,
				ROUTE_OBJECT_TYPES);
		}
	}
	else if (route->type == 1)
	{
		// Out of a trade lane: home a base near the lane's end behind the
		// ship, the destination one near the end ahead (or near the far end
		// of a lane nearby).
		TradeLane* lane;
		Vector position;

		system->find_trade_lane(route->ring, lane);
		switch (system->get_lane_direction(route->ring, route->ring2))
		{
		case -1:
			position = lane->start;
			home = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, lane->end, LANE_BASE_RANGE,
				ROUTE_OBJECT_TYPES);
			break;

		case 0:
			return;

		case 1:
			position = lane->end;
			home = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, lane->start, LANE_BASE_RANGE,
				ROUTE_OBJECT_TYPES);
			break;
		}

		if (wander)
		{
			if (home == 0)
			{
				home = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, anywhere, -1.0f,
					ROUTE_OBJECT_TYPES);
			}
			destination = home;
		}
		else
		{
			VectorSet<const SystemLane*> lanes;

			system->find_lanes(position, LANE_BASE_RANGE, lanes);

			const bool only_lane = lanes.size() == 1;

			if (RandomChance(0.5f) || only_lane)
			{
				destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, home, position,
					LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
			}

			lanes.remove(lane);
			while (destination == 0 && !lanes.empty())
			{
				const int index = RandomIndex(static_cast<int>(lanes.size()));
				const SystemLane* near_lane = lanes[index];
				const bool start_nearer =
					(near_lane->start - position).magnitude_squared() < (near_lane->end - position).magnitude_squared();

				destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, home,
					start_nearer ? near_lane->end : near_lane->start, LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
				lanes.erase(lanes.begin() + index);
			}
			if (destination == 0)
			{
				destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, home, anywhere, -1.0f,
					ROUTE_OBJECT_TYPES);
			}
			if (home == 0)
			{
				home = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, destination, anywhere, -1.0f,
					ROUTE_OBJECT_TYPES);
			}
		}
	}
	else
	{
		// On a patrol path (both ends on it, the home in the part of the path
		// the ship has flown) or anywhere.
		PatrolPath* path = route->patrol.path;

		if (path != nullptr)
		{
			const int last = static_cast<int>(path->points.size()) - 1;
			const bool one_way = (path->usage & PATH_ONE_WAY) != 0;
			const bool forward = route->patrol.path_direction == 1;
			const int start = route->patrol.path_start;
			const int min = !one_way ? 0 : (forward ? start : 0);
			const int max = !one_way ? last : (forward ? last : start);

			destination = system->pick_target(classes, ANY_REPUTATION, affiliation, 0, *path, min, max, 0.0f, ANY_TYPE);
			route->patrol.path_end = PickObjectPoint(path, destination, min, max, route->patrol.path_end);

			int home_min;
			int home_max;

			if (path->loop)
			{
				home_min = start;
				home_max = route->patrol.path_end;
			}
			else
			{
				home_min = !one_way ? 0 : (forward ? 0 : start);
				home_max = !one_way ? last : (forward ? start : last);
			}

			home = system->pick_target(classes, ANY_REPUTATION, affiliation, destination, *path, home_min, home_max,
				5000.0f, ANY_TYPE);
			if (home == 0)
			{
				home = destination;
			}
		}
		else
		{
			if (RandomChance(0.5f))
			{
				destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, info->position,
					LANE_BASE_RANGE, ROUTE_OBJECT_TYPES);
			}
			if (destination == 0)
			{
				destination = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, 0, anywhere, -1.0f,
					ROUTE_OBJECT_TYPES);
			}
			home = system->pick_dock_target(classes, ANY_REPUTATION, affiliation, destination, anywhere, -1.0f,
				ROUTE_OBJECT_TYPES);
		}

		if (wander)
		{
			if (home == 0)
			{
				home = destination;
			}
			else if (destination == 0)
			{
				destination = home;
			}
		}
	}

	params->set_route(home, destination, info->members, info->rep->get_rep());
}

bool PlaceGroupSpawn(const SpawnLocation* spawn, SystemInfo* system, const SystemZone* zone, const double& max_distance,
	MetaBehaviorRoute* route, std::list<NpcShipInfo>& ships)
{
	const Vector& origin = spawn->transform.translation;
	std::vector<SpawnObstacle> obstacles;
	std::vector<const SystemZone*> zones;

	if (zone != nullptr)
	{
		zones.push_back(zone);
	}
	CollectObstacles(*spawn, system, obstacles, false);

	bool placed;
	Vector place;
	Vector target;

	// A patrol: a random segment of its path in the zone; without a path in
	// the zone it is placed in open space.
	PatrolPath* path = ships.front().behavior->type == MB_PATROL_PATH && zone != nullptr ? zone->get_path() : nullptr;
	std::vector<std::pair<unsigned int, unsigned int>> segments;

	if (path != nullptr)
	{
		path->get_zone_segments(zone->zone, segments);
	}

	if (!segments.empty())
	{
		obstacles.push_back(SpawnObstacle(origin, spawn->flag ? 200.0f : PLAYER_CLEARANCE));

		const std::pair<unsigned int, unsigned int>& segment = segments[RandomIndex(static_cast<int>(segments.size()))];

		placed = FindPathSpawnPlace(&obstacles, nullptr, nullptr, &zones, static_cast<float>(max_distance), origin,
			path->points[segment.first], path->points[segment.second], place, target, route->patrol.path_direction,
			system);
		if (placed)
		{
			route->patrol.path = path;
			route->patrol.path_start = route->patrol.path_direction == 1 ? segment.second : segment.first;
		}
	}
	else
	{
		// Around the spawn: near it (100 - 1875 away), or ahead of it out of
		// the players' sight.
		float radius;
		Vector position;
		Vector toward;

		if (spawn->flag)
		{
			radius = static_cast<float>(RandomFraction() * 1775.0 + 100.0);
			toward = position = origin;
			obstacles.push_back(SpawnObstacle(origin, 100.0f));
		}
		else
		{
			radius = static_cast<float>(RandomFraction() * 50.0 + 2500.0);
			position = origin + spawn->velocity * 5.0f;
			toward = origin + spawn->velocity * 7.0f;
			obstacles.push_back(SpawnObstacle(origin, PLAYER_CLEARANCE));
		}

		placed = FindOpenSpawnPlace(&obstacles, nullptr, nullptr, &zones, static_cast<float>(max_distance), position, radius,
			toward, 2000.0f, 500.0f, place, target, system);
	}

	if (!placed)
	{
		return false;
	}

	route->patrol.start = place;
	route->type = 7;
	route->patrol.target = target;
	ships.front().position = place;

	const Matrix orientation = FacingOrientation(place, target);

	for (NpcShipInfo& ship : ships)
	{
		ship.orientation = orientation;
	}

	AddFirstGoto(ships, target, ships.front().behavior->type == MB_PATROL_PATH ? 500.0f : 100.0f);
	return true;
}

bool ArriveEncounter(const SpawnLocation& spawn, SystemInfo* system, const SystemZone* zone, const double& radius,
	const std::vector<bool>& methods, MetaBehaviorRoute& arrival, const unsigned int& affiliation,
	std::list<NpcShipInfo>& ships)
{
	std::vector<bool> left(methods);

	// Away from the players also from the zone, and cruising in instead of a
	// trade lane unless the group patrols a path.
	if (spawn.flag)
	{
		left[7] = true;
		if (!ships.front().behavior || ships.front().behavior->type != MB_PATROL_PATH)
		{
			left[8] = true;
			left[1] = false;
		}
	}

	// The methods left are tried in a random order.
	while (arrival.type == 0)
	{
		if (std::find(left.begin(), left.end(), true) == left.end())
		{
			return false;
		}

		unsigned int pick = static_cast<int>(left.size()) * rand() / 32768;

		while (!left[pick % left.size()])
		{
			pick++;
		}

		switch (pick % left.size())
		{
		case 7:
			PlaceGroupSpawn(&spawn, system, zone, radius, &arrival, ships);
			left[7] = false;
			break;

		case 8:
			ArriveCruise(spawn, system, zone, radius, arrival, ships);
			left[8] = false;
			break;

		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
			ArriveDock(spawn, system, left, arrival, affiliation, ships);
			left[2] = left[3] = left[4] = left[5] = left[6] = false;
			break;

		case 1:
			ArriveLaunch(spawn, system, zone, arrival, ships);
			left[1] = false;
			break;
		}
	}
	return true;
}
