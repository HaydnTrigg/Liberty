#include "ContentInternal.h"

/*
 * PatrolPaths.cpp
 *
 * The patrol paths of a system (SystemPatrolPath, NpcClasses.h). SystemInfo
 * builds one from each group of zones with the same path label and adds the
 * objects near the path's points; the patrols and encounters ask it for
 * targets, for the points near an object and for the segments of a zone.
 */

namespace
{
	// The ends of a path closer than this (squared) make a loop.
	const float PATH_LOOP_RANGE_SQUARED = 5000.0f * 5000.0f;
}

SystemPatrolPath::SystemPatrolPath(SystemPathLabel* const& first, SystemPathLabel* const& last, SystemInfo* system)
	: system(system), loop(false)
{
	path = first->label;
	usage = first->usage;
	mission_eligible = first->mission_eligible;

	// The zones in the order of their indices (1 .. the number of all
	// indices), each with the ends of its axis.
	int count = 0;
	for (SystemPathLabel* label = first; label != last; ++label)
	{
		count += static_cast<int>(label->indices.size());
	}

	std::vector<SystemPathLabel*> path_zones;
	for (int i = 1; i <= count; i++)
	{
		SystemPathLabel* zone = first;
		while (zone != last && !zone->indices.contains(i))
		{
			++zone;
		}

		// An index no zone has is skipped (as shipped, the end of the range was
		// used).
		if (zone == last)
		{
			continue;
		}

		SystemZone* system_zone = system->find_zone(zone->zone);
		system_zone->get_ends(zone->ends.start, zone->ends.end);
		path_zones.push_back(zone);
	}

	// A path without indexed zones has no points.
	if (path_zones.empty())
	{
		return;
	}

	// The points: the outer end of the first zone, the middle between each two
	// zones that follow each other, and the outer end of the last zone - or,
	// when that is near the first point, the middle between them (a loop: the
	// first point moves there too).
	std::vector<SystemPathLabel*>::iterator it = path_zones.begin();
	std::vector<SystemPathLabel*>::iterator next = it + 1;
	if (next != path_zones.end())
	{
		const Vector& start = (*it)->ends.start;
		const Vector& end = (*it)->ends.end;
		Vector current;

		// The end of the first zone nearer to the second zone is the inner one.
		Vector nearest;
		const float start_distance = GetSegmentDistance(start, (*next)->ends.start, (*next)->ends.end, nearest);
		const float end_distance = GetSegmentDistance(end, (*next)->ends.start, (*next)->ends.end, nearest);
		const Vector point = start_distance < end_distance ? start : end;
		if (!point.equal(start, 1.0f))
		{
			points.push_back(start);
			current = end;
		}
		else
		{
			points.push_back(end);
			current = start;
		}

		for (++it; it != path_zones.end(); ++it)
		{
			SystemPathLabel* zone = *it;
			Vector middle;
			if ((current - zone->ends.start).magnitude_squared() < (current - zone->ends.end).magnitude_squared())
			{
				middle = (current + zone->ends.start) / 2.0f;
				current = zone->ends.end;
			}
			else
			{
				middle = (current + zone->ends.end) / 2.0f;
				current = zone->ends.start;
			}
			points.push_back(middle);
		}

		if ((points[0] - current).magnitude_squared() < PATH_LOOP_RANGE_SQUARED)
		{
			loop = true;
			const Vector middle = (current + points[0]) * 0.5f;
			points.push_back(middle);
			points[0] = middle;
		}
		else
		{
			loop = false;
			points.push_back(current);
		}
	}
	else
	{
		loop = false;
		SystemPathLabel* only = path_zones.front();
		points.push_back(only->ends.start);
		points.push_back(only->ends.end);
	}

	// Each zone's segments: its place on the path.
	unsigned int index = 0;
	for (it = path_zones.begin(); it != path_zones.end(); ++it, ++index)
	{
		zones[(*it)->zone].push_back(index);
	}
}

bool SystemPatrolPath::add_object(unsigned int object, const Vector& position)
{
	bool added = false;
	for (int i = 0; i < static_cast<int>(points.size()); i++)
	{
		if ((points[i] - position).magnitude_squared() < PATH_OBJECT_RANGE_SQUARED)
		{
			PatrolPathObject entry(object);
			VectorSet<PatrolPathObject>::iterator it = objects.find(entry);
			if (it != objects.end())
			{
				it->points.push_back(i);
			}
			else
			{
				entry.points.push_back(i);
				objects.insert(entry);
			}
			added = true;
		}
	}
	return added;
}

void SystemPatrolPath::collect(VectorSet<PatrolPathObject>& targets, int min, int max, unsigned int type)
{
	targets.clear();

	if (min == -1)
	{
		min = 0;
	}
	if (max == -1)
	{
		max = static_cast<int>(points.size()) - 1;
	}

	for (const PatrolPathObject& entry : objects)
	{
		// As shipped: the type test is 'object type & type', so a type of 0
		// collects nothing.
		unsigned int object_type = static_cast<unsigned int>(-1);
		if (type != 0)
		{
			pub::SpaceObj::GetType(entry.object, object_type);
		}
		if ((object_type & type) == 0)
		{
			continue;
		}

		for (int point : entry.points)
		{
			// min > max: the points outside the range.
			const bool inside = min <= max ? (min <= point && point <= max) : (min <= point || point <= max);
			if (inside)
			{
				targets.insert(entry);
				break;
			}
		}
	}
}

void SystemPatrolPath::get_object_points(const unsigned int& object, std::vector<int>& indices)
{
	indices.clear();

	VectorSet<PatrolPathObject>::iterator it = objects.find(PatrolPathObject(object));
	if (it != objects.end())
	{
		indices = it->points;
	}
}

bool SystemPatrolPath::get_zone_segments(unsigned int zone, std::vector<std::pair<unsigned int, unsigned int>>& segments)
{
	segments.clear();

	std::map<unsigned int, std::vector<unsigned int>>::iterator it = zones.find(zone);
	if (it == zones.end())
	{
		return false;
	}

	segments.reserve(it->second.size() * 2);
	for (unsigned int index : it->second)
	{
		segments.push_back(std::pair<unsigned int, unsigned int>(index, index + 1));
	}
	return true;
}

int SystemPatrolPath::get_zones(std::vector<unsigned int>& zones)
{
	zones.clear();
	zones.reserve(this->zones.size());
	for (const std::pair<const unsigned int, std::vector<unsigned int>>& entry : this->zones)
	{
		zones.push_back(entry.first);
	}
	return static_cast<int>(zones.size());
}
