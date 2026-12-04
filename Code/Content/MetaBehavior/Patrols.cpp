#include <stdlib.h>

#include "MetaBehavior/MetaBehavior.h"

/*
 * Patrols.cpp
 *
 * "patrol_path": a police or military ship flies its patrol path point by
 * point to a base at its end, docks, waits, launches and flies back; on the
 * way its cargo scan (ScanTask.cpp) may take over.
 */

namespace
{
	// The radius of a point of the path.
	const float PATH_POINT_RADIUS = 500.0f;
}

// ---- PatrolBehavior -----------------------------------------------------------------

PatrolBehavior::PatrolBehavior(const MetaBehaviorParams* params) : RouteBehavior(params), active(true),
	scan_enabled(true), state(0)
{
	path = new PathTask(params);
	scan = new ScanTask(params->owner);
	AddGuidedShip(owner);
}

PatrolBehavior::PatrolBehavior(const PatrolBehavior& other) : RouteBehavior(other), active(other.active),
	scan_enabled(other.scan_enabled), state(other.state)
{
	path = other.path != nullptr ? static_cast<PathTask*>(other.path->clone()) : nullptr;
	scan = other.scan != nullptr ? static_cast<ScanTask*>(other.scan->clone()) : nullptr;
}

PatrolBehavior::~PatrolBehavior()
{
	if (owner != nullptr)
	{
		RemoveGuidedShip(owner);
	}
	delete path;
	delete scan;
}

MetaBehavior* PatrolBehavior::clone() const
{
	return new PatrolBehavior(*this);
}

void PatrolBehavior::reset()
{
	state = 0;
}

void PatrolBehavior::set_owner(NpcShip* owner)
{
	if (this->owner != nullptr)
	{
		RemoveGuidedShip(this->owner);
	}
	this->owner = owner;
	path->set_owner(owner);
	scan->set_owner(owner);
	if (this->owner != nullptr)
	{
		AddGuidedShip(this->owner);
	}
}

void PatrolBehavior::scan_state_change(bool enable)
{
	scan_enabled = enable;
	scan->set_enabled(enable && active);
}

// The scan hears the events: a scan that starts (1) takes the directives
// over, one whose status changes gives them back to the path.
void PatrolBehavior::handle_event(int event, const void* data)
{
	int status = scan->get_status();
	int result = scan->handle_event(event, data);

	if (result == 1)
	{
		state = 5;
		apply();
	}
	else if (status != result)
	{
		state = 1;
		apply();
	}
}

// Along the path (1) - or the scan's directives (5) - to its end, dock (2),
// wait (3), launch and back along the path to a point near the new
// destination (4).
void PatrolBehavior::apply()
{
	bool done = false;

	while (!done)
	{
		switch (state)
		{
		case 0:
			state = 1;
			break;

		case 1:
		{
			DirectiveList directives;
			if (path->update(directives) == 3)
			{
				state = 2;
			}
			else
			{
				owner->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
				done = true;
			}
			break;
		}

		case 5:
		{
			DirectiveList directives;
			if (scan->update(directives) == 1)
			{
				if (!directives.empty())
				{
					owner->set_directives(directives, static_cast<pub::AI::DirectivePriority>(0));
				}
				done = true;
			}
			else
			{
				state = 1;
			}
			break;
		}

		case 2:
			active = false;
			scan->set_enabled(scan_active());
			dock();
			state = 3;
			done = true;
			break;

		case 3:
		{
			unsigned int target;
			unsigned int index;
			if (!FindDockReservation(owner->get_id(), target, index, nullptr))
			{
				reverse_route();
				state = 1;
			}
			else
			{
				wait();
				state = 4;
				done = true;
			}
			break;
		}

		case 4:
		{
			launch();
			reverse_route();

			// A destination near no point of the path keeps the path's end
			// (shipped: read a point of the empty list).
			std::vector<int> points;
			path->path->get_object_points(destination, points);
			int count = static_cast<int>(points.size());
			path->turn(count != 0 ? points[count * rand() / 0x8000] : path->end);

			state = 1;
			active = true;
			scan->set_enabled(scan_active());
			done = true;
			break;
		}
		}
	}
}

// The point of the path it flies to; the destination when it does not fly.
bool PatrolBehavior::get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
{
	if (!path->get_destination(kind, position, object, radius))
	{
		kind = 2;
		object = destination;
	}
	return true;
}

int PatrolBehavior::get_waypoints_left()
{
	return path->get_points_left();
}

// ---- PathTask -----------------------------------------------------------------------

BehaviorTask* PathTask::clone() const
{
	return new PathTask(*this);
}

int PathTask::get_status()
{
	switch (state)
	{
	case 1:
	case 2:
		return 1;

	case 4:
		return 3;
	}
	return 2;
}

// The point it flies to (a point farther than MAX_TRADE_DISTANCE is taken
// that far in its direction).
bool PathTask::get_destination(int& kind, Vector& position, unsigned int& object, float& radius)
{
	radius = PATH_POINT_RADIUS;
	if (state != 1 && state != 2 && state != 3)
	{
		return false;
	}

	state = 3;
	kind = 3;

	Vector delta = path->points[index] - owner->get_position();
	if (delta.magnitude_squared() > MAX_TRADE_DISTANCE_SQUARED)
	{
		delta.normalize();
		position = delta * MAX_TRADE_DISTANCE + owner->get_position();
	}
	else
	{
		position = path->points[index];
	}
	return true;
}

int PathTask::get_points_left()
{
	if (state != 2 && state != 1)
	{
		return 0;
	}

	int count = static_cast<int>(path->points.size());
	if (direction > 0)
	{
		return index <= end ? end - index : end - index + count + 1;
	}
	return index >= end ? index - end : index - end + count + 1;
}

// The next point: a loop goes round, a path that is no loop turns at its
// ends.
void PathTask::next_point()
{
	if (index == end)
	{
		return;
	}

	int last = static_cast<int>(path->points.size()) - 1;
	if (direction == -1 && index == 0)
	{
		if (path->loop)
		{
			index = last - 1;
		}
		else
		{
			direction = 1;
			index = 1;
		}
	}
	else if (direction == 1 && index == last)
	{
		if (path->loop)
		{
			index = 1;
		}
		else
		{
			index--;
			direction = -1;
		}
	}
	else
	{
		index += direction;
	}
}

// A go-to directive to the current point; once the ship's go-to reached it,
// on to the next one - at the end of the way the task is done.
int PathTask::update(DirectiveList& directives)
{
	switch (state)
	{
	case 1:
	{
		COMPTR<NpcGotoDirective> go;
		NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
		go->set_target(path->points[index], PATH_POINT_RADIUS, -1.0f, 0, false, false);
		go->op.keepMoving = true;
		directives.add(go);
		state = 2;
		break;
	}

	case 2:
	{
		NpcDirective* current = *owner->get_current();
		if (current->get_type() == NPC_DIRECTIVE_GOTO_VEC)
		{
			Vector target = static_cast<NpcGotoDirective*>(current)->op.position;
			if (index != end)
			{
				if (target.equal(path->points[index], 1.0f))
				{
					next_point();
				}
			}
			else if (target.equal(path->points[index], 1.0f))
			{
				state = 4;
			}
		}

		if (state != 4)
		{
			COMPTR<NpcGotoDirective> go;
			NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
			go->set_target(path->points[index], PATH_POINT_RADIUS, -1.0f, 0, false, false);
			go->op.keepMoving = true;
			directives.add(go);
		}
		break;
	}

	case 3:
		state = 2;
		update(directives);
		break;
	}

	return get_status();
}
