#include <math.h>

#include "CEqObj.h"
#include "CObject.h"
#include "CShip.h"
#include "CSimple.h"
#include "Common.h"
#include "FastInvSqrt.h"
#include "IObjDB.h"
#include "LaneAction.h"

/*
 * LaneAction.cpp
 *
 * Carrying a ship through a trade lane: the ship is beamed from ring to ring
 * at the lane's speed (the controller of its core), speeding up on entering,
 * slowing down towards the last ring, and off the lane when a ring is damaged
 * or the formation leader leaves it. Then get_lane_start, where a ship enters
 * a lane.
 */

namespace
{
	// The speed of a trade lane, m/s.
	const float LANE_SPEED = 2500.0f;

	// The CEqObj of a ship (null for another object).
	CEqObj* eqobj_of(const IObjRW* ship)
	{
		CObject* object = const_cast<CObject*>(ship->cobject());
		return object && (object->objectClass & CObject::CEQOBJ_MASK) == CObject::CEQOBJ_MASK ? static_cast<CEqObj*>(object) : nullptr;
	}
}

LaneAction::LaneAction(const IObjInspect* entrance_ring, const IObjInspect* second_ring, IObjRW* obj, bool instant,
	float position)
{
	ship = obj;
	entrance = entrance_ring;
	second = second_ring;

	// The lane is flown forwards when the second ring is the entrance's next.
	forward = true;
	unsigned int id = 0;
	entrance_ring->traverse_rings(id, true);
	if (id != second_ring->get_id())
	{
		forward = false;
	}

	unknown95 = false;
	unknownF8 = false;
	get_ring(entrance_ring, current);
	get_ring(second_ring, next);
	this->instant = instant;
	this->position = position;
	state = FINISHED;
	disrupted = false;
	time = 0.0f;
	speed = 0.0f;
	minSpeed = 0.0f;
	exitSpeed = 0.0f;
	start();
}

// The ship is handed to the lane: its speed (instant: the lane's at once,
// else the ship's own), no collisions, no other controls; this controller
// takes its core.
bool LaneAction::start()
{
	if (instant)
	{
		state = CRUISING;
		unsigned int id = 0;
		next.ring->traverse_rings(id, forward);
		if (!id)
		{
			state = ARRIVING;
		}
		minSpeed = 80.0f / LANE_SPEED;
		speed = 1.0f;
		time = 3.0f;
	}
	else
	{
		state = ACCELERATING;
		const float squared = ship.get()->get_velocity().magnitude_squared();
		speed = minSpeed = squared * fast_inv_sqrt(squared) / LANE_SPEED;
	}

	CObject* obj = const_cast<CObject*>(ship.get()->cobject());
	obj->enable_collisions_r(false);
	eqobj_of(ship.get())->set_control_exclusion(3);
	PhySys::Controller::Register(this, obj);
	startOrient = Quaternion(ship.get()->get_orientation());
	lanePos = ship.get()->get_position();
	return true;
}

// The ship's place between two rings: 'progress' is how far along from ->
// to it is (0 - 1), 'out' the place on the line between their hardpoints
// (with the first's orientation).
bool LaneAction::advance(const Ring& from, const Ring& to, float& progress, Transform& out)
{
	const Vector& start = from.hardpoint.get_position();
	const Vector& end = to.hardpoint.get_position();
	const Vector ship_pos = ship.get()->get_position();
	const float length = (end - start).magnitude();
	if (length > 0.00001)
	{
		Vector dir = end - start;
		dir.normalize();
		const float along = dot_product(ship_pos - start, dir) / dot_product(dir, dir);
		progress = along / length;
		out.translation = dir * along + start;
	}
	else
	{
		progress = 0.0f;
		out.set_position(start);
	}
	out = from.hardpoint.get_orientation();
	return true;
}

// The ring's lane hardpoint: HpRightLane, or - flying the lane backwards -
// HpLeftLane's position with HpRightLane's orientation turned round.
void LaneAction::get_ring(const IObjInspect* ring, Ring& info)
{
	info.ring = ring;
	Vector hp_pos;
	Matrix orientation;
	ring->get_hardpoint("HpRightLane", &hp_pos, &orientation);
	info.hardpoint.translation = hp_pos;
	if (forward)
	{
		info.hardpoint.set_orientation(orientation);
	}
	else
	{
		Matrix left;
		ring->get_hardpoint("HpLeftLane", &hp_pos, &left);
		info.hardpoint.translation = hp_pos;
		Matrix turn;
		turn.set_y_rotation(PI);
		info.hardpoint.set_orientation(turn * orientation);
	}
}

// One step of the lane: the ship moves along it (or off it, slowing down),
// passes rings, keeps its formation offset, and is beamed to its new place.
void LaneAction::do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>*)
{
	if (!ship.get() || state == LEFT)
	{
		finish(false);
		return;
	}

	const Transform ship_xform = ship.get()->get_transform();
	const float dt = event->delta_time;
	time += dt;
	float progress = 0.0f;
	Ring* to = &next;

	if (state == LEAVING)
	{
		xform = ship.get()->get_transform();
		if (exitSpeed == 0.0f)
		{
			exitSpeed = speed;
		}
		if (disrupted)
		{
			Matrix turn;
			turn.set_identity();
			turn.y_rotate_right(static_cast<float>(dt * -0.56));
			xform = turn * xform.get_orientation();
		}
		const float rate = static_cast<float>(exitSpeed - minSpeed * 0.4);
		speed -= rate * dt;
		if (speed <= minSpeed)
		{
			speed = minSpeed;
			state = LEFT;
			finish(false);
			return;
		}
	}
	else
	{
		advance(current, *to, progress, xform);
	}

	// A damaged ring ahead throws the ship off the lane half way to it.
	if (const IObjInspect* ring = to->ring)
	{
		float hit_pts = 1.0f;
		ring->get_status(hit_pts);
		if (hit_pts != 1.0f && progress >= 0.5)
		{
			if (ship.get()->is_player())
			{
				ship.get()->request_dock_cancel(1, 0);
			}
			disrupted = true;
			state = LEAVING;
			return;
		}
	}

	if (state == ACCELERATING || state == CRUISING || state == ARRIVING)
	{
		// The ring ahead is passed: the next becomes the one ahead, the
		// ship arrives at the last but one and leaves at the last.
		if (progress >= 1.0f)
		{
			if (IObjDB* db = CSimple::cast(const_cast<CObject*>(ship.get()->cobject()))->objectDB)
			{
				unsigned int id = 0;
				to->ring->traverse_rings(id, forward);
				current = *to;
				if (id)
				{
					const IObjInspect* found = db->find_object(id);
					get_ring(found, *to);
					progress = static_cast<float>(fmod(progress, 1.0));
					if (state != ARRIVING)
					{
						unsigned int after = id;
						to->ring->traverse_rings(after, forward);
						if (!after)
						{
							state = ARRIVING;
						}
					}
				}
				else
				{
					to->ring = nullptr;
					state = LEAVING;
				}
			}
		}

		// The formation offset (across the lane), or the offset from the
		// ship followed.
		IObjRW* leader = nullptr;
		ship.get()->get_formation_leader(leader);
		if (leader && leader != ship.get())
		{
			Vector offset;
			ship.get()->get_formation_offset(offset);
			offset.z = 0.0f;
			xform.translation += xform.rotate(offset);
		}
		else if (!ship.get()->is_player())
		{
			IObjRW* followed = nullptr;
			ship.get()->get_follow_leader(followed);
			if (followed)
			{
				Vector offset;
				ship.get()->get_follow_offset(offset);
				offset.z = 0.0f;
				xform.translation += xform.rotate(offset);
			}
		}

		// The leader left the lane: leave too once past it.
		if (!SinglePlayer() && leader && leader != ship.get())
		{
			bool in_lane = true;
			leader->is_using_tradelane(&in_lane);
			if (!in_lane)
			{
				Vector normal = -ship_xform.get_k();
				normal.normalize();
				const float distance = dot_product(normal, ship_xform.translation) - dot_product(normal, leader->get_position());
				if (distance > -500.0)
				{
					state = LEAVING;
					return;
				}
			}
		}
	}

	switch (state)
	{
	case ACCELERATING:
		speed += static_cast<float>(dt * 0.125);
		if (speed >= 1.0f)
		{
			state = CRUISING;
			speed = 1.0f;
		}
		break;

	case CRUISING:
		speed = 1.0f;
		break;

	case ARRIVING:
	{
		const float end_speed = static_cast<float>(400.0 / LANE_SPEED);
		speed = 1.0f - (1.0f - end_speed) * progress;
		break;
	}
	}

	const float lane_speed = LANE_SPEED * speed;
	const Vector step = -xform.get_k() * (lane_speed * dt);
	xform.translation += step;
	lanePos += step;

	// Entering, the ship turns into the lane within three seconds.
	if (state == ACCELERATING && time < 3.0)
	{
		const float t = static_cast<float>(time * (1.0 / 3.0));
		xform.set_orientation(slerp(startOrient, Quaternion(xform), t));
		xform.translation = lanePos * (1.0f - t) + xform.translation * t;
	}

	CObject* obj = const_cast<CObject*>(ship.get()->cobject());
	if (obj && (obj->objectClass & CObject::CSHIP_OBJECT) == CObject::CSHIP_OBJECT)
	{
		static_cast<CShip*>(obj)->set_tradelane_speed(lane_speed);
	}
	obj->beam_object(xform.translation, xform, true);
}

void LaneAction::request_exit()
{
	disrupted = true;
	state = LEAVING;
}

unsigned int LaneAction::get_entrance_ring()
{
	return entrance ? entrance->get_id() : 0;
}

unsigned int LaneAction::get_exit_ring()
{
	return current.ring ? current.ring->get_id() : 0;
}

const char* LaneAction::get_id() const
{
	return "LaneAction";
}

// The ship is given back: the controller lets its core go, collisions and
// controls are on again; unless 'stopped' (CShip::stop_tradelane, which has
// its own state) the ship is told the lane ended. It gets full throttle.
void LaneAction::finish(bool stopped)
{
	if (state == FINISHED)
	{
		return;
	}

	state = FINISHED;
	PhySys::Controller::UnRegister(this);
	if (ship.get())
	{
		CEqObj* eqobj = eqobj_of(ship.get());
		eqobj->set_control_exclusion(0);
		eqobj->enable_collisions_r(true);
		if (!stopped)
		{
			ship.get()->stop_tradelane();
		}
		ship.get()->set_throttle(1.0f);
	}
}

int get_lane_start(const IObjInspect* self, const IObjInspect* ring, const IObjInspect*& start, Vector& pos, Vector& dir, IObjDB* db)
{
	if (!self || !ring)
	{
		return -4;
	}

	bool forward;
	const int result = start ? start->get_lane_direction(ring->get_transform(), &forward)
		: ring->get_lane_direction(self->get_transform(), &forward);
	if (result != 0)
	{
		return -4;
	}

	// The neighbour that way, else the one the other way; -4 without either.
	// (The shipped code went on with no neighbour, a null dereference.)
	unsigned int id = 0;
	ring->traverse_rings(id, forward);
	start = db->find_object(id);
	if (!start)
	{
		forward = !forward;
		ring->traverse_rings(id, forward);
		start = db->find_object(id);
		if (!start)
		{
			return -4;
		}
	}

	Vector hp_pos;
	Matrix hp_orient;
	if (ring->get_hardpoint(forward ? "HpRightLane" : "HpLeftLane", &hp_pos, &hp_orient))
	{
		return -5;
	}
	pos = hp_pos;
	dir = normalized(start->get_position() - ring->get_position());
	return 0;
}
