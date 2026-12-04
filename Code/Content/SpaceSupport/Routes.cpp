#include <list>

#include "SpaceSupport/SpaceSupport.h"

/*
 * Routes.cpp
 *
 * The way of a ship through a system: chains of trade lanes from the lane
 * nearest to the start towards the lane end nearest to the destination,
 * taken when they are faster than the straight flight at cruise speed. The
 * guided NPC ships get the route as directives (a dock with the first ring
 * of each lane, a go-to for each free flight), a player's navigation map as
 * waypoints.
 */

namespace
{
	// The speeds the costs of the routes are reckoned with (m/s).
	const float CRUISE_SPEED = 300.0f;
	const float LANE_SPEED = 2500.0f;

	// Within this (squared: 11 km) of a lane's end a route counts as arriving
	// there, and two lanes as joined.
	const float LANE_END_RANGE_SQUARED = 121000000.0f;

	typedef std::list<GuideWaypoint> Route;

	// A leg the other way round.
	GuideWaypoint Reversed(const GuideWaypoint& leg)
	{
		GuideWaypoint reverse;

		reverse.kind = 0;
		reverse.start_ring = leg.end_ring;
		reverse.end_ring = leg.start_ring;
		reverse.start = leg.end;
		reverse.end = leg.start;
		return reverse;
	}

	// The planner of a route along the trade lanes. The routes are chains of
	// lanes from the start; the legs are the lanes not used yet.
	class RoutePlanner
	{
	public:
		RoutePlanner(const Vector& from, const Vector& to) : start(from), end(to)
		{
		}

		// The trade lanes of the system become the legs (from their first
		// ring to their last); then the first routes: the lane at the end of
		// the lane nearest to the start, and every lane that begins or ends
		// within 11 km of it. False: there is no lane to start from.
		bool start_routes(SystemInfo* system)
		{
			std::vector<TradeLane>& lanes = system->get_trade_lanes();

			for (std::vector<TradeLane>::iterator lane = lanes.begin(); lane != lanes.end(); ++lane)
			{
				GuideWaypoint leg;

				leg.kind = 0;
				leg.start_ring = !lane->rings.empty() ? lane->rings.front().ring : 0;
				leg.end_ring = !lane->rings.empty() ? lane->rings.back().ring : 0;
				leg.start = lane->start;
				leg.end = lane->end;
				legs.push_back(leg);
			}
			if (!routes.empty())
			{
				return true;
			}

			TradeLaneRing first = FindNearestLaneRing(system, start);
			TradeLaneRing last;

			if (!get_lane_end(system, first, end, last))
			{
				return false;
			}

			Vector position;

			for (Route::iterator it = legs.begin(); it != legs.end(); ++it)
			{
				if (last.ring == it->start_ring)
				{
					position = it->end;
					routes.push_back(Route(1, Reversed(*it)));
					legs.erase(it);
					break;
				}
				if (last.ring == it->end_ring)
				{
					position = it->start;
					routes.push_back(Route(1, *it));
					legs.erase(it);
					break;
				}
			}
			if (routes.empty())
			{
				return false;
			}

			for (Route::iterator it = legs.begin(); it != legs.end();)
			{
				if ((position - it->start).magnitude_squared() < LANE_END_RANGE_SQUARED)
				{
					routes.push_back(Route(1, *it));
					it = legs.erase(it);
				}
				else if ((position - it->end).magnitude_squared() < LANE_END_RANGE_SQUARED)
				{
					routes.push_back(Route(1, Reversed(*it)));
					it = legs.erase(it);
				}
				else
				{
					++it;
				}
			}
			return true;
		}

		// The route whose waypoints lie nearest to the start and the end (the
		// sum of the squared distances of each waypoint's ends from both); its
		// last ring.
		void pick_route(SystemInfo* system, TradeLaneRing& ring)
		{
			float best = -1.0f;

			for (std::list<Route>::iterator route = routes.begin(); route != routes.end(); ++route)
			{
				float cost = 0.0f;

				for (Route::iterator it = route->begin(); it != route->end(); ++it)
				{
					cost += ((it->start - start).magnitude_squared() + (it->start - end).magnitude_squared()) +
						((it->end - start).magnitude_squared() + (it->end - end).magnitude_squared());
				}

				if (cost < best || best < 0.0f)
				{
					best = cost;
					GetLaneRing(system, route->back().end_ring, ring);
				}
			}
		}

		// The end of the lane of 'ring' to leave it at: the other end, or (in
		// the middle of a lane) the end nearer to 'position'; false if the
		// ring has no lane.
		bool get_lane_end(SystemInfo* system, const TradeLaneRing& ring, const Vector& position, TradeLaneRing& lane_end)
		{
			TradeLaneRings lane;

			GetLaneOfRing(system, ring.ring, lane);
			if (lane.empty())
			{
				lane_end.position = Vector(0.0f, 0.0f, 0.0f);
				lane_end.reputation = static_cast<unsigned int>(-1);
				lane_end.ring = 0;
				return false;
			}

			const TradeLaneRing& first = lane.front();
			const TradeLaneRing& last = lane.back();

			if (first.ring != ring.ring &&
				(last.ring == ring.ring ||
					(first.position - position).magnitude_squared() < (last.position - position).magnitude_squared()))
			{
				lane_end = first;
			}
			else
			{
				lane_end = last;
			}
			return true;
		}

		// The time of a route: the flight from the start to the first lane
		// (to its nearest ring) and every waypoint - free flight at cruise
		// speed, a trade lane at lane speed.
		float get_cost(SystemInfo* system, const Route& route)
		{
			float cost = 0.0f;

			for (Route::const_iterator it = route.begin(); it != route.end(); ++it)
			{
				if (it == route.begin())
				{
					TradeLaneRings lane;

					GetLaneOfRing(system, it->start_ring, lane);
					if (!lane.empty())
					{
						TradeLaneRing nearest = FindNearestRing(start, lane, &end);

						cost += (nearest.position - start).fast_magnitude() / CRUISE_SPEED;
					}
				}

				if (it->kind == 1)
				{
					cost += (it->start - it->end).fast_magnitude() / CRUISE_SPEED;
				}
				else
				{
					cost += (it->start - it->end).fast_magnitude() / LANE_SPEED;
				}
			}
			return cost;
		}

		// The routes that end at 'ring' grow by every leg that starts (or
		// ends) within 11 km of the ring; the route itself goes.
		void extend(const TradeLaneRing& ring)
		{
			Route route;

			get_route(ring, route, true);
			for (Route::iterator leg = legs.begin(); leg != legs.end(); ++leg)
			{
				if ((leg->start - ring.position).magnitude_squared() <= LANE_END_RANGE_SQUARED)
				{
					routes.push_back(route);
					routes.back().push_back(*leg);
				}
				else if ((leg->end - ring.position).magnitude_squared() <= LANE_END_RANGE_SQUARED)
				{
					routes.push_back(route);
					routes.back().push_back(Reversed(*leg));
				}
			}
		}

		// The route that ends at 'ring' (copied into 'route'; with 'remove'
		// it is taken out of the routes).
		void get_route(const TradeLaneRing& ring, Route& route, bool remove)
		{
			for (std::list<Route>::iterator it = routes.begin(); it != routes.end(); ++it)
			{
				if (it->back().end_ring == ring.ring)
				{
					route = *it;
					if (remove)
					{
						routes.erase(it);
					}
					return;
				}
			}
		}

		// Drops the leg that ends at a ring.
		void remove_lane(const unsigned int& ring)
		{
			for (Route::iterator it = legs.begin(); it != legs.end(); ++it)
			{
				if (it->end_ring == ring)
				{
					legs.erase(it);
					return;
				}
			}
		}

		std::list<Route> routes;
		Route legs;
		Vector start;
		Vector end;
	};

	// A route of one straight flight from 'from' to 'to', if 'to' is farther
	// than 'radius'; false if not.
	bool StraightRoute(const Vector& from, const Vector& to, const float& radius, Route& waypoints)
	{
		waypoints.clear();
		if ((from - to).magnitude_squared() > radius * radius)
		{
			waypoints.push_back(GuideWaypoint(from, to));
			return true;
		}
		return false;
	}
}

bool PlanWaypoints(SystemInfo* system, const Vector& from, const Vector& to, std::list<GuideWaypoint>& waypoints, int,
	const float& radius, bool)
{
	TradeLaneRing target = FindNearestLaneEnd(system, to);
	RoutePlanner planner(from, to);

	if (!planner.start_routes(system))
	{
		return StraightRoute(from, to, radius, waypoints);
	}

	// The routes grow from the lane end nearest to the destination until one
	// arrives there or none is left.
	TradeLaneRing current;

	planner.pick_route(system, current);
	planner.remove_lane(current.ring);

	bool arrived = (current.position - target.position).magnitude_squared() <= LANE_END_RANGE_SQUARED;

	while (current.ring != target.ring && !planner.routes.empty() && !arrived)
	{
		planner.extend(current);
		planner.pick_route(system, current);
		planner.remove_lane(current.ring);
		arrived = (current.position - target.position).magnitude_squared() <= LANE_END_RANGE_SQUARED;
	}

	planner.get_route(current, waypoints, false);
	waypoints.push_back(GuideWaypoint(current.position, to));

	if (planner.get_cost(system, waypoints) > (from - to).fast_magnitude() / CRUISE_SPEED)
	{
		return StraightRoute(from, to, radius, waypoints);
	}

	// The first lane is entered at the ring nearest to the start (between it
	// and the lane's exit); a lane that is then left where it is entered goes.
	Route::iterator first = waypoints.begin();

	if (first != waypoints.end())
	{
		TradeLaneRings rings;

		GetLaneOfRing(system, first->start_ring, rings);

		TradeLaneRing nearest = FindNearestRing(from, rings, &first->end);

		first->start_ring = nearest.ring;
		first->start = nearest.position;
		if (first->start_ring == first->end_ring)
		{
			waypoints.pop_front();
			if (waypoints.empty())
			{
				waypoints.push_back(GuideWaypoint(from, to));
			}
		}
	}
	return true;
}

bool FindPlayerPath(unsigned int, SystemInfo* system, const Vector& from, const Vector& to, std::list<GuideWaypoint>& path,
	int max, const float& radius, bool lanes)
{
	const bool found = PlanWaypoints(system, from, to, path, max, radius, lanes);

	if (!found)
	{
		path.clear();
		path.push_back(GuideWaypoint(from, to));
	}
	return found;
}

int PlanRoute(SystemInfo* system, const Vector& from, const Vector& to, DirectiveList& directives, int max,
	const float& radius)
{
	Route waypoints;

	PlanWaypoints(system, from, to, waypoints, max, radius, false);
	for (Route::iterator it = waypoints.begin(); it != waypoints.end(); ++it)
	{
		if (it->kind == 0)
		{
			COMPTR<NpcDockDirective> directive;

			NewDirective(NPC_DIRECTIVE_DOCK, directive, 1);
			directive->set_target(it->start_ring, it->end_ring);
			directives.add(directive);
		}
		else if (it->kind == 1)
		{
			COMPTR<NpcGotoDirective> directive;

			NewDirective(NPC_DIRECTIVE_GOTO_VEC, directive, 1);
			directive->set_target(it->end, radius, -1.0f, 0, false, false);
			directives.add(directive);
		}
	}
	return static_cast<int>(waypoints.size());
}
