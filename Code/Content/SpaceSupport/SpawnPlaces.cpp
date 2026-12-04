#include <math.h>

#include <utility>

#include "SpaceSupport/SpaceSupport.h"

/*
 * SpawnPlaces.cpp
 *
 * The geometry of the places new NPC ships start at: clear of the objects of
 * the system (solars with a wider margin when the system's
 * "rpop_solar_detection" is on), of the players' ships and the other
 * obstacles, within the zones; the points the wanderers fly to.
 */

namespace
{
	// The distances a new ship keeps from the solars and the ships of the
	// system, and the extra margin of the planets and moons.
	const float SPAWN_SOLAR_CLEARANCE = 400.0f;
	const float SPAWN_SHIP_CLEARANCE = 600.0f;
	const float SPAWN_SOLAR_MARGIN = 200.0f;

	// The range of the scans for the objects around a place, how far apart
	// the places on a patrol path are tried, and how many of them.
	const float SPAWN_SCAN_RANGE = 200.0f;
	const float PATH_SPAWN_STEP = 200.0f;
	const int PATH_SPAWN_STEPS = 15;

	// What the scans look for.
	const unsigned int PLANETS = OBJ_MOON | OBJ_PLANET;
	const unsigned int SHIPS_AND_SOLARS = OBJ_SHIPS | OBJ_SOLARS;


	// Whether an object of the system (a ship or a solar) is within the scan
	// range of a place.
	bool HasObjectsNear(SystemInfo* system, const Vector& place)
	{
		unsigned int objects[32];
		unsigned int count;

		pub::System::ScanObjects(system->get_id(), objects, 32, place, SPAWN_SCAN_RANGE, SHIPS_AND_SOLARS, count);
		return count != 0;
	}

	// Whether a place is within 'max_distance' of every zone (-1: any
	// distance).
	bool IsWithinZones(const std::vector<const SystemZone*>* zones, float max_distance, const Vector& place)
	{
		if (zones == nullptr || max_distance == -1.0f)
		{
			return true;
		}
		for (const SystemZone* zone : *zones)
		{
			if (pub::Zone::GetDistance(zone->zone, place) > max_distance)
			{
				return false;
			}
		}
		return true;
	}

	// Whether a place is in one of the exclusion zones.
	bool IsExcluded(const std::vector<const SystemZone*>* exclusions, const Vector& place)
	{
		if (exclusions != nullptr)
		{
			for (const SystemZone* exclusion : *exclusions)
			{
				if (pub::Zone::ClassifyPoint(exclusion->zone, place) <= 1.0)
				{
					return true;
				}
			}
		}
		return false;
	}

	// Whether no ship of the system is within 300 of a place beyond its
	// radius. As shipped, the squares of the radius and the range are added.
	bool IsClearOfObjects(const Vector& position, SystemInfo* system)
	{
		const float range = 300.0f;
		unsigned int objects[64];
		unsigned int count;

		pub::System::ScanObjects(system->get_id(), objects, 64, position, range, OBJ_SHIPS, count);
		for (unsigned int i = 0; i < count; i++)
		{
			float radius;
			Vector center;

			if (pub::SpaceObj::GetRadius(objects[i], radius, center) == 0 &&
				(position - center).magnitude_squared() < radius * radius + range * range)
			{
				return false;
			}
		}
		return true;
	}

	// 256 points on a sphere of 'radius' around 'center' (16 x 16
	// directions).
	void GetSpherePoints(const Vector& center, const float& radius, Vector* points)
	{
		struct Directions
		{
			Directions()
			{
				for (int i = 0; i < 16; i++)
				{
					const double theta = i * (PI / 16);
					const double sine = sin(theta);

					for (int j = 0; j < 16; j++)
					{
						const double phi = j * (PI / 8.0);

						unit[j][i] = Vector(static_cast<float>(cos(phi) * sine), static_cast<float>(sin(phi) * sine),
							static_cast<float>(cos(theta)));
					}
				}
			}

			Vector unit[16][16];
		};

		static const Directions directions;

		for (int i = 0; i < 16; i++)
		{
			for (int j = 0; j < 16; j++)
			{
				points[i * 16 + j] = directions.unit[i][j] * radius + center;
			}
		}
	}
}

float GetSegmentDistance(const Vector& point, const Vector& start, const Vector& end, Vector& nearest)
{
	const Vector offset = point - start;
	const Vector segment = end - start;
	const float t = (offset.x * segment.x + offset.y * segment.y + offset.z * segment.z) / segment.magnitude_squared();

	if (t > 1.0f)
	{
		nearest = end;
	}
	else if (t < 0.0f)
	{
		nearest = start;
	}
	else
	{
		nearest = segment * t + start;
	}
	return (point - nearest).magnitude_squared();
}

// The solars around the middle of the way are scanned within the whole
// length of the way (at least 2000).
bool IsWayClear(const Vector& from, const Vector& to, SystemInfo* system)
{
	if (!GetRpopSolarDetection())
	{
		return true;
	}

	Vector way = to - from;
	float length = way.magnitude();

	if (length * 0.5f < SPAWN_SOLAR_CLEARANCE + SPAWN_SHIP_CLEARANCE)
	{
		length = (SPAWN_SOLAR_CLEARANCE + SPAWN_SHIP_CLEARANCE) * 2.0f;
	}

	const Vector middle = way * 0.5f + from;
	unsigned int objects[32];
	unsigned int count;

	pub::System::ScanObjects(system->get_id(), objects, 32, middle, length, OBJ_SOLARS, count);
	for (unsigned int i = 0; i < count; i++)
	{
		float radius;
		Vector center;
		unsigned int type;
		Vector nearest;

		pub::SpaceObj::GetRadius(objects[i], radius, center);
		pub::SpaceObj::GetType(objects[i], type);
		if ((type & PLANETS) != 0)
		{
			radius += SPAWN_SOLAR_MARGIN + SPAWN_SOLAR_CLEARANCE;
		}
		if (GetSegmentDistance(center, from, to, nearest) < radius * radius)
		{
			return false;
		}
	}
	return true;
}

// The middle of the solars whose reach (their radius, planets and moons with
// the clearance) and half 'radius' covers the position.
bool FindNearObject(unsigned int system, Vector position, float radius, Vector& nearest)
{
	unsigned int objects[32];
	unsigned int count;
	Vector found[32];
	int number = 0;

	pub::System::ScanObjects(system, objects, 32, position, (SPAWN_SHIP_CLEARANCE + SPAWN_SOLAR_CLEARANCE + radius) * 0.5f,
		OBJ_SOLARS, count);
	for (unsigned int i = 0; i < count; i++)
	{
		float reach;
		Vector center;
		unsigned int type;

		pub::SpaceObj::GetRadius(objects[i], reach, center);
		pub::SpaceObj::GetType(objects[i], type);
		if ((type & PLANETS) != 0)
		{
			reach += SPAWN_SOLAR_CLEARANCE;
		}
		reach += radius * 0.5f;
		if ((position - center).magnitude_squared() < reach * reach)
		{
			found[number++] = center;
		}
	}

	nearest = Vector(0.0f, 0.0f, 0.0f);
	if (number > 0)
	{
		const float scale = 1.0f / number;

		for (int i = 0; i < number; i++)
		{
			nearest += found[i] * scale;
		}
	}
	return number > 0;
}

void GetWanderPoints(const Vector& center, const float& min_radius, float max_radius, Vector* points)
{
	struct Circle
	{
		Circle()
		{
			for (int i = 0; i < 16; i++)
			{
				const float angle = i * (PI / 8);

				unit[i] = Vector(cosf(angle), 0.0f, sinf(angle));
			}
		}

		Vector unit[16];
	};

	static const Circle circle;

	for (int i = 0; i < 16; i++)
	{
		points[i] = circle.unit[i] * RandomBetween(min_radius, max_radius) + center;
	}
}

bool CheckObstacles(const Vector& position, const std::vector<SpawnObstacle>* obstacles, const bool& all, const bool& inside)
{
	if (obstacles == nullptr)
	{
		return true;
	}

	size_t in = 0;
	size_t out = 0;

	for (const SpawnObstacle& obstacle : *obstacles)
	{
		if ((position - obstacle.position).fast_magnitude() < obstacle.radius)
		{
			in++;
		}
		else
		{
			out++;
		}
	}

	if (all)
	{
		return (inside ? in : out) == obstacles->size();
	}
	return (inside ? in : out) > 0;
}

// As shipped, the search makes three passes: the second turns round, the
// third goes the second's way again.
bool FindPathSpawnPlace(const std::vector<SpawnObstacle>* avoid, const std::vector<SpawnObstacle>* within,
	const std::vector<const SystemZone*>* exclusions, const std::vector<const SystemZone*>* zones, float max_distance,
	const Vector& position, const Vector& from, const Vector& to, Vector& place, Vector& target, int& direction,
	SystemInfo* system)
{
	Vector nearest;
	Vector step = to - from;

	GetSegmentDistance(position, from, to, nearest);
	step.normalize();

	Vector turn;

	if (RandomIndex(2) != 0)
	{
		direction = -1;
		target = from;
		turn = to;
		step *= PATH_SPAWN_STEP;
	}
	else
	{
		direction = 1;
		target = to;
		turn = from;
		step *= -PATH_SPAWN_STEP;
	}

	for (int pass = 0; pass <= 2; pass++)
	{
		if (pass == 1)
		{
			step *= -1.0f;
			target = turn;
			direction = -direction;
		}

		for (int i = 0; i < PATH_SPAWN_STEPS; i++)
		{
			place = nearest + step * static_cast<float>(i);

			// The end of the path.
			Vector on_path;

			GetSegmentDistance(place, from, to, on_path);
			if (on_path.equal(from, 0.1f) || on_path.equal(to, 0.1f))
			{
				break;
			}

			if (!CheckObstacles(place, within, true, true) || !CheckObstacles(place, avoid, true, false) ||
				!IsWithinZones(zones, max_distance, place))
			{
				continue;
			}

			if (IsExcluded(exclusions, place) || (GetRpopSolarDetection() && HasObjectsNear(system, place)))
			{
				continue;
			}
			if (IsClearOfObjects(place, system))
			{
				return true;
			}
		}
	}
	return false;
}

bool FindOpenSpawnPlace(const std::vector<SpawnObstacle>* avoid, const std::vector<SpawnObstacle>* within,
	const std::vector<const SystemZone*>* exclusions, const std::vector<const SystemZone*>* zones, float max_distance,
	Vector position, float radius, Vector toward, float cylinder_radius, float cylinder_height, Vector& place,
	Vector& target, SystemInfo* system)
{
	Vector points[16][16];

	GetSpherePoints(position, radius, &points[0][0]);

	// The points within half the cylinder's height of 'toward', inside every
	// 'within' obstacle and outside every 'avoid' obstacle.
	std::vector<std::pair<int, int>> candidates;
	const double half_height = cylinder_height * 0.5;

	candidates.reserve(256);
	for (int i = 0; i < 16; i++)
	{
		for (int j = 0; j < 16; j++)
		{
			const Vector& point = points[i][j];
			const bool in_height = point.y <= toward.y + half_height && point.y >= toward.y - half_height;
			const bool in_within = CheckObstacles(point, within, true, true);

			if (CheckObstacles(point, avoid, true, false) && in_height && in_within)
			{
				candidates.push_back(std::make_pair(i, j));
			}
		}
	}

	// Random candidates until one has a target the ship can fly to straight
	// (three tries for a target clear of objects, two rounds).
	bool found = false;

	while (!candidates.empty() && !found)
	{
		const int pick = static_cast<int>(floor(rand() * (1.0f / 32768.0f) * static_cast<double>(candidates.size() - 1) + 0.5));
		const std::pair<int, int> candidate = candidates[pick];

		place = points[candidate.first][candidate.second];
		candidates.erase(candidates.begin() + pick);

		if (!IsWithinZones(zones, max_distance, place) || IsExcluded(exclusions, place))
		{
			continue;
		}

		for (int attempt = 1; !found && attempt < 3; attempt++)
		{
			unsigned int tries = 0;

			do
			{
				target = toward + random_inside_cylinder(cylinder_radius, cylinder_height);
				target.y = place.y;
				tries++;
			}
			while (GetRpopSolarDetection() && HasObjectsNear(system, target) && tries <= 3);

			found = tries <= 3 && IsWayClear(target, place, system) && IsClearOfObjects(place, system);
		}
	}
	return found;
}
