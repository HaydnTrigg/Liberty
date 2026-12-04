#include <math.h>
#include <stdlib.h>

#include <Common/CShip.h>
#include <Common/Common.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"

/*
 * DockBehavior.cpp
 *
 * BEHAVIOR 7 "Dock": flies the ship to its target with the goto behaviour,
 * asks for a dock port and flies through the port's hardpoints (or along a
 * spline) into it; trade lanes and jump gates are entered through their
 * approach corridor. Also PaceKeeper, the distance band kept from an escort,
 * which GotoBehavior uses too.
 */

// The speed limit while the ship flies freely.
static const float MAX_DOCK_SPEED = 1000.0f;

// The arrive distance at the entry point.
static const float ENTRY_DISTANCE = 64.0f;

// A target that moves faster than this (squared) is not docked with.
static const float DOCK_TARGET_SPEED_SQUARED = 0.3f;

// How far in front of the corridor's approach point the entry point lies.
static const float APPROACH_DISTANCE = 200.0f;

// A player's ship farther than this from the target does not start docking.
static const float RANGE = 10000.0f;
static const float RANGE_SQUARED = RANGE * RANGE;

// The random height of the entry point beside the corridor.
static const float WANDER = 128.0f;

// The spline's tangents (start_spline), as factors of its chord.
static const float SPLINE_TANGENT_IN = 0.5f;
static const float SPLINE_TANGENT_OUT = 2.5f;

// The range of the approach directive.
static const float GOTO_RANGE = 1000.0f;

// The speed limit of the last steps.
static const float DOCK_SPEED = 18.0f;

// The arrive distances at the entry point, the approach point and the dock
// point (flying straight in).
static const float ENTER_ARRIVE_DISTANCE = 10.0f;
static const float APPROACH_ARRIVE_DISTANCE = 15.0f;
static const float DOCK_ARRIVE_DISTANCE = 25.0f;

PaceKeeper::PaceKeeper()
{
	near_distance = far_distance = 0.0f;
	object = nullptr;
}

void PaceKeeper::init(PilotState* state, IObjRW* obj, float near_dist, float far_dist, float ratio)
{
	near_distance = near_dist;
	far_distance = far_dist;
	object = obj;
	zone = 0;
	last_zone = 0;
	if (IObjRW* o = object.get())
	{
		if (ratio > 0.0)
		{
			speed_ratio = ratio;
		}
		else
		{
			speed_ratio = TurnHelper::get_speed(state->ship.get(), 1.0f, 4) / TurnHelper::get_speed(o, 1.0f, 1);
		}
		if (speed_ratio < 1.0f)
		{
			speed_ratio = 1.0f;
		}
	}
}

unsigned int PaceKeeper::get_object_id()
{
	IObjRW* o = object.get();
	return o ? o->get_id() : 0;
}

float PaceKeeper::get_far_distance(bool cruise)
{
	return cruise ? far_distance * speed_ratio : far_distance;
}

float PaceKeeper::get_near_distance(bool cruise)
{
	return cruise ? near_distance * speed_ratio : near_distance;
}

// Where the ship is in the band (zone), with 50 of hysteresis at both edges.
void PaceKeeper::update(PilotState* state, const Vector& pos)
{
	IObjRW* o = object.get();
	if (!o)
	{
		return;
	}

	last_zone = zone;
	const Vector d = o->get_position() - pos;
	const float clearance = TurnHelper::get_clearance(&state->info, pos);
	zone = 0;
	if (clearance > d.magnitude())
	{
		zone = 1;
	}

	const float distance = TurnHelper::get_distance(&state->info, object.get());
	bool cruise;
	object.get()->is_cruise_active(cruise);
	if (distance <= get_near_distance(cruise) - 50.0f)
	{
		zone |= 2;
	}
	else if (distance <= get_near_distance(cruise) + 50.0f)
	{
		zone |= last_zone;
	}
	if (distance <= get_far_distance(cruise) - 50.0f)
	{
		zone |= 4;
	}
	else if (distance <= get_far_distance(cruise) + 50.0f)
	{
		zone |= last_zone;
	}
}

// The speed to fly at: the object's within the near distance, less and less
// towards the far distance, never more than the ship's own.
float PaceKeeper::get_speed(const IObjRW* self, PilotState* state, int thrust_type, float throttle)
{
	float speed = 0.0f;
	if (object.get())
	{
		const float t = thrust_type == 1 ? throttle : 1.0f;
		const float own = TurnHelper::get_speed(self, t, thrust_type);
		if (!(zone & 3))
		{
			if (zone & 4)
			{
				const float f = 1.0f - (TurnHelper::get_distance(&state->info, object.get()) - near_distance) /
					(far_distance - near_distance);
				speed = TurnHelper::get_speed(object.get(), 1.0f, thrust_type) * f * f;
				if (speed < 10.0f)
				{
					speed = 0.0f;
				}
			}
		}
		else
		{
			speed = TurnHelper::get_speed(object.get(), 1.0f, thrust_type);
		}
		if (speed > own)
		{
			speed = own;
		}
	}
	return speed;
}

// The content callback's tether events: 1 the ship came within the near
// distance, 2 within the far distance, 3 it fell behind the far distance.
void PaceKeeper::report(PilotState* state, IBehaviorManager* mgr, const Vector& pos)
{
	IObjRW* o = object.get();
	if (!o)
	{
		return;
	}

	if ((last_zone & 4) && !(last_zone & 2) && (zone & 2))
	{
		mgr->pace_event(state->info.ship->get_id(), o->get_id(), 1, pos);
	}
	else if (!(last_zone & 4) && (zone & 4))
	{
		mgr->pace_event(state->info.ship->get_id(), o->get_id(), 2, pos);
	}
	else if ((last_zone & 4) && !(zone & 4))
	{
		mgr->pace_event(state->info.ship->get_id(), o->get_id(), 3, pos);
	}
}

// Has the object hit points left.
static bool is_alive(IObjRW* obj)
{
	float hit_pts = 1.0f;
	obj->get_status(hit_pts);
	return hit_pts > 0.0f;
}

// Is 'point' no farther than 'length' from 'origin' along 'dir' and no
// farther than 'radius' from the line through 'origin' along 'dir'.
static bool in_cylinder(const Vector& point, const Vector& origin, const Vector& dir, float length, float radius)
{
	const Vector rel = point - origin;
	const float d = dot_product(dir, rel);
	return length >= d && (rel - dir * d).magnitude_squared() <= radius * radius;
}

DockBehavior::DockBehavior(int type) : Behavior(type)
{
	dock_state = 0;
	dock_flags = 0;
	disabled = false;
}

IObjRW* DockBehavior::get_target()
{
	return target.get();
}

IObjRW* DockBehavior::get_target2()
{
	return target.get();
}

// The mount offset: the "hpmount" hardpoint relative to the ship's center, in
// its frame.
bool DockBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		docked = false;
		disabled = false;
		move.init(owner, state, m);
		move.set_mode(0);
		afterburner.init(owner, state, m);
		face.init(owner, state, m);
		spline.init(owner, state, m);
		formation_offset.zero();
		directed = false;
		Vector mount;
		if (!owner->get_hardpoint("hpmount", &mount, nullptr))
		{
			mount_offset = (mount - state->info.get_center()) * state->info.get_orientation();
		}
		else
		{
			mount_offset.set(0.0f, 0.0f, 0.0f);
		}
	}
	return ok;
}

// The target (a lane ring or a dock's part is replaced by the object it
// belongs to), the port when the directive names one, and the escort.
bool DockBehavior::set_directive(const pub::AI::BaseOp* directive)
{
	copy_op(op, *static_cast<const pub::AI::DirectiveDockOp*>(directive));
	dock_state = 0;
	dock_flags = 0;
	target = state->surroundings.find(op.target);
	if (target.get())
	{
		if (IObjRW* parent = state->surroundings.get_dock_parent(target.get()))
		{
			target = parent;
		}
		dock_flags = TurnHelper::get_dock_flags(target.get());
		dock_object = state->surroundings.find(op.directionRing);
		port_fixed = op.useIndex;
		port_radius = -1.0f;
		if (port_fixed)
		{
			dock_index = port = op.index;
			get_dock_points();
		}
		else
		{
			terminal = TERMINAL_NONE;
			port = -1;
		}
		pace.init(state, state->surroundings.find(op.paceObject), op.paceNearDistance, op.paceFarDistance, op.paceSpeedRatio);
		finished = false;
		directed = true;
	}
	else
	{
		finished = true;
		directed = false;
	}
	return true;
}

bool DockBehavior::get_directive(pub::AI::DirectiveDockOp& out)
{
	copy_op(out, op);
	return directed;
}

int DockBehavior::evaluate(float)
{
	return set_status(directed ? 1 : 2);
}

// A dockable object: a jump hole, jump gate or trade lane ring, a station or
// docking ring with dock hardpoints, or a planet / moon of a base that has a
// parent to dock with.
bool DockBehavior::can_dock_with(IObjRW* obj)
{
	unsigned int type;
	obj->get_type(type);
	if (type & DOCKABLE_TYPES)
	{
		if (type & (OBJ_JUMP_HOLE | OBJ_TRADELANE_RING | OBJ_JUMP_GATE))
		{
			return true;
		}
		if (!(type & (OBJ_DOCKING_RING | OBJ_STATION)))
		{
			return false;
		}
		return obj->has_dock_hardpoints();
	}
	if (type & (OBJ_MOON | OBJ_PLANET))
	{
		unsigned int base = 0;
		obj->get_base(base);
		if (base && state->surroundings.get_dock_parent(obj))
		{
			return true;
		}
	}
	return false;
}

// Can the ship dock with its target: 1 yes, 2 no.
int DockBehavior::check(float)
{
	if (docked)
	{
		return 1;
	}

	IObjRW* t = nullptr;
	owner->get_target(t);
	if (t && can_dock_with(t))
	{
		if (is_alive(t) && t->get_velocity().magnitude_squared() < DOCK_TARGET_SPEED_SQUARED)
		{
			return 1;
		}
	}
	return 2;
}

// A lane is entered at its start (get_lane_start), a jump gate through its
// first port; a player's ship out of range gives up at once.
void DockBehavior::activate()
{
	left_lane = false;
	requested = false;
	disabled = false;
	approach = nullptr;
	Behavior::activate();
	if (!target.get())
	{
		set_dock_state(13);
		return;
	}

	dock_index = -1;
	straight_in = false;
	arrive_distance = TurnHelper::get_stop_distance(owner, TurnHelper::get_speed(owner, 1.0f, 1)) * 1.4f;
	set_avoidance(true, 3);
	if (dock_flags & OBJ_TRADELANE_RING)
	{
		const IObjInspect* start = dock_object;
		owner->get_lane_start(target.get(), start, approach_point.pos, dock_dir);
		dock_object = const_cast<IObjRW*>(static_cast<const IObjRW*>(start));
		approach_point.orient = LookMatrixYup(dock_dir);
		move.set_target_object(target.get()->get_id());
	}
	else if (dock_flags & OBJ_JUMP_GATE)
	{
		dock_index = 0;
		get_dock_points();
	}

	if (owner->is_player() &&
		!((target.get()->get_position() - owner->get_position()).magnitude_squared() < RANGE_SQUARED))
	{
		owner->request_dock_cancel(0, 0);
		set_dock_state(13);
	}
	else
	{
		set_dock_state(1);
	}
	move.set_approach(Vector(0.0f, 0.0f, 0.0f));
	move.set_turn_rate(PI);
	max_speed = MAX_DOCK_SPEED;
}

unsigned int DockBehavior::get_target_id()
{
	return target.get() ? target.get()->get_id() : 0;
}

// Gives the reserved dock port back.
void DockBehavior::release_port()
{
	terminal = TERMINAL_NONE;
	port = -1;
	port_fixed = false;
	const unsigned int id = get_target_id();
	owner->request_cancel(0, id, 0);
}

void DockBehavior::deactivate()
{
	if (dock_state)
	{
		mgr->lock_maneuvers(false);
		if (approach)
		{
			approach->deactivate();
			approach->finish();
			approach = nullptr;
		}
		if (dock_flags & OBJ_TRADELANE_RING)
		{
			move.set_cruise(2);
			if (docked && !left_lane)
			{
				// As shipped, the owner is taken to be a ship.
				CShip::cast(const_cast<CObject*>(owner->cobject()))->request_exit_tradelane();
			}
			if (requested)
			{
				const unsigned int id = get_target_id();
				owner->request_cancel(2, id, 0);
			}
		}
		else
		{
			move.set_cruise(state->info.is_player() && dock_state == 1 ? 2 : 0);
			if (!finished)
			{
				release_port();
			}
		}
		requested = false;
		docked = false;
		afterburner.stop();
		face.stop();
		move.stop();
		set_avoidance(true, 3);
		state->maneuvers.enable_avoidance(true);
		Behavior::deactivate();
		dock_state = 0;
	}
	else if (port_fixed)
	{
		release_port();
	}
}

int DockBehavior::update()
{
	if (finished)
	{
		return result = 2;
	}
	if (!owner || !target.get())
	{
		return result = 3;
	}

	if (owner->is_player() && (dock_flags & OBJ_TRADELANE_RING))
	{
		if (!is_alive(target.get()))
		{
			if (!disabled)
			{
				disabled = true;
				owner->request_dock_cancel(1, 0);
			}
		}
		else
		{
			disabled = false;
		}
	}
	if (target.get()->get_velocity().magnitude_squared() > DOCK_TARGET_SPEED_SQUARED)
	{
		face.stop();
		move.set_cruise(0);
		move.stop();
		return result = 1;
	}
	pace.update(state, target.get()->get_position());
	pace.report(state, mgr, target.get()->get_position());
	return update_docking();
}

// The goto behaviour's directive: to the target (or to the approach point of
// a lane / jump gate) at GOTO_RANGE, keeping pace with the escort.
static void direct_approach(DockBehavior& dock)
{
	pub::AI::DirectiveGotoOp go;
	go.range = GOTO_RANGE;
	go.keepMoving = true;
	go.paceObject = dock.pace.get_object_id();
	go.paceNearDistance = dock.pace.get_near_distance(false);
	go.paceFarDistance = dock.pace.get_far_distance(false);
	if (dock.dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING))
	{
		go.gotoType = 1;
		go.position = dock.approach_point.pos;
	}
	else
	{
		go.gotoType = 0;
		go.target = dock.target.get()->get_id();
	}
	dock.approach->set_directive(&go);
}

// The steps of docking (dock_state): 1 fly to the target (the goto
// behaviour), 2 to the entry point, 3 the dock request, 4 stopped (waiting
// for the answer), 6 to the approach point, 7 to the dock point, 8 the spline
// into the dock, 9 into the dock, 10 docked, 11 waiting to try again, 12
// done, 13 failed.
void DockBehavior::set_dock_state(int new_state)
{
	if (new_state != 1 && dock_state == 1)
	{
		approach->deactivate();
		approach->finish();
		approach = nullptr;
		state->thrust.engage_cruise(false);
		afterburner.stop();
	}
	max_speed = MAX_DOCK_SPEED;
	dock_state = new_state;

	switch (new_state)
	{
	case 1:
		approach = static_cast<GotoBehavior*>(mgr->behaviors[2]);
		direct_approach(*this);
		approach->activate();
		approach->wait_for_facing = false;
		break;

	case 2:
		set_avoidance(true, 3);
		if (dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING))
		{
			// The entry point: beside the corridor on the ship's side, at a
			// random height.
			const Vector rel = state->info.get_center() - approach_point.pos;
			Vector side = target.get()->get_orientation().get_i() * TurnHelper::get_radius(target.get()) * 2.0f / 3.0f;
			if (dot_product(rel, side) <= 0.0f)
			{
				side = -side;
			}
			side += target.get()->get_orientation().get_j() * random_range(-WANDER, WANDER);
			enter.pos = dock_dir * (ENTRY_DISTANCE - APPROACH_DISTANCE) + approach_point.pos + side;
			if (dock_flags & OBJ_TRADELANE_RING)
			{
				approach_distance = TurnHelper::get_radius(target.get()) * 0.5f;
			}
			else if (dock_flags & OBJ_JUMP_GATE)
			{
				approach_distance = TurnHelper::get_radius(target.get()) * (1.0f / 3.0f);
			}
		}
		move.set_mode(0);
		move.set_arrive_distance(ENTRY_DISTANCE);
		move.set_target_position(enter.pos);
		face.face_position(enter.pos);
		move.set_cruise(0);
		break;

	case 4:
		move.set_cruise(0);
		move.stop();
		face.stop();
		break;

	case 6:
		if (dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING))
		{
			face.set_tolerance(PI / 8.0f);
			face.face_position(approach_point.pos);
			move.set_target_position(approach_point.pos);
			move.set_arrive_distance(10.0f);
			move.set_cruise(2);
			max_speed = 10.0f;
		}
		else if (!(dock_flags & OBJ_JUMP_HOLE))
		{
			face.face_orientation(enter.orient);
			move.set_target_position(enter.pos);
			move.set_arrive_distance(ENTER_ARRIVE_DISTANCE);
			move.set_mode(1);
			max_speed = DOCK_SPEED;
			move.set_approach(mount_offset);
		}
		break;

	case 7:
		set_avoidance(false, 3);
		move.set_cruise(2);
		move.set_approach(mount_offset);
		if (straight_in)
		{
			face.face_position(dock_pos);
			move.set_mode(0);
			move.set_target_position(dock_pos);
			move.set_arrive_distance(DOCK_ARRIVE_DISTANCE);
		}
		else
		{
			face.face_orientation(approach_point.orient);
			move.set_target_position(approach_point.pos);
			move.set_arrive_distance(APPROACH_ARRIVE_DISTANCE);
			move.set_mode(1);
			max_speed = DOCK_SPEED;
		}
		break;

	case 8:
		start_spline();
		set_avoidance(false, 3);
		spline.set_cruise(2);
		break;

	case 9:
		set_avoidance(false, 3);
		move.set_target_position(dock_pos);
		move.set_approach(mount_offset);
		move.set_arrive_distance(static_cast<float>(port_radius * 0.6));
		if (dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING))
		{
			face.face_direction(dock_dir);
			move.set_cruise(2);
		}
		else if (dock_flags & OBJ_JUMP_HOLE)
		{
			move.set_mode(0);
			move.set_engine_kill_on_turn(false);
			move.set_turn_rate(PI / 9.0f);
			move.set_cruise(2);
			face.face_position(dock_pos);
		}
		else
		{
			mgr->lock_maneuvers(true);
			move.set_cruise(0);
			if (straight_in)
			{
				face.face_position(dock_pos);
				move.set_mode(0);
			}
			else
			{
				face.face_orientation(dock_orient);
				move.set_mode(1);
				max_speed = DOCK_SPEED;
				if (!(dock_flags & OBJ_DOCKING_RING))
				{
					state->maneuvers.enable_avoidance(false);
				}
			}
		}
		break;

	case 11:
		wait_time = 0.0f;
		break;

	case 13:
		finished = true;
		deactivate();
		directed = false;
		mgr->set_behavior_result(7, 2);
		break;

	case 12:
		finished = true;
		deactivate();
		directed = false;
		mgr->set_behavior_result(7, 0);
		break;
	}
}

// Is the ship in the approach corridor of a lane or a jump gate: in front
// of the approach point, no farther than GOTO_RANGE from it and no farther
// than approach_distance from the line through it along dock_dir.
bool DockBehavior::in_corridor()
{
	const float along = dot_product(state->info.get_center() - approach_point.pos, dock_dir);
	if (!(along < 0.0f))
	{
		return false;
	}
	// As shipped, 'along' is negative here, so the corridor test below never
	// runs.
	if (along > APPROACH_DISTANCE)
	{
		return in_cylinder(state->info.get_center(), approach_point.pos, -dock_dir, GOTO_RANGE, approach_distance);
	}
	return true;
}

// Can the dock still be reached from where the ship is.
bool DockBehavior::is_target_reachable()
{
	const float range = static_cast<float>(GOTO_RANGE * 1.05);
	switch (dock_state)
	{
	case 8:
		if (!requested && !port_fixed)
		{
			return false;
		}
		return TurnHelper::is_reachable(&state->info, target.get(), range);

	case 3:
	case 6:
		if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) && !in_corridor())
		{
			return false;
		}
		return TurnHelper::is_reachable(&state->info, target.get(), range);

	case 2:
		return TurnHelper::is_reachable(&state->info, target.get(), range);
	}
	return true;
}

// The speed limits of the ideas: max_speed, the formation's limits and the
// pace kept with the escort.
void DockBehavior::update_speed()
{
	float speed = max_speed;
	float distance = MAX_DOCK_SPEED;
	SpeedLimit limit = {};
	if (state->formation.get_speed_limit(limit))
	{
		speed = (std::min)(speed, limit.speed);
		distance = (std::min)(distance, limit.distance);
	}
	if (pace.object.get())
	{
		speed = (std::min)(speed, pace.get_speed(owner, state, 1, 1.0f));
	}
	move.set_speed_limit(speed);
	face.set_speed_limit(distance);
	spline.set_speed_limit(speed);
}

// One step of docking: the goto behaviour or the ideas fly the ship, each
// step hands over to the next (set_dock_state). 1: still docking, 0: docked
// or waiting docked, 2: done.
int DockBehavior::update_docking()
{
	int r = 1;
	update_speed();
	if (dock_state == 1)
	{
		approach->set_dt(dt);
		if (approach->update() == 2)
		{
			set_dock_state(dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING) ? 2 : 3);
		}
	}
	else if ((dock_state == 12 || is_alive(target.get())) && (!pace.object.get() || (pace.zone & 2)))
	{
		if (!is_target_reachable())
		{
			deactivate();
			activate();
		}
		else
		{
			switch (dock_state)
			{
			case 2:
			{
				if (!dock_object && !owner->is_player() && (dock_flags & OBJ_TRADELANE_RING))
				{
					set_dock_state(12);
					break;
				}
				bool ready = (dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) && in_corridor();
				if (!ready)
				{
					face.update(dt);
					ready = move.update(dt) == 1;
				}
				if (ready)
				{
					set_dock_state(dock_flags & (OBJ_JUMP_HOLE | OBJ_JUMP_GATE | OBJ_TRADELANE_RING) ? 3 : 6);
				}
				break;
			}

			case 3:
			{
				int type = 0;
				unsigned int param = 0;
				if (dock_flags & OBJ_TRADELANE_RING)
				{
					dock_pos = approach_point.pos;
					param = dock_object->get_id();
					type = 2;
				}
				if (!port_fixed)
				{
					set_dock_state(4);
					requested = true;
					owner->request_event(type, target.get()->get_id(), param, 0, this);
					break;
				}
				set_dock_state(6);
				break;
			}

			case 6:
			{
				if (!(dock_flags & OBJ_JUMP_HOLE))
				{
					const int moved = move.update(dt);
					const int faced = face.update(dt);
					if ((dock_flags & (OBJ_JUMP_GATE | OBJ_TRADELANE_RING)) && faced == 1)
					{
						set_dock_state(8);
						break;
					}
					if (moved == 1)
					{
						set_dock_state(straight_in ? 9 : 7);
					}
					break;
				}
				set_dock_state(9);
				break;
			}

			case 8:
				if (spline.update(dt) == 1)
				{
					spline.stop();
					set_dock_state(9);
					break;
				}
				if (spline.get_progress() >= PI / 16.0f)
				{
					start_spline();
				}
				break;

			case 7:
				face.update(dt);
				if (move.update(dt) == 1)
				{
					set_dock_state(9);
				}
				r = 0;
				break;

			case 10:
				r = 0;
				break;

			case 9:
			{
				r = 0;
				face.update(dt);
				const int moved = move.update(dt);
				if (dock_flags & OBJ_TRADELANE_RING)
				{
					if (moved != 1 && !TurnHelper::is_clear(dock_dir * -25.0f + dock_pos, owner, 0))
					{
						break;
					}
					move.stop();
					face.stop();
					owner->set_target(nullptr, SUBOBJ_ID_NONE, -1);
					if (!owner->go_tradelane(target.get(), dock_object, false, 0.0f))
					{
						mgr->notify_followers(owner, 0, 0.0f);
						move.set_cruise(2);
						set_dock_state(10);
						docked = true;
						requested = true;
					}
					else
					{
						set_dock_state(13);
					}
					break;
				}
				if (moved != 1)
				{
					break;
				}
				if (terminal == TERMINAL_MOOR_SMALL || terminal == TERMINAL_MOOR_MEDIUM || terminal == TERMINAL_MOOR_LARGE)
				{
					move.stop();
					face.stop();
					owner->set_target(nullptr, SUBOBJ_ID_NONE, -1);
					set_dock_state(12);
				}
				else
				{
					set_dock_state(11);
				}
				break;
			}

			case 11:
			{
				// Docked at a port the ship cannot enter: it tries again
				// after a while.
				wait_time += dt;
				const float delay = !SinglePlayer() && owner->is_player() ? 10.0f : 3.0f;
				if (delay < wait_time)
				{
					deactivate();
					activate();
				}
				break;
			}

			case 12:
			case 13:
				r = 2;
				break;
			}
		}
	}
	else
	{
		// Wait for the escort; or the target is gone.
		move.set_cruise(0);
		move.stop();
		face.stop();
		r = 1;
	}
	return result = r;
}

void DockBehavior::set_formation_offset(const Vector& offset)
{
	formation_offset = offset;
}

// The dock port's three points (get_dock_hardpoints): where the ship enters,
// the approach point and the dock. straight_in: the three lie on a line along
// their orientations.
void DockBehavior::get_dock_points()
{
	if (dock_index < -1 || !target.get())
	{
		return;
	}

	Transform dock(false), approach_hp(false), enter_hp(false);
	target.get()->get_dock_hardpoints(dock_index, &terminal, &dock, &approach_hp, &enter_hp, &port_radius);
	dock_pos = dock.translation;
	dock_orient = dock;
	approach_point.pos = approach_hp.translation;
	approach_point.orient = approach_hp;
	enter.pos = enter_hp.translation;
	enter.orient = enter_hp;
	straight_in = false;
	if (!(dock_flags & (OBJ_CAPITAL | OBJ_STATION)))
	{
		const Vector in = approach_point.pos - enter.pos;
		const Vector out = dock_pos - approach_point.pos;
		if (static_cast<float>(acos(TurnHelper::clamped_dot(normalized(in), normalized(out)))) < PI / 32.0f)
		{
			const Vector back = -(dock_orient.get_k() + approach_point.orient.get_k() + enter.orient.get_k());
			if (TurnHelper::clamped_dot(out, back) > 0.9999f)
			{
				straight_in = true;
			}
		}
	}
	if (dock_flags & OBJ_JUMP_GATE)
	{
		dock_dir = normalized(dock_pos - approach_point.pos);
	}
}

// The answers to the ship's requests: type 0 a dock port (param the port,
// result 3: keep waiting), type 2 a trade lane (result 4 granted, 1
// refused).
bool DockBehavior::response(unsigned int type, unsigned int result, unsigned int param)
{
	bool keep = false;
	if (type == 0)
	{
		if (result != 3)
		{
			dock_index = param;
			if (target.get() && param != static_cast<unsigned int>(-1))
			{
				get_dock_points();
				set_dock_state(dock_flags & (OBJ_JUMP_HOLE | OBJ_JUMP_GATE) ? 6 : 2);
			}
			else
			{
				set_dock_state(13);
				requested = false;
			}
		}
		else
		{
			keep = true;
		}
	}
	else if (type == 2)
	{
		if (result == 4)
		{
			if (param != static_cast<unsigned int>(-1))
			{
				port_radius = 16.0f;
				set_dock_state(6);
			}
			else
			{
				set_dock_state(13);
				requested = false;
			}
		}
		else if (result == 1)
		{
			set_dock_state(13);
			requested = false;
		}
	}
	return keep;
}

// Event 4 (the trade lane event): the ship left the lane it entered at the
// target ring; event 3: the ship itself is gone (destroyed, or into a jump
// gate or hole). Either ends the dock (state 12).
void DockBehavior::notify(const BehaviorEvent& event)
{
	if (event.type == 4)
	{
		const TradelaneEvent* e = static_cast<const TradelaneEvent*>(event.data);
		if (!e->enter && owner->get_id() == e->ship && target.get() && target.get()->get_id() == e->target)
		{
			left_lane = true;
			set_dock_state(12);
		}
	}
	else if (event.type == 3)
	{
		const ObjectGoneEvent* e = static_cast<const ObjectGoneEvent*>(event.data);
		if (e && e->ship == state->info.get_id())
		{
			set_dock_state(12);
		}
	}
}

// The player's input while the goto behaviour flies the ship.
void DockBehavior::update_direction(const Vector& dir)
{
	if (approach)
	{
		if (dir.magnitude_squared() == 0.0f)
		{
			direct_approach(*this);
		}
		else
		{
			approach->update_direction(dir);
		}
	}
}

void DockBehavior::update_throttle(float throttle)
{
	if (approach)
	{
		approach->update_throttle(throttle);
	}
}

void DockBehavior::update_cruise(bool cruise)
{
	if (approach)
	{
		approach->update_cruise(cruise);
	}
}

void DockBehavior::update_afterburner(bool on)
{
	if (approach)
	{
		Behavior::update_afterburner(on);
	}
}

void DockBehavior::update_slide_strafe_burst(StrafeDir dir)
{
	if (approach)
	{
		Behavior::update_slide_strafe_burst(dir);
	}
}

// The spline from the ship (its formation place) through the approach point
// into the dock (the spline idea flies it).
void DockBehavior::start_spline()
{
	Vector offset(0.0f, 0.0f, 0.0f);
	if (!state->formation.get_leader())
	{
		owner->get_formation_offset(offset);
		offset = state->info.get_orientation() * offset;
	}
	path.points[1] = state->info.get_center() + offset;
	path.points[2] = approach_point.pos + formation_offset + offset;
	const float in = (path.points[2] - path.points[1]).magnitude() * SPLINE_TANGENT_IN;
	const float out = (path.points[2] - path.points[1]).magnitude() * SPLINE_TANGENT_OUT;
	path.points[0] = -state->info.get_heading() * in + path.points[1] + offset;
	path.points[3] = dock_dir * out + path.points[2] + offset;
	path.calculate_arclength();
	spline.start(&path);
}
