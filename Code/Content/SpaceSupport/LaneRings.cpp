#include <math.h>

#include "SpaceSupport/SpaceSupport.h"

/*
 * LaneRings.cpp
 *
 * The trade lane rings of a system near a position, the lane of a ring, and
 * where a new NPC group enters a trade lane: at a ring at least 5 km from the
 * spawn, on a lane end no player is near (or, for a group that is to come
 * out of the lane towards the players, one they are near), with no ship of
 * the lane close ahead.
 */

namespace
{
	// The least distance of an entry ring from the spawn.
	const float MIN_LANE_SPAWN_DISTANCE = 5000.0f;

	// How far the lanes of a spawn may be, how near a player may come to its
	// entry, and the view of a player (degrees).
	const float LANE_SPAWN_RANGE = 5000.0f;
	const float PLAYER_NEAR_RANGE = 4000.0f;
	const float PLAYER_VIEW_ANGLE = 70.0f;

	// A ship of the lane nearer than this ahead of the entry, or one that left
	// the lane in the last seconds near its end, keeps a group out of it.
	const float LANE_SHIP_GAP = 15000.0f;
	const float LANE_IDLE_TIME = 7.0f;

	// The new group starts this far above / below the entry ring's lane.
	const float LANE_SPAWN_OFFSET = 255.0f;

	// From the ring 'index' of a lane in 'direction', the first ring farther
	// than MIN_LANE_SPAWN_DISTANCE from 'position' that is not the lane's end
	// in that direction (found: its index and the one before it; -1 / -1 if
	// there is none).
	bool FindRingAway(const std::vector<TradeLaneRing>& lane, unsigned int index, int direction, const Vector& position,
		unsigned int& found, int& previous)
	{
		for (; index < lane.size(); index += direction)
		{
			if ((direction == 1 && index > 0) || (direction == -1 && index < lane.size() - 1))
			{
				if ((lane[index].position - position).fast_magnitude() > MIN_LANE_SPAWN_DISTANCE)
				{
					found = index;
					previous = found - direction;
					return true;
				}
			}
		}

		found = static_cast<unsigned int>(-1);
		previous = -1;
		return false;
	}

	// Whether no player's ship is near a position, sees it or is near a lane
	// end there.
	bool IsHiddenFromPlayers(SystemInfo* system, const Vector& position)
	{
		float nearest;

		return !(system->is_near_player(position, PLAYER_NEAR_RANGE, nearest) ||
			system->is_seen_by_player(position, PLAYER_NEAR_RANGE, PLAYER_VIEW_ANGLE) ||
			system->is_near_player_lane_end(position, PLAYER_NEAR_RANGE));
	}

	// The entry and exit rings of a lane for a spawn: from the ring nearest
	// to the spawn towards the lane's end (from the middle of a lane in a
	// random direction, then the other). The lane end the group comes out at
	// must be hidden from the players - or not hidden, when the group is to
	// come towards them ('reverse', or the spawn's zone_kind).
	bool PickLaneEntry(SystemInfo* system, const std::vector<TradeLaneRing>& lane, const SpawnLocation* spawn,
		const bool& reverse, unsigned int& entry, int& exit)
	{
		const Vector& origin = spawn->transform.translation;
		float nearest_distance = -1.0f;
		int nearest = -1;
		int index = 0;

		for (std::vector<TradeLaneRing>::const_iterator it = lane.begin(); it != lane.end(); ++it, ++index)
		{
			const float distance = (origin - it->position).magnitude_squared();

			if (nearest_distance == -1.0f || nearest_distance > distance)
			{
				nearest = index;
				nearest_distance = distance;
			}
			else if (nearest_distance < distance)
			{
				break;
			}
		}

		const int last = static_cast<int>(lane.size()) - 1;
		const bool reversed = spawn->zone_kind != 0 || (reverse && nearest != 0 && nearest != last);

		if (nearest == 0)
		{
			return FindRingAway(lane, 0, 1, origin, entry, exit) &&
				reversed == IsHiddenFromPlayers(system, lane.front().position);
		}
		if (nearest == last)
		{
			return FindRingAway(lane, nearest, -1, origin, entry, exit) &&
				reversed == IsHiddenFromPlayers(system, lane.back().position);
		}

		const int direction = RandomIndex(2) == 1 ? 1 : -1;

		if (!FindRingAway(lane, nearest, direction, origin, entry, exit) &&
			!FindRingAway(lane, nearest, -direction, origin, entry, exit))
		{
			return false;
		}

		// The end the group flies towards.
		const Vector& end = exit > static_cast<int>(entry) ? lane.back().position : lane.front().position;

		return reversed == IsHiddenFromPlayers(system, end);
	}
}

TradeLaneRing FindNearestLaneRing(SystemInfo* system, const Vector& position)
{
	std::vector<TradeLane>& lanes = system->get_trade_lanes();
	TradeLaneRing nearest;
	float nearest_distance = -1.0f;

	for (std::vector<TradeLane>::iterator it = lanes.begin(); it != lanes.end(); ++it)
	{
		TradeLaneRing ring = FindNearestRing(position, it->rings, nullptr);
		const float distance = (ring.position - position).magnitude_squared();

		if (nearest_distance == -1.0f || distance < nearest_distance)
		{
			nearest_distance = distance;
			nearest = ring;
		}
	}
	return nearest;
}

TradeLaneRing FindNearestLaneEnd(SystemInfo* system, const Vector& position)
{
	std::vector<TradeLane>& lanes = system->get_trade_lanes();
	TradeLaneRing nearest;
	float nearest_distance = -1.0f;

	for (std::vector<TradeLane>::iterator it = lanes.begin(); it != lanes.end(); ++it)
	{
		const TradeLaneRing& first = it->rings.front();
		const TradeLaneRing& last = it->rings.back();
		const float first_distance = (first.position - position).magnitude_squared();
		const float last_distance = (last.position - position).magnitude_squared();

		if (nearest_distance == -1.0f || first_distance < nearest_distance)
		{
			nearest_distance = first_distance;
			nearest = first;
		}
		if (last_distance < nearest_distance)
		{
			nearest_distance = last_distance;
			nearest = last;
		}
	}
	return nearest;
}

TradeLaneRing FindNearestRing(const Vector& position, const std::vector<TradeLaneRing>& rings, const Vector* destination)
{
	TradeLaneRing nearest;
	float nearest_distance = -1.0f;
	TradeLaneRing between;
	float between_distance = -1.0f;

	for (std::vector<TradeLaneRing>::const_iterator it = rings.begin(); it != rings.end(); ++it)
	{
		const float distance = (it->position - position).magnitude_squared();

		if (distance < nearest_distance || nearest_distance == -1.0f)
		{
			nearest = *it;
			nearest_distance = distance;
		}

		if (destination != nullptr)
		{
			// Whether the ring's plane lies between the position and the
			// destination.
			Vector normal = it->transform.get_orientation() * Vector(0.0f, 0.0f, -1.0f);
			const float length = normal.magnitude();

			normal.x /= length;
			normal.y /= length;
			normal.z /= length;

			const float plane = -dot_product(normal, it->position);

			if ((dot_product(normal, *destination) + plane) * (dot_product(normal, position) + plane) < 0.0f &&
				(distance < between_distance || between_distance == -1.0f))
			{
				between = *it;
				between_distance = distance;
			}
		}
	}

	if (destination != nullptr && !IsNullID(between.ring))
	{
		nearest = between;
	}
	return nearest;
}

void GetLaneOfRing(SystemInfo* system, unsigned int ring, TradeLaneRings& lane)
{
	std::vector<TradeLane>& lanes = system->get_trade_lanes();

	for (std::vector<TradeLane>::iterator it = lanes.begin(); it != lanes.end(); ++it)
	{
		for (std::vector<TradeLaneRing>::iterator r = it->rings.begin(); r != it->rings.end(); ++r)
		{
			if (r->ring == ring)
			{
				lane = it->rings;
				return;
			}
		}
	}
}

void GetLaneRing(SystemInfo* system, const unsigned int& ring, TradeLaneRing& result)
{
	TradeLaneRings lane;

	GetLaneOfRing(system, ring, lane);
	for (std::vector<TradeLaneRing>::iterator it = lane.begin(); it != lane.end(); ++it)
	{
		if (it->ring == ring)
		{
			result = *it;
			break;
		}
	}
}

void FindLaneSpawn(SystemInfo* system, const SystemZone* zone, const SpawnLocation* spawn, unsigned int& entry,
	unsigned int& exit, Vector& position, Matrix& orientation, const float& distance)
{
	TradeLaneRingsList lanes;

	entry = 0;

	// In a trade lane zone the group comes out of a lane that starts in the
	// zone.
	const bool reverse = zone != nullptr ? zone->trade_lane && spawn->zone_kind == 0 : false;

	system->find_lane_rings(spawn->transform.translation, LANE_SPAWN_RANGE, lanes);
	if (reverse)
	{
		for (TradeLaneRingsList::iterator it = lanes.begin(); it != lanes.end();)
		{
			if (pub::Zone::ClassifyPoint(zone->zone, it->front().position) > 1.0f)
			{
				it = lanes.erase(it);
			}
			else
			{
				++it;
			}
		}
	}

	// As shipped: without lanes 'exit' is left as it is.
	if (lanes.empty())
	{
		return;
	}

	// Random lanes until one has an entry whose way ahead is clear.
	for (;;)
	{
		TradeLaneRingsList::iterator it = RandomElement(lanes);
		unsigned int entry_index;
		int exit_index;

		while (it != lanes.end() && !PickLaneEntry(system, *it, spawn, reverse, entry_index, exit_index))
		{
			lanes.erase(it);
			it = RandomElement(lanes);
		}

		if (it == lanes.end())
		{
			entry = exit = 0;
			return;
		}

		const std::vector<TradeLaneRing>& lane = *it;
		Vector entry_position;
		Matrix entry_orientation;
		Vector exit_position;
		Matrix exit_orientation;

		pub::SpaceObj::GetLocation(lane[entry_index].ring, entry_position, entry_orientation);
		entry = lane[entry_index].ring;
		pub::SpaceObj::GetLocation(lane[exit_index].ring, exit_position, exit_orientation);
		exit = lane[exit_index].ring;

		// The entry is the second or third ring before the lane's end.
		const int size = static_cast<int>(lane.size());
		const int entry_ring = static_cast<int>(entry_index);
		const bool near_end = (exit_index < entry_ring && (entry_ring == 1 || entry_ring == 2)) ||
			(exit_index > entry_ring && (entry_ring == size - 2 || entry_ring == size - 3));

		// The lane runs along the entry ring's forward (-z) axis or against
		// it; the group starts behind the ring in the lane's direction.
		const int direction = dot_product(exit_position - entry_position, entry_orientation.get_k()) < 0.0f ? 1 : -1;
		const float side = direction == 1 ? -distance : distance;
		const Vector start = entry_position + entry_orientation * Vector(0.0f, 0.0f, side);
		const float idle = system->get_lane_idle_time(direction, entry);
		float gap = 0.0f;

		if ((!system->get_nearest_lane_ship(direction, entry, start, gap) || fabs(gap) > LANE_SHIP_GAP) &&
			(!near_end || idle >= LANE_IDLE_TIME || idle < 0.0f))
		{
			orientation = entry_orientation;
			if (direction == 1)
			{
				position = entry_position + entry_orientation * Vector(0.0f, LANE_SPAWN_OFFSET, side);
			}
			else
			{
				orientation.set_i(-orientation.get_i());
				orientation.set_k(-orientation.get_k());
				position = entry_position + entry_orientation * Vector(0.0f, -LANE_SPAWN_OFFSET, side);
			}
			return;
		}
		lanes.erase(it);
	}
}

SpawnLocation::SpawnLocation(bool flag, unsigned int zone_kind, unsigned int controller, ObjDistance* object,
	Transform transform, Vector velocity, const std::vector<SpawnObstacle>& obstacles)
	: flag(flag), zone_kind(zone_kind), controller(controller), object(object), transform(transform),
	velocity(velocity), obstacles(obstacles)
{
}
