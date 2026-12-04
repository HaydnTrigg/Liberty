#include <algorithm>

#include <Common/ObjectType.h>

#include "MetaBehavior/MetaBehavior.h"

/*
 * GuideBehaviors.cpp
 *
 * The guides: an NPC ship that leads another ship (usually a player's) along
 * waypoints - trade lanes and free points - to a destination ("goto_guide")
 * or to a dock ("dock_guide"). The guide waits for the guided ship, calls it
 * when it lags behind, follows it into the lanes and stops while either is
 * attacked.
 *
 * The states: 1 start, 2 to the start of the waypoint, 3 wait for the guided
 * ship, 4 under attack, 5 to the lane entry with the guided ship, 6 to the
 * end of a free waypoint, 7 through the lane, 8 to where the guided ship can
 * join, 9 at the end of the waypoint, 10 at the destination; the dock guide
 * adds 12 docking and 13 docked.
 */

namespace
{
	// A guide's waypoint is reached within this range (or the guide's radius
	// if that is larger).
	const float GUIDE_RANGE = 1500.0f;

	// How near the guided object a waypoint end or a lane entry has to be to
	// count.
	const float WAYPOINT_RANGE = 1500.0f;
	const float LANE_ENTRY_RANGE = 3000.0f;

	// How long the guide waits between its "get going" calls.
	const float COMMAND_INTERVAL = 30.0f;

	// The waypoints of a guide from 'from' to 'to'.
	void PlanGuideWaypoints(SystemInfo* system, const Vector& from, const Vector& to, std::list<GuideWaypoint>& waypoints)
	{
		waypoints.clear();
		PlanWaypoints(system, from, to, waypoints, 25, 1000.0f, false);
	}

	// A guide's call to the guided object (a voice line of the guide's voice).
	void SayGuideLine(NpcShip* owner, unsigned int target, const char* line)
	{
		unsigned int voice = 0;
		pub::SpaceObj::GetVoiceID(owner->get_id(), voice);

		SystemInfo* system = owner->get_system();
		if (system != nullptr)
		{
			TString<64> text;
			if (GetLineVariant(line, "-", voice, text) == 0)
			{
				system->send_comm(owner->get_id(), target, pub::GetNicknameId(text), 0, 0, nullptr, 0.5f);
			}
		}
	}
}

// ---- GotoGuideBehavior --------------------------------------------------------------

// (target, last_state, get_going_timer and get_going_calls were not initialised.)
GotoGuideBehavior::GotoGuideBehavior(const GotoGuideDef* def) : GuideBehavior(def), offset(def->offset),
	destination(def->destination), radius(def->radius), target_name(def->target), target(0), cruise(def->cruise),
	no_cruise(def->no_cruise), lead(def->lead), state(1), last_state(0), priority(def->priority),
	waypoints(def->waypoints), get_going_timer(0.0f), get_going_calls(0), changed(false), node_end_called(false)
{
	if (owner != nullptr)
	{
		refresh();

		SystemInfo* system = owner->get_system();
		if (system != nullptr && waypoints.empty())
		{
			PlanGuideWaypoints(system, owner->get_position(), destination, waypoints);
		}
		AddGuidedShip(owner);
	}
}

GotoGuideBehavior::~GotoGuideBehavior()
{
	pub::AI::lock_maneuvers(target, false);
	RemoveGuidedShip(owner);
}

MetaBehavior* GotoGuideBehavior::clone() const
{
	return new GotoGuideBehavior(*this);
}

// The waypoints are planned again for the new owner.
void GotoGuideBehavior::set_owner(NpcShip* owner)
{
	bool first = this->owner == nullptr;
	if (!first)
	{
		RemoveGuidedShip(this->owner);
	}

	this->owner = owner;
	if (owner != nullptr)
	{
		if (first)
		{
			refresh();
		}

		SystemInfo* system = owner->get_system();
		if (system != nullptr)
		{
			PlanGuideWaypoints(system, owner->get_position(), destination, waypoints);
		}
		AddGuidedShip(owner);
	}
}

// The guided object: its nickname in the owner's system.
void GotoGuideBehavior::refresh()
{
	if (owner != nullptr)
	{
		target = owner->get_system()->find_object_id(target_name, owner->get_controller());
	}
}

void GotoGuideBehavior::reset()
{
	state = 1;
	last_state = 0;
}

// The next point of the current waypoint (the state before the last change
// tells which end); a reached end moves on. Another previous state, or a
// reached end whose state is already set, finds nothing (shipped: looped
// forever).
bool GotoGuideBehavior::get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
{
	bool found = false;

	if (waypoints.empty())
	{
		return false;
	}

	// As shipped: the waypoint is the first one when the search starts.
	GuideWaypoint waypoint = waypoints.front();
	while (!found && !waypoints.empty())
	{
		switch (last_state)
		{
		case 2:
			if ((owner->get_position() - waypoint.start).fast_magnitude() < GUIDE_RANGE)
			{
				if (state == 6)
				{
					return false;
				}
				set_state(6);
			}
			else
			{
				kind = 3;
				position = waypoint.start;
				radius = GUIDE_RANGE;
				found = true;
			}
			break;

		case 3:
		case 5:
			kind = 3;
			position = waypoint.end;
			radius = GUIDE_RANGE;
			found = true;
			break;

		case 6:
			if ((owner->get_position() - waypoint.end).fast_magnitude() < GUIDE_RANGE)
			{
				if (state == 9)
				{
					return false;
				}
				set_state(9);
			}
			else
			{
				kind = 3;
				position = waypoint.end;
				radius = GUIDE_RANGE;
				found = true;
			}
			break;

		case 9:
			waypoints.pop_front();
			set_state(waypoints.empty() ? 10 : 2);
			break;

		default:
			return false;
		}
	}

	return found;
}

// For state 7: whether 'object' (a lane ring) is a ring of the current
// waypoint's lane; otherwise whether the guided ship flies with the owner's
// group.
bool GotoGuideBehavior::check_target(int state, unsigned int object)
{
	if (state != 7)
	{
		return target_in_group();
	}

	GuideWaypoint waypoint = current_waypoint();
	SystemInfo* system = owner->get_system();
	if (waypoint.kind != 0 || system == nullptr)
	{
		return false;
	}

	std::vector<TradeLaneRing> rings;
	if (system->get_trade_lane(object, rings))
	{
		for (const TradeLaneRing& ring : rings)
		{
			if (ring.ring == waypoint.start_ring || ring.ring == waypoint.end_ring)
			{
				return true;
			}
		}
	}
	return false;
}

// The ring of the current waypoint's lane nearest to the guided object, if it
// is within LANE_ENTRY_RANGE of it (into lane_entry).
bool GotoGuideBehavior::find_lane_entry()
{
	GuideWaypoint waypoint = current_waypoint();
	if (waypoint.kind != 0)
	{
		return false;
	}

	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(target, position, orientation);

	SystemInfo* system = owner->get_system();
	if (system == nullptr)
	{
		return false;
	}

	std::vector<TradeLaneRing> rings;
	if (!system->get_trade_lane(waypoint.start_ring, rings))
	{
		return false;
	}

	TradeLaneRing ring = FindNearestRing(position, rings, nullptr);
	if ((position - ring.position).magnitude_squared() < LANE_ENTRY_RANGE * LANE_ENTRY_RANGE)
	{
		lane_entry = ring.position;
		return true;
	}
	return false;
}

// A waypoint end near the guided object (within WAYPOINT_RANGE) while the
// owner is 2000 or more away from it, into lane_entry (the start of the first
// waypoint does not count).
bool GotoGuideBehavior::find_near_waypoint()
{
	if (waypoints.empty())
	{
		return false;
	}

	Vector position;
	Matrix orientation;
	pub::SpaceObj::GetLocation(target, position, orientation);

	for (std::list<GuideWaypoint>::iterator it = waypoints.begin(); it != waypoints.end(); ++it)
	{
		if (it != waypoints.begin() && (position - it->start).magnitude_squared() < WAYPOINT_RANGE * WAYPOINT_RANGE &&
			(owner->get_position() - position).magnitude_squared() >= 4000000.0f)
		{
			lane_entry = it->start;
			return true;
		}
		if ((position - it->end).magnitude_squared() < WAYPOINT_RANGE * WAYPOINT_RANGE &&
			(owner->get_position() - position).magnitude_squared() >= 4000000.0f)
		{
			lane_entry = it->end;
			return true;
		}
	}
	return false;
}

// The guide's events: the guided ship's lane and formation requests, the
// heartbeat (the guide's progress), the fights around it.
void GotoGuideBehavior::handle_event(int event, const void* data)
{
	float range = GUIDE_RANGE < radius ? radius : GUIDE_RANGE;

	if (owner == nullptr)
	{
		return;
	}

	if (waypoints.empty())
	{
		set_state(10);
	}
	GuideWaypoint waypoint = current_waypoint();
	int kind = waypoint.kind;

	switch (event)
	{
	case CONTROLLER_MSG_LANE_REQUEST:
	{
		const LaneRequestMessage* request = static_cast<const LaneRequestMessage*>(data);
		if (state >= 2 && state <= 5 && request->ship == target && check_target(7, request->target))
		{
			set_state(7);
		}
		break;
	}

	case CONTROLLER_MSG_TRADELANE_ENTER:
	{
		const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);
		if (lane->ship == target && check_target(7, lane->ring1))
		{
			pub::AI::lock_maneuvers(target, true);
		}
		break;
	}

	case CONTROLLER_MSG_FORMATION_REQUEST:
	{
		const ShipRequestMessage* request = static_cast<const ShipRequestMessage*>(data);
		if (state == 3 && target == request->ship && owner->get_id() == request->target)
		{
			set_state(7);
		}
		break;
	}

	case CONTROLLER_MSG_OBJECT_DESTROYED:
		if (state == 4)
		{
			const ObjectDestroyedMessage* destroyed = static_cast<const ObjectDestroyedMessage*>(data);
			std::list<unsigned int>::iterator it = std::find(attackers.begin(), attackers.end(), destroyed->object);
			if (it != attackers.end())
			{
				attackers.erase(it);
			}
			if (attackers.empty())
			{
				owner->set_quiet(false);
				set_state(last_state);
			}
		}
		break;

	case CONTROLLER_MSG_HEARTBEAT:
		switch (state)
		{
		case 1:
			set_state(2);
			break;

		case 2:
			if ((owner->get_position() - waypoint.start).magnitude_squared() < range * range)
			{
				if (kind == 0)
				{
					// A lane: the player enters it with the guide, or is
					// told to.
					MPlayer* player = FindPlayerByShip(target);
					if (player != nullptr)
					{
						if (check_target(player->get_maneuver(), player->get_maneuver_target()))
						{
							set_state(7);
						}
						else
						{
							SayGuideLine(owner, target, "mb_gg_cmd_enter_tl");
							set_state(3);
						}
					}
				}
				else if (kind == 1)
				{
					set_state(6);
				}
			}
			else if (find_near_waypoint())
			{
				set_state(8);
			}
			break;

		case 3:
			if ((find_lane_entry() || target_in_group()) && !owner->is_class_member(SHIPCLASS_LARGE_SHIPS))
			{
				get_going_timer = 0;
				get_going_calls = 0;
				set_state(5);
			}
			else if (find_near_waypoint())
			{
				get_going_timer = 0;
				get_going_calls = 0;
				set_state(8);
			}
			else if (get_going_timer >= COMMAND_INTERVAL)
			{
				// After five calls the guide goes on alone.
				if (get_going_calls >= 5)
				{
					if (kind == 0)
					{
						set_state(7);
					}
					else if (kind == 1)
					{
						set_state(6);
					}
				}
				else
				{
					SayGuideLine(owner, target, "mb_gg_cmd_get_going");
					get_going_calls++;
				}
				get_going_timer = 0;
			}
			get_going_timer += *static_cast<const float*>(data);
			break;

		case 5:
		{
			MPlayer* player = FindPlayerByShip(target);
			if (find_lane_entry() || target_in_group())
			{
				if (player != nullptr && check_target(player->get_maneuver(), player->get_maneuver_target()))
				{
					set_state(7);
				}
				else if ((owner->get_position() - waypoint.end).magnitude_squared() < range * range)
				{
					set_state(9);
				}
			}
			else
			{
				set_state(3);
			}
			break;
		}

		case 6:
		case 7:
			if ((owner->get_position() - waypoint.end).magnitude_squared() < range * range)
			{
				set_state(9);
			}
			break;

		case 8:
			if ((owner->get_position() - lane_entry).magnitude_squared() < range * range)
			{
				SystemInfo* system = owner->get_system();
				if (system != nullptr)
				{
					PlanGuideWaypoints(system, owner->get_position(), destination, waypoints);
				}
				set_state(2);
			}
			break;

		case 9:
		{
			NpcDirectives* ship = nullptr;
			SystemInfo* system = owner->get_system();
			if (system != nullptr)
			{
				ship = system->find_ship(target);
			}

			if (find_near_waypoint())
			{
				node_end_called = false;
				set_state(8);
			}
			else if (ship != nullptr && (ship->get_position() - owner->get_position()).magnitude_squared() < 4000000.0f)
			{
				node_end_called = false;
				waypoints.pop_front();
				set_state(waypoints.empty() ? 10 : 2);
			}
			else if (!node_end_called)
			{
				node_end_called = true;
				SayGuideLine(owner, target, "mb_gg_cmd_at_node_end");
			}
			break;
		}

		case 10:
			done = true;
			break;
		}
		break;

	case CONTROLLER_MSG_TRADELANE_LEAVE:
	{
		const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);
		if (lane->ship == target)
		{
			pub::AI::lock_maneuvers(target, false);
		}
		if (lane->ship == owner->get_id() && state == 7 &&
			(owner->get_position() - waypoint.end).magnitude_squared() > range * range)
		{
			set_state(3);
		}
		break;
	}

	case CONTENT_MSG_COMBAT_STATE:
	{
		// A fight that involves the guide or the guided object.
		const CombatStateMessage* combat = static_cast<const CombatStateMessage*>(data);
		const int type = combat->type;
		const unsigned int attacker = combat->sender;
		const bool involved = attacker == target || attacker == owner->get_id() || combat->receiver == target ||
			combat->receiver == owner->get_id();

		switch (state)
		{
		case 4:
			if (type == 4 || type == 3)
			{
				// All clear from one of them.
				std::list<unsigned int>::iterator it = std::find(attackers.begin(), attackers.end(), attacker);
				if (it != attackers.end())
				{
					attackers.erase(it);
				}
				if (attackers.empty())
				{
					owner->set_quiet(false);
					set_state(last_state);
				}
			}
			else if (type == 0 && involved)
			{
				if (std::find(attackers.begin(), attackers.end(), attacker) == attackers.end())
				{
					attackers.push_back(attacker);
				}
			}
			break;

		case 2:
		case 3:
		case 5:
		case 7:
			if (type == 0 && involved)
			{
				if (std::find(attackers.begin(), attackers.end(), attacker) == attackers.end())
				{
					attackers.push_back(attacker);
				}
				// Back to waiting after the fight, not into the lane.
				if (state == 7)
				{
					state = 3;
				}
				owner->set_quiet(true);
				set_state(4);
			}
			break;
		}
		break;
	}
	}

	if (changed)
	{
		apply();
	}
}

// The directives of the new state (once per change, not while the owner flies
// a trade lane).
void GotoGuideBehavior::apply()
{
	GuideWaypoint waypoint = current_waypoint();

	if (!changed || owner->in_trade_lane())
	{
		return;
	}

	changed = false;
	DirectiveList directives;

	switch (state)
	{
	case 2:
	{
		COMPTR<NpcGuideDirective> go;
		NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
		go->setup(target, offset, waypoint.start, 500.0f, no_cruise, cruise, lead, false);
		directive = go.ptr;
		directives.add(directive);
		break;
	}

	case 3:
		owner->cancel_directives();
		break;

	case 5:
	{
		COMPTR<NpcGuideDirective> go;
		CreateDirective(NPC_DIRECTIVE_GUIDE, go);
		go->setup(target, offset, lane_entry, 500.0f, no_cruise, cruise, lead, false);
		directive = go.ptr;
		directives.add(directive);
		break;
	}

	case 6:
	{
		COMPTR<NpcGuideDirective> go;
		NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
		go->setup(target, offset, waypoint.end, 500.0f, no_cruise, cruise, lead, true);
		directive = go.ptr;
		directives.add(directive);
		break;
	}

	case 7:
	{
		// Into the lane at the ring nearest to the guide.
		SystemInfo* system = owner->get_system();
		if (system != nullptr)
		{
			std::vector<TradeLaneRing> rings;
			system->get_trade_lane(waypoint.end_ring, rings);
			TradeLaneRing ring = FindNearestRing(owner->get_position(), rings, nullptr);

			COMPTR<NpcDockDirective> dock;
			CreateDirective(NPC_DIRECTIVE_DOCK, dock);
			dock->set_target(ring.ring, waypoint.end_ring);
			directive = dock.ptr;
			directives.add(directive);
		}
		break;
	}

	case 8:
	{
		SystemInfo* system = owner->get_system();
		if (system != nullptr)
		{
			PlanRoute(system, owner->get_position(), lane_entry, directives, 25, radius);
		}
		break;
	}

	case 10:
	{
		COMPTR<NpcGuideDirective> go;
		NewDirective(NPC_DIRECTIVE_GUIDE, go, priority);
		go->setup(target, offset, destination, radius, no_cruise, cruise, lead, false);
		directive = go.ptr;
		directives.add(directive);
		break;
	}
	}

	owner->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
}

// ---- DockGuideBehavior --------------------------------------------------------------

// The destination is the dock target's position (refresh).
DockGuideBehavior::DockGuideBehavior(const DockGuideDef* def) : GotoGuideBehavior(def), dock_target(def->dock_target),
	dock_changed(false), docked(false)
{
	refresh();
	if (owner != nullptr)
	{
		SystemInfo* system = owner->get_system();
		if (system != nullptr)
		{
			PlanGuideWaypoints(system, owner->get_position(), destination, waypoints);
		}
	}
}

DockGuideBehavior::DockGuideBehavior(const DockGuideBehavior& other) : GotoGuideBehavior(other),
	dock_target(other.dock_target), dock_changed(other.dock_changed), docked(false)
{
	refresh();
}

MetaBehavior* DockGuideBehavior::clone() const
{
	return new DockGuideBehavior(*this);
}

void DockGuideBehavior::refresh()
{
	Matrix orientation;

	GotoGuideBehavior::refresh();
	pub::SpaceObj::GetLocation(dock_target, destination, orientation);
}

// At the destination the guide docks with the dock target (12) until it is
// docked (13); until then the goto guide's events.
void DockGuideBehavior::handle_event(int event, const void* data)
{
	switch (event)
	{
	case CONTROLLER_MSG_HEARTBEAT:
		switch (state)
		{
		case 13:
			done = true;
			break;

		case 10:
			docked = true;
			done = false;
			set_dock_state(12);
			break;

		default:
			if (!docked)
			{
				GotoGuideBehavior::handle_event(event, data);
			}
			break;
		}
		break;

	case CONTROLLER_MSG_DOCKED:
		if (state != 12)
		{
			if (!docked)
			{
				GotoGuideBehavior::handle_event(event, data);
			}
		}
		else
		{
			// Landed at the base of a station, or moored at a docking ring.
			const DockedMessage* dock = static_cast<const DockedMessage*>(data);
			unsigned int type;
			if (dock->ship == owner->get_id() && pub::SpaceObj::GetType(dock_target, type) == 0)
			{
				unsigned int base = 0;
				pub::SpaceObj::GetDockingTarget(dock_target, base);
				if (((type & OBJ_STATION) && !IsNullID(dock->target) && base == dock->target) ||
					((type & OBJ_DOCKING_RING) && dock_target == dock->host))
				{
					set_dock_state(13);
				}
			}
		}
		break;

	case CONTROLLER_MSG_JUMP_OUT:
		if (state != 12)
		{
			if (!docked)
			{
				GotoGuideBehavior::handle_event(event, data);
			}
		}
		else
		{
			const JumpOutMessage* jump = static_cast<const JumpOutMessage*>(data);
			unsigned int type;
			if (jump->ship == owner->get_id() && pub::SpaceObj::GetType(dock_target, type) == 0 &&
				(type & OBJ_GATES) && dock_target == jump->gate)
			{
				set_dock_state(13);
			}
		}
		break;

	case CONTROLLER_MSG_TRADELANE_ENTER:
		if (state != 12)
		{
			if (!docked)
			{
				GotoGuideBehavior::handle_event(event, data);
			}
		}
		else
		{
			const TradelaneMessage* lane = static_cast<const TradelaneMessage*>(data);
			if (lane->ship == owner->get_id() && lane->ring1 == dock_target)
			{
				set_dock_state(13);
			}
		}
		break;

	default:
		if (!docked)
		{
			GotoGuideBehavior::handle_event(event, data);
		}
		break;
	}

	if (dock_changed)
	{
		apply();
	}
}

void DockGuideBehavior::apply()
{
	if (!docked)
	{
		GotoGuideBehavior::apply();
	}

	if (dock_changed && !owner->in_trade_lane())
	{
		if (state == 12)
		{
			DirectiveList directives;
			COMPTR<NpcDockDirective> dock;
			CreateDirective(NPC_DIRECTIVE_DOCK, dock);
			dock->set_target(dock_target, ALL_OBJECTS);
			directive = dock.ptr;
			directives.add(directive);
			owner->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
		}
		dock_changed = false;
	}
}
