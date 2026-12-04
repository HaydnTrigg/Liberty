#include <stdlib.h>

#include <algorithm>

#include "MetaBehavior/MetaBehavior.h"

/*
 * RouteBehaviors.cpp
 *
 * The behaviours between a home and a destination: the route's steps (dock,
 * wait, launch, turn round), "nothing", "trade" with its approach and
 * "wander".
 */

namespace
{
	// The wanderer's points: their distance and the largest one, and their
	// height.
	const float WANDER_RADIUS = 1500.0f;
	const float WANDER_MAX_RADIUS = 3000.0f;
	const float WANDER_HEIGHT = 500.0f;

	// The wanderer's go-to: within 'range' of 'position', not in cruise.
	void SetWanderGoto(COMPTR<NpcGotoDirective>& go, const Vector& position, float range)
	{
		NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
		go->set_target(position, range, -1.0f, 0, false, false);
		go->op.forceCruise = false;
		go->op.noCruise = true;
		go->op.keepMoving = true;
	}
}

// ---- RouteBehavior ----------------------------------------------------------------

void RouteBehavior::reverse_route()
{
	std::swap(home, destination);
	std::swap(home_base, destination_base);
}

// As shipped: the destination base is only handed out with the home base.
void RouteBehavior::get_route(unsigned int& home, unsigned int& destination, BaseInfo** home_base,
	BaseInfo** destination_base)
{
	home = this->home;
	destination = this->destination;
	if (home_base != nullptr)
	{
		*home_base = this->home_base;
		if (destination_base != nullptr)
		{
			*destination_base = this->destination_base;
		}
	}
}

// Docks with the destination.
void RouteBehavior::dock()
{
	COMPTR<NpcDockDirective> directive;
	NewDirective(NPC_DIRECTIVE_DOCK, directive, 1);
	directive->set_target(destination, ALL_OBJECTS);
	owner->cancel_directives();
	owner->add_directive(directive);
	owner->restart_directives();
}

void RouteBehavior::launch()
{
	COMPTR<NpcLaunchDirective> directive;
	NewDirective(NPC_DIRECTIVE_LAUNCH, directive, 1);
	owner->cancel_directives();
	owner->add_directive(directive);
	owner->restart_directives();
}

void RouteBehavior::wait()
{
	COMPTR<NpcDelayDirective> directive;
	NewDirective(NPC_DIRECTIVE_DELAY, directive, 1);
	unsigned int seconds = rand() * 11 / 0x8000 + 20;
	directive->set_delay(static_cast<float>(seconds));
	owner->cancel_directives();
	owner->add_directive(directive);
	owner->restart_directives();
}

// To the nearer end of the route (it turns round when that is home): the
// first directive of the way there tells where - a dock (its target) or a
// go-to (its position, within 2000).
bool RouteBehavior::get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
{
	if (!home || !destination)
	{
		return false;
	}

	Vector home_position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(home, home_position, orientation);
	float home_distance = (owner->get_position() - home_position).magnitude_squared();

	Vector destination_position;
	pub::SpaceObj::GetLocation(destination, destination_position, orientation);
	float destination_distance = (owner->get_position() - destination_position).magnitude_squared();

	DirectiveList directives;
	const float range = 2500.0f;
	if (home_distance < destination_distance)
	{
		PlanRoute(owner->get_system(), owner->get_position(), home_position, directives, 1, range);
		reverse_route();
	}
	else
	{
		PlanRoute(owner->get_system(), owner->get_position(), destination_position, directives, 1, range);
	}

	if (directives.empty())
	{
		return false;
	}

	NpcDirective* first = directives.front();
	switch (first->get_type())
	{
	case NPC_DIRECTIVE_DOCK:
		kind = 2;
		object = static_cast<NpcDockDirective*>(first)->op.target;
		return true;

	case NPC_DIRECTIVE_GOTO_VEC:
		kind = 3;
		position = static_cast<NpcGotoDirective*>(first)->op.position;
		radius = 2000.0f;
		return true;
	}
	return false;
}

// ---- "nothing" ----------------------------------------------------------------------

NothingBehavior::NothingBehavior(const MetaBehaviorParams* params) : RouteBehavior(params)
{
	COMPTR<NpcDelayDirective> delay;
	NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
	delay->set_delay(10000.0f);
	directive = delay.ptr;
}

MetaBehavior* NothingBehavior::clone() const
{
	return new NothingBehavior(*this);
}

void NothingBehavior::apply()
{
	owner->cancel_directives();
	owner->add_directive(directive);
	owner->restart_directives();
}

// ---- "trade" ----------------------------------------------------------------------

// The approach to the destination ends within its radius + 3000.
TradeBehavior::TradeBehavior(const MetaBehaviorParams* params) : RouteBehavior(params), state(0),
	good(params->good), wanted_good(params->wanted_good)
{
	float radius;
	Vector center;
	pub::SpaceObj::GetRadius(destination, radius, center);
	task = new ApproachTask(params->owner, center, radius + APPROACH_MARGIN);
}

TradeBehavior::TradeBehavior(const TradeBehavior& other) : RouteBehavior(other), state(other.state),
	good(other.good), wanted_good(other.wanted_good)
{
	task = other.task != nullptr ? other.task->clone() : nullptr;
}

MetaBehavior* TradeBehavior::clone() const
{
	return new TradeBehavior(*this);
}

// To the destination (the task's directives), dock, wait, launch, turn round.
void TradeBehavior::apply()
{
	bool done = false;

	while (!done)
	{
		switch (state)
		{
		case 0:
		{
			DirectiveList steps;
			if (task->update(steps) == 3)
			{
				state = 1;
			}
			else
			{
				owner->set_directives(steps, static_cast<pub::AI::DirectivePriority>(0));
				done = true;
			}
			break;
		}

		case 1:
			dock();
			state = 2;
			done = true;
			break;

		case 2:
		{
			// Docked: wait there; without a reservation turn round at once.
			unsigned int target;
			unsigned int index;
			if (!FindDockReservation(owner->get_id(), target, index, nullptr))
			{
				reverse_route();
				state = 0;
			}
			else
			{
				wait();
				state = 3;
				done = true;
			}
			break;
		}

		case 3:
			launch();
			reverse_route();
			state = 0;
			done = true;
			break;
		}
	}
}

// The first waypoint of the way to the destination: its lane ring (or, beyond
// MAX_TRADE_DISTANCE, a point in its direction); the destination itself
// without one.
bool TradeBehavior::get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
{
	std::list<GuideWaypoint> waypoints;
	Vector from = owner->get_position();
	Vector to;
	Matrix orientation;

	pub::SpaceObj::GetLocation(destination, to, orientation);
	PlanWaypoints(owner->get_system(), from, to, waypoints, 1, 1500.0f, true);

	if (waypoints.empty() || waypoints.front().kind == 1)
	{
		kind = 2;
		object = destination;
		return true;
	}

	const GuideWaypoint& waypoint = waypoints.front();
	Vector ring;
	Matrix ring_orientation;
	pub::SpaceObj::GetLocation(waypoint.start_ring, ring, ring_orientation);

	if ((ring - from).magnitude_squared() > MAX_TRADE_DISTANCE_SQUARED)
	{
		// A point that far from the ship (shipped: from the system's origin).
		Vector offset = ring - from;
		offset.normalize();
		position = offset * MAX_TRADE_DISTANCE + from;
		kind = 3;
		radius = 500.0f;
	}
	else
	{
		kind = 2;
		object = waypoint.start_ring;
	}
	return true;
}

// The route and the goods change places; the approach heads for the new
// destination.
void TradeBehavior::reverse_route()
{
	std::swap(good, wanted_good);
	RouteBehavior::reverse_route();

	ApproachTask* approach = static_cast<ApproachTask*>(task);
	Vector position;
	Matrix orientation;
	float radius;
	Vector center;

	pub::SpaceObj::GetLocation(destination, position, orientation);
	pub::SpaceObj::GetRadius(destination, radius, center);
	approach->radius = radius + APPROACH_MARGIN;
	approach->position = position;
	approach->state = 0;
}

// ---- The approach -------------------------------------------------------------------

BehaviorTask* ApproachTask::clone() const
{
	return new ApproachTask(*this);
}

// The way to the position, one step at a time (state 1: a go-to keeps it
// going, 2: a dock ends it); at the end the followers are waited for.
int ApproachTask::update(DirectiveList& directives)
{
	for (;;)
	{
		switch (state)
		{
		case 0:
			PlanRoute(owner->get_system(), owner->get_position(), position, directives, 1, radius);
			if (directives.empty())
			{
				state = 4;
			}
			else
			{
				state = directives.front()->get_type() == NPC_DIRECTIVE_DOCK ? 2 : 1;
			}
			break;

		case 1:
		{
			// On from the end of the go-to it is on.
			Vector from;
			NpcDirective* current = *owner->get_current();
			if (current->get_type() == NPC_DIRECTIVE_GOTO_VEC)
			{
				from = static_cast<NpcGotoDirective*>(current)->op.position;
			}
			else
			{
				from = owner->get_position();
			}

			PlanRoute(owner->get_system(), from, position, directives, 1, radius);
			if (directives.empty())
			{
				state = 4;
			}
			else
			{
				switch (directives.front()->get_type())
				{
				case NPC_DIRECTIVE_GOTO_VEC:
					state = 1;
					break;

				case NPC_DIRECTIVE_DOCK:
					state = 2;
					break;
				}
			}
			break;
		}

		case 2:
			state = 3;
			continue;

		case 3:
			if (wait_for_followers(directives))
			{
				break;
			}
			state = 1;
			continue;

		case 4:
			break;

		default:
			continue;
		}

		return get_status();
	}
}

// True (and a one second delay directive added) while a ship of the owner's
// group flies a trade lane.
bool ApproachTask::wait_for_followers(DirectiveList& directives)
{
	std::vector<NpcDirectives*> group;
	CollectFollowers(group, owner->leader);

	for (NpcDirectives* ship : group)
	{
		if (ship->get_id() != owner->get_id() && ship->in_trade_lane())
		{
			COMPTR<NpcDelayDirective> delay;
			NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
			delay->set_delay(1.0f);
			directives.add(delay);
			return true;
		}
	}
	return false;
}

// ---- "wander" -------------------------------------------------------------------

WanderBehavior::WanderBehavior(const MetaBehaviorParams* params) : RouteBehavior(params), state(0), zone(params->zone),
	radius(WANDER_RADIUS), max_radius(WANDER_MAX_RADIUS), height(WANDER_HEIGHT)
{
}

MetaBehavior* WanderBehavior::clone() const
{
	return new WanderBehavior(*this);
}

// Away from an object that is too near; else to one of 16 points around the
// ship (in its zone, the way clear) - none free: a short wait with the
// points nearer, and from 100 on back to the zone's centre.
void WanderBehavior::apply()
{
	if (!state)
	{
		state = 1;
	}

	Vector position = owner->get_position();
	Vector nearest;

	if (FindNearObject(owner->get_system()->get_id(), position, g_wander_clearance, nearest))
	{
		Vector away = position - nearest;
		away.normalize();
		away.scale(200.0f);

		COMPTR<NpcGotoDirective> go;
		SetWanderGoto(go, position + away, 100.0f);
		directive = go.ptr;
	}
	else
	{
		Vector center = position;
		center.y = height;
		Vector points[16];
		GetWanderPoints(center, radius, max_radius, points);

		bool found = false;
		VectorSet<unsigned int> tried;
		tried.reserve(16);

		for (unsigned int tries = 0; tries < 16 && !found; tries++)
		{
			// A random point not tried yet.
			unsigned int index = 16 * rand() / 0x8000;
			while (tried.contains(index & 15))
			{
				index++;
			}
			index &= 15;
			tried.insert(index);

			if ((zone == nullptr || pub::Zone::ClassifyPoint(*zone, points[index]) < 1.0f) &&
				IsWayClear(position, points[index], owner->get_system()))
			{
				found = true;

				COMPTR<NpcGotoDirective> go;
				SetWanderGoto(go, points[index], 500.0f);
				directive = go.ptr;
				if (radius < WANDER_RADIUS)
				{
					max_radius = WANDER_MAX_RADIUS;
					radius = WANDER_RADIUS;
				}
			}
		}

		if (!found)
		{
			if (radius > 100.0f)
			{
				COMPTR<NpcDelayDirective> delay;
				NewDirective(NPC_DIRECTIVE_DELAY, delay, 1);
				delay->set_delay(0.5f);
				directive = delay.ptr;
				radius = radius * 0.5f;
				max_radius = max_radius * 0.5f;
			}
			else
			{
				// As shipped: without a zone the last directive is given
				// again.
				max_radius = WANDER_MAX_RADIUS;
				radius = WANDER_RADIUS;
				if (zone != nullptr)
				{
					Vector zone_center = pub::Zone::GetPos(*zone);
					Vector delta = zone_center - position;
					Vector target;
					if (delta.magnitude_squared() > 1000000.0f)
					{
						delta.normalize();
						delta *= 1000.0f;
						target = position + delta;
					}
					else
					{
						target = zone_center;
					}

					COMPTR<NpcGotoDirective> go;
					SetWanderGoto(go, target, 250.0f);
					directive = go.ptr;
				}
			}
		}
	}

	owner->cancel_directives();
	owner->add_directive(directive);
	owner->restart_directives();
}
