#include <algorithm>

#include "CommonInternal.h"
#include "Exclusion.h"
#include "Universe.h"

/*
 * ExclusionZoneMgr.cpp
 *
 * The exclusion zones of asteroid fields and nebulae.
 *
 * is_excluded's object types (names unknown): 0 the client's asteroids, 1
 * CmnAsteroid's, 2 the billboards, 3 the dynamic asteroids, 4 what nebulae
 * exclude. 'data' is the density or billboard count out (0 - 2).
 */

using namespace Exclusion;

namespace
{
	// The zone shapes the distances are worked out for.
	const int ZONE_SPHERE = 1;
	const int ZONE_ELLIPSOID = 2;

	// The nearer zone first (the squared distance update_dist stores).
	template <class Zone>
	bool nearer(const Zone* a, const Zone* b)
	{
		return a->distance < b->distance;
	}
}

AsteroidExclusionZoneMgr::AsteroidExclusionZoneMgr() : maxCliAsteroidDistanceSquared(4000000.0f),
	maxDynamicAsteroidDistanceSquared(250000.0f)
{
}

AsteroidExclusionZoneMgr::~AsteroidExclusionZoneMgr()
{
	for (AsteroidExclusionZone* zone : zones)
	{
		delete zone;
	}
	zones.clear();
}

// A new zone at the end. (set_zone's answer, whether the zone lies in the
// field, is not used.)
void AsteroidExclusionZoneMgr::push_back(const Universe::IZone* zone, const Universe::IZone* field_zone)
{
	zones.push_back(new AsteroidExclusionZone);
	zones.back()->set_zone(zone, field_zone);
}

AsteroidExclusionZone* AsteroidExclusionZoneMgr::back()
{
	return zones.back();
}

bool AsteroidExclusionZoneMgr::is_excluded(const Vector& position, ExcludeObjectType type, void* data)
{
	switch (static_cast<int>(type))
	{
	case 0:
		return is_cliasteroid_excluded(position, static_cast<float*>(data));
	case 1:
		return is_cmnasteroid_excluded(position, static_cast<float*>(data));
	case 2:
		return is_billboard_excluded(position, static_cast<float*>(data));
	case 3:
		return is_dynamic_asteroid_excluded(position);
	}
	return false;
}

// 'data' is the viewpoint (a Vector): the zones' distances from it, then
// nearest first.
void AsteroidExclusionZoneMgr::sort(void* data)
{
	for (AsteroidExclusionZone* zone : zones)
	{
		zone->update_dist(*static_cast<const Vector*>(data));
	}
	std::sort(zones.begin(), zones.end(), nearer<AsteroidExclusionZone>);
}

// The density is -1, then the zones within the client asteroids' range are
// looked at in order (the search ends at the first beyond it): a zone holding
// the point excludes when its empty cube frequency is negative, else that
// frequency becomes the density and the search goes on.
bool AsteroidExclusionZoneMgr::is_cliasteroid_excluded(const Vector& position, float* density)
{
	*density = -1.0f;

	bool excluded = false;
	for (auto it = zones.begin(); !excluded && it != zones.end(); ++it)
	{
		if ((*it)->distance > maxCliAsteroidDistanceSquared)
		{
			break;
		}
		excluded = (*it)->zone->get_immersion(position) != 0.0f;
		if (excluded && (*it)->emptyCubeFrequency >= 0.0f)
		{
			*density = (*it)->emptyCubeFrequency;
			excluded = false;
		}
	}
	return excluded;
}

// As is_cliasteroid_excluded, over all zones.
bool AsteroidExclusionZoneMgr::is_cmnasteroid_excluded(const Vector& position, float* density)
{
	*density = -1.0f;

	for (AsteroidExclusionZone* zone : zones)
	{
		if (zone->zone->get_immersion(position) != 0.0f)
		{
			if (zone->emptyCubeFrequency < 0.0f)
			{
				return true;
			}
			*density = zone->emptyCubeFrequency;
		}
	}
	return false;
}

// A zone that excludes billboards and holds the point excludes; otherwise the
// first zone holding the point with a positive billboard count gives the
// count.
bool AsteroidExclusionZoneMgr::is_billboard_excluded(const Vector& position, float* count)
{
	bool found = false;

	for (AsteroidExclusionZone* zone : zones)
	{
		if (zone->excludeBillboards)
		{
			if (zone->zone->get_immersion(position) != 0.0f)
			{
				return true;
			}
		}
		else
		{
			const float billboards = zone->billboardCount;
			if (!found && billboards > 0.0f && zone->zone->get_immersion(position) != 0.0f)
			{
				found = true;
				*count = billboards;
			}
		}
	}
	return false;
}

// Inside a zone that excludes dynamic asteroids: the zones within their
// range in order, the first that holds the point ends the search.
bool AsteroidExclusionZoneMgr::is_dynamic_asteroid_excluded(const Vector& position)
{
	bool excluded = false;

	for (auto it = zones.begin(); !excluded && it != zones.end(); ++it)
	{
		const AsteroidExclusionZone* zone = *it;
		if (zone->distance > maxDynamicAsteroidDistanceSquared)
		{
			break;
		}
		if (zone->excludeDynamicAsteroids)
		{
			excluded = zone->zone->get_immersion(position) != 0.0f;
		}
	}
	return excluded;
}

// The largest positive billboard count of the zones (-1 when none).
int AsteroidExclusionZoneMgr::get_max_billboard_count()
{
	int max = -1;

	for (const AsteroidExclusionZone* zone : zones)
	{
		const int count = static_cast<int>(zone->billboardCount);
		if (count > 0.0f && count > max)
		{
			max = count;
		}
	}
	return max;
}

// Divides every positive billboard count by the total. (As shipped: the
// counts are truncated to whole numbers first.)
void AsteroidExclusionZoneMgr::normalize_billboard_density(int total)
{
	const float scale = 1.0f / total;

	for (AsteroidExclusionZone* zone : zones)
	{
		const int count = static_cast<int>(zone->billboardCount);
		if (count > 0.0f)
		{
			zone->billboardCount = count * scale;
		}
	}
}

AsteroidExclusionZone::AsteroidExclusionZone() : zone(nullptr), distance(10000000.0f), excludeBillboards(false),
	excludeDynamicAsteroids(false), emptyCubeFrequency(-1.0f), billboardCount(-1.0f)
{
}

AsteroidExclusionZone::~AsteroidExclusionZone()
{
}

const Universe::IZone* AsteroidExclusionZone::get_zone()
{
	return zone;
}

// The squared distance from the point to the zone's edge (0 inside it): a
// sphere's by its radius, an ellipsoid's by the edge distance along the
// direction from its centre; 0 for other shapes.
void AsteroidExclusionZone::update_dist(const Vector& position)
{
	if (!zone)
	{
		return;
	}

	Vector offset = position - zone->get_position();
	float length;
	float edge;
	switch (static_cast<int>(zone->get_shape()))
	{
	case ZONE_SPHERE:
		length = offset.magnitude();
		edge = zone->get_radius();
		break;

	case ZONE_ELLIPSOID:
		length = offset.magnitude();
		offset /= length;
		edge = zone->get_edge_distance(offset);
		break;

	default:
		distance = 0.0f;
		return;
	}

	distance = length - edge;
	if (distance < 0.0f)
	{
		distance = 0.0f;
	}
	else
	{
		distance *= distance;
	}
}

// The zone is kept whatever it is; true when its centre lies in the field.
bool AsteroidExclusionZone::set_zone(const Universe::IZone* new_zone, const Universe::IZone* field_zone)
{
	zone = new_zone;
	if (zone)
	{
		return field_zone->get_immersion(zone->get_position()) > 0.0;
	}
	return false;
}

NebulaExclusionZoneMgr::NebulaExclusionZoneMgr()
{
}

NebulaExclusionZoneMgr::~NebulaExclusionZoneMgr()
{
	for (NebulaExclusionZone* zone : zones)
	{
		delete zone;
	}
	zones.clear();
}

NebulaExclusionZone* NebulaExclusionZoneMgr::back()
{
	return zones.back();
}

// A new zone at the end; reported when it has no edge fraction or is not
// inside the nebula.
void NebulaExclusionZoneMgr::push_back(const Universe::IZone* zone, const Universe::IZone* nebula_zone)
{
	zones.push_back(new NebulaExclusionZone);

	const bool inside = back()->set_zone(zone, nebula_zone);
	if (zone->get_edge_fraction() <= 0.0f)
	{
		COMMON_ERROR("DATA ERROR: edge fraction must be added to exclusion zone %u inorder for transitions to work", zone->get_id());
	}
	if (!inside)
	{
		COMMON_ERROR("DATA ERROR: exclusion zone %u not inside nebula", zone->get_id());
	}
}

// Nebulae exclude type 4 only: inside any of the zones.
bool NebulaExclusionZoneMgr::is_excluded(const Vector& position, ExcludeObjectType type, void*)
{
	if (static_cast<int>(type) != 4)
	{
		return false;
	}

	for (NebulaExclusionZone* zone : zones)
	{
		if (zone->zone->get_immersion(position) != 0.0f)
		{
			return true;
		}
	}
	return false;
}

// As the asteroid manager's: 'data' is the viewpoint.
void NebulaExclusionZoneMgr::sort(void* data)
{
	for (NebulaExclusionZone* zone : zones)
	{
		zone->update_dist(*static_cast<const Vector*>(data));
	}
	std::sort(zones.begin(), zones.end(), nearer<NebulaExclusionZone>);
}

// The first zone the point is inside (immersion above 1e-5) and how deep;
// with check_distance the search ends at the first zone farther than 10
// (update_dist's squared distance; the zones are sorted).
bool NebulaExclusionZoneMgr::is_in_exclusion_zone(const Vector& position, NebulaExclusionZone** found, float* immersion,
	bool check_distance)
{
	*found = nullptr;
	*immersion = 0.0f;
	for (NebulaExclusionZone* zone : zones)
	{
		if (check_distance && zone->distance > 10.0f)
		{
			break;
		}

		const float value = zone->zone->get_immersion(position);
		if (value > 1e-5f)
		{
			*found = zone;
			*immersion = value;
			return true;
		}
	}
	return false;
}

NebulaExclusionZone::NebulaExclusionZone() : zone(nullptr), distance(10000000.0f), fogFar(-1.0f)
{
	zoneShellName.clear();
}

NebulaExclusionZone::~NebulaExclusionZone()
{
}

const Universe::IZone* NebulaExclusionZone::get_zone()
{
	return zone;
}

float NebulaExclusionZone::get_fog_far()
{
	return fogFar;
}

void NebulaExclusionZone::set_fog_far(float fog_far)
{
	fogFar = fog_far;
}

// The squared distance from the point to the zone's sphere (its radius
// around its position), 0 inside it.
void NebulaExclusionZone::update_dist(const Vector& position)
{
	if (zone)
	{
		distance = (position - zone->get_position()).magnitude() - zone->get_radius();
		if (distance < 0.0f)
		{
			distance = 0.0f;
		}
		else
		{
			distance *= distance;
		}
	}
}

// The zone is kept (whatever it is); true when its centre lies in the nebula.
bool NebulaExclusionZone::set_zone(const Universe::IZone* new_zone, const Universe::IZone* nebula_zone)
{
	zone = new_zone;

	// Only spheres: update_dist measures the distance to the zone's sphere.
	if (static_cast<int>(new_zone->get_shape()) != ZONE_SPHERE)
	{
		COMMON_ERROR("DATA ERROR: nebula exclusion zones may only be SPHERE shaped\n %u is not a sphere zone", new_zone->get_id());
	}

	// Below 1 the zone's centre is not fully inside the nebula.
	const float immersion = nebula_zone->get_immersion(zone->get_position());
	if (!(immersion >= 1.0f))
	{
		COMMON_ERROR("DATA ERROR: nebula exclusion zone (%u) is not fully inside nebula zone (%u)\n", new_zone->get_id(),
			nebula_zone->get_id());
	}
	return immersion > 0.0f;
}

void NebulaExclusionZone::set_zone_shell_name(const char* name)
{
	zoneShellName = ID_String(name);
}
