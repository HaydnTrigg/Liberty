#include <Common/PathfindManager.h>

#include "AiInternal.h"

/*
 * GotoBehavior.cpp
 *
 * BEHAVIOR 2 "Goto": flies the ship to an object (goto_mode 0), a position
 * (1) or along a spline (2) with its MoveIdea / FaceIdea / SplineMoveIdea,
 * keeps pace with an escort (PaceKeeper) and engages the cruise engine for
 * far targets. A player's ship takes the player's turn / throttle / cruise
 * input instead (IBehaviorManager's update_current_behavior_*).
 */

// A target that moves faster than this (squared) is not flown to.
static const float MAX_TARGET_SPEED_SQUARED = 25.0f;

// A target farther than this at the first update is flown to in cruise.
static const float CRUISE_DISTANCE = 1750.0f;

GotoBehavior::GotoBehavior(int type) : Behavior(type)
{
	engine_engaged = true;
	turning = false;
	turn.set(0.0f, 0.0f, 0.0f);
	cruise = false;
	throttle = 0.0f;
	throttle_set = false;
	brake_reverse = false;
	unknown2F0 = 1.5f;
	goto_mode = 3;
	target_position.set(0.0f, 0.0f, 0.0f);
	target = nullptr;
	unknown369 = false;
	no_stop = false;
	cruise_engaged = false;
	force_cruise = false;
	no_cruise = false;
	arrive_distance = 200.0f;
	speed = -1.0f;
	directive_throttle = 1.0f;
	first_update = true;
	wait_for_facing = true;
}

bool GotoBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		unknown367 = true;
		move.init(owner, state, m);
		move.set_unknown58(unknown367);
		face.init(owner, state, m);
		spline.init(owner, state, m);
	}
	return ok;
}

// The move starts in the cruise mode when the ship cruises already.
void GotoBehavior::activate()
{
	Behavior::activate();
	unknown369 = false;
	const int error = owner->is_cruise_active(cruise_engaged);
	move.set_mode(cruise_engaged && !error ? 2 : 0);
	first_update = true;
	wait_for_facing = true;
	move.set_turn_rate(PI);
	throttle = directive_throttle;
	turning = false;
	brake_reverse = false;
	set_avoidance(true, 3);
	if (state->info.is_player())
	{
		update_cruise(true);
	}
}

void GotoBehavior::deactivate()
{
	face.stop();
	if (state->info.is_player() && goto_mode == 0)
	{
		move.set_cruise(2);
	}
	move.stop();
	state->thrust.set_strafe_dir(static_cast<StrafeDir>(0));
	Behavior::deactivate();
}

// 1 with a directive, else 2.
int GotoBehavior::evaluate(float)
{
	if (!directed)
	{
		return set_status(2);
	}
	return set_status(1);
}

// Can the ship fly to what it targets: 1 yes, 2 no (one of the two uses a
// trade lane, the target is launching or is guided / followed by another
// ship, or it moves).
int GotoBehavior::check(float)
{
	IObjRW* t = nullptr;
	owner->get_target(t);
	if (!t)
	{
		return 1;
	}

	bool lane = false;
	owner->is_using_tradelane(&lane);
	if (lane)
	{
		return 2;
	}
	t->is_using_tradelane(&lane);
	if (lane)
	{
		return 2;
	}

	unsigned int type = 0;
	if (!t->get_type(type) && (type & OBJ_SHIPS))
	{
		const int behavior = t->get_behavior_id();
		if (behavior == BEHAVIOR_GUIDE || behavior == BEHAVIOR_FOLLOW || behavior == BEHAVIOR_LAUNCH)
		{
			return 2;
		}
	}
	if (type & OBJ_LOOT)
	{
		return 1;
	}
	if (t->get_velocity().magnitude_squared() > MAX_TARGET_SPEED_SQUARED)
	{
		return 2;
	}
	return 1;
}

// One step: the destination of the mode (a player's ship turns by the
// player's input), the pace kept with the escort, the cruise engine (far
// targets, the formation's limits, the escort's cruise), then the ideas.
// 1: still flying, 2: arrived (the manager gets 0), 3: failed (the manager
// gets 2).
int GotoBehavior::update()
{
	if (finished)
	{
		return result = 2;
	}
	if (!owner || !directed)
	{
		return result = 3;
	}

	bool cruising = false;
	int r = 3;
	owner->is_cruise_active(cruising);
	destination = state->info.get_center();
	float t = directive_throttle;
	float distance = 0.0f;
	if (state->info.is_player())
	{
		t = cruise && !no_cruise ? 1.0f : throttle;
	}

	switch (goto_mode)
	{
	case 0:
		if (!target.get())
		{
			if (state->info.is_player())
			{
				owner->request_dock_cancel(3, 0);
			}
			cruise_engaged = false;
			finished = true;
			deactivate();
			directed = false;
			mgr->set_behavior_result(2, 2);
			return result = 3;
		}
		if (state->info.is_player() && target.get()->get_velocity().magnitude_squared() > MAX_TARGET_SPEED_SQUARED)
		{
			owner->request_dock_cancel(2, 0);
			cruise_engaged = false;
			finished = true;
			deactivate();
			directed = false;
			mgr->set_behavior_result(2, 2);
			return result = 3;
		}
		destination = TurnHelper::get_center(target.get());
		distance = TurnHelper::get_distance(&state->info, target.get());
		if (turning)
		{
			const Vector heading = -state->info.get_orientation().get_k();

			face.turn(turn);
			move.set_direction(heading);
			if (distance < arrive_distance)
			{
				cruise_engaged = false;
				finished = true;
				deactivate();
				directed = false;
				mgr->set_behavior_result(2, 0);
				return result = 2;
			}
		}
		else
		{
			move.set_target(target.get());
			face.face_object(target.get());
		}
		break;

	case 1:
		distance = TurnHelper::get_clearance(&state->info, target_position);
		if (turning)
		{
			const Vector heading = -state->info.get_orientation().get_k();
			const Vector ahead = heading * CRUISE_DISTANCE + state->info.get_center();

			if (turn.magnitude_squared() > 0.0f)
			{
				face.turn(turn);
			}
			else
			{
				face.face_position(ahead);
			}
			move.set_cruise(2);
			move.set_direction(heading);
			no_stop = true;
			if (distance < arrive_distance)
			{
				cruise_engaged = false;
				finished = true;
				deactivate();
				directed = false;
				mgr->set_behavior_result(2, 0);
				return result = 2;
			}
		}
		else
		{
			face.face_position(target_position);
			move.set_target_position(target_position);
		}
		destination = target_position;
		break;

	case 3:
		// No directive yet: fails below.
		r = 3;
		break;
	}

	pace.update(state, destination);
	pace.report(state, mgr, destination);

	if (goto_mode == 1 || goto_mode == 0)
	{
		move.set_cruise(no_stop ? 2 : 0);
		if (first_update)
		{
			far_target = distance > CRUISE_DISTANCE;
			first_update = false;
		}

		bool use_cruise = state->info.is_player() ? cruise && far_target : far_target;
		if (use_cruise && mgr->pathfindManager)
		{
			use_cruise = mgr->pathfindManager->is_clear();
		}
		if (force_cruise)
		{
			use_cruise = true;
		}
		if (no_cruise)
		{
			use_cruise = false;
		}

		SpeedLimit limit = {};
		if (state->formation.get_speed_limit(limit))
		{
			move.set_turn_rate(PI);
			if (limit.throttle < t)
			{
				t = limit.throttle;
			}
			move.set_throttle(t);
			face.set_speed_limit(limit.distance);
			if (!limit.followers_in_place)
			{
				use_cruise = false;
			}
		}
		else
		{
			face.set_throttle(1.0f);
		}

		bool pace_cruise = false;
		if (pace.object.get())
		{
			pace.object.get()->is_cruise_active(pace_cruise);
		}
		if (!force_cruise && pace.object.get() && !pace_cruise && !state->formation.is_follower(pace.get_object_id()))
		{
			use_cruise = false;
		}

		if (use_cruise != cruise_engaged)
		{
			if (use_cruise)
			{
				move.set_mode(2);
				cruise_engaged = true;
			}
			else
			{
				move.set_arrive_distance(arrive_distance);
				move.set_mode(0);
				cruise_engaged = false;
			}
		}

		if (pace.object.get())
		{
			const float speed = pace.get_speed(owner, state, cruise_engaged ? 4 : 1, directive_throttle);
			if (cruise_engaged && pace_cruise)
			{
				if (TurnHelper::get_speed(owner, t, 4) > speed)
				{
					t = TurnHelper::get_projected_throttle(owner, speed, 4);
				}
			}
			else if (TurnHelper::get_speed(owner, t, 1) > speed)
			{
				t = TurnHelper::get_projected_throttle(owner, speed, 1);
			}
		}

		const int face_result = face.update(dt);
		int move_result = 0;
		if (state->info.is_player())
		{
			if (brake_reverse)
			{
				state->thrust.set_throttle(-1.0f, 0);
			}
			else if (engine_engaged)
			{
				move.set_throttle(t);
				move_result = move.update(dt);
			}
			else
			{
				state->thrust.set_engine(false);
			}
		}
		else
		{
			move.set_throttle(t);
			move_result = move.update(dt);
		}

		switch (move_result)
		{
		case 0:
			r = 1;
			break;

		case 1:
		{
			const bool face_done = face_result == 1 || !wait_for_facing;
			if (owner->is_player() && !use_cruise && !face_done)
			{
				r = 1;
			}
			else if (pace.object.get() && !(pace.zone & 2) && !no_stop)
			{
				r = 1;
			}
			else
			{
				r = 2;
			}
			break;
		}

		case 2:
		case 3:
			r = 3;
			break;
		}
	}
	else if (goto_mode == 2)
	{
		destination = path.points[2];
		spline.set_throttle(t);
		if (pace.object.get())
		{
			const float speed = pace.get_speed(owner, state, 1, directive_throttle);
			if (TurnHelper::get_speed(owner, t, 1) > speed)
			{
				spline.set_speed_limit(speed);
			}
		}

		switch (spline.update(dt))
		{
		case 0:
			r = 1;
			break;

		case 1:
			r = pace.object.get() && !(pace.zone & 2) && !no_stop ? 1 : 2;
			break;

		default:
			r = 3;
		}
	}

	if (r == 2 || r == 3)
	{
		cruise_engaged = false;
		finished = true;
		deactivate();
		directed = false;
		mgr->set_behavior_result(2, r == 2 ? 0 : 2);
	}
	return result = r;
}

// The directive's target (0), position (1) or spline (2: its points in the
// segment's order), then its arrive distance, speed, cruise flags and the
// escort to keep pace with.
bool GotoBehavior::set_directive(const pub::AI::BaseOp* directive)
{
	const pub::AI::DirectiveGotoOp* go = static_cast<const pub::AI::DirectiveGotoOp*>(directive);

	copy_op(op, *go);
	finished = false;
	goto_mode = go->gotoType;
	switch (goto_mode)
	{
	case 0:
		target = state->surroundings.find(go->target);
		move.set_arrive_distance(arrive_distance);
		move.set_target(target.get());
		face.face_object(target.get());
		break;

	case 1:
		target_position = go->position;
		move.set_target_position(target_position);
		face.face_position(target_position);
		break;

	case 2:
		path.points[0] = go->spline.points[2];
		path.points[1] = go->spline.points[0];
		path.points[2] = go->spline.points[1];
		path.points[3] = go->spline.points[3];
		path.calculate_arclength();
		spline.start(&path);
		spline.set_cruise_engine(go->forceCruise);
		destination = path.points[2];
		break;

	default:
		directed = false;
		return false;
	}

	arrive_distance = go->range;
	move.set_arrive_distance(go->range);
	speed = go->thrust;
	if (go->thrust <= 0.00001)
	{
		directive_throttle = 1.0f;
	}
	else
	{
		directive_throttle = TurnHelper::get_projected_throttle(owner, go->thrust, 1);
	}
	unknown367 = go->unknown59;
	move.set_unknown58(unknown367);
	no_stop = go->keepMoving;
	move.set_cruise(no_stop ? 2 : 0);
	spline.set_cruise(no_stop ? 2 : 0);
	set_avoidance(!go->noAvoidance, 3);
	force_cruise = go->forceCruise;
	no_cruise = go->noCruise;

	IObjRW* escort = nullptr;
	float far_distance = 0.0f;
	float near_distance = 0.0f;
	float ratio = 0.0f;
	if (go->paceObject)
	{
		escort = state->surroundings.find(go->paceObject);
		near_distance = go->paceNearDistance;
		far_distance = go->paceFarDistance;
		ratio = go->paceSpeedRatio;
	}
	pace.init(state, escort, near_distance, far_distance, ratio);
	directed = true;
	turning = false;
	return true;
}

bool GotoBehavior::get_directive(pub::AI::DirectiveGotoOp& out)
{
	copy_op(out, op);
	return directed;
}

// The player's turning input, taken while the ship flies to a position, or
// to an object while the player turns.
void GotoBehavior::update_direction(const Vector& dir)
{
	if (goto_mode == 1 || (goto_mode == 0 && dir.magnitude_squared() > 0.0f))
	{
		turning = true;
		turn_input(mgr, dir, turn);
		turn.z = -dir.z;
	}
	else
	{
		turning = false;
	}
}

void GotoBehavior::update_throttle(float t)
{
	throttle_set = true;
	throttle = t;
	engine_engaged = true;
}

// Leaving the cruise brings the directive's throttle back.
void GotoBehavior::update_cruise(bool on)
{
	if (on)
	{
		throttle = directive_throttle;
	}
	else
	{
		if (cruise)
		{
			throttle = directive_throttle;
		}
		state->thrust.engage_cruise(false);
	}
	cruise = on;
	engine_engaged = true;
}

void GotoBehavior::update_brake_reverse(bool brake)
{
	brake_reverse = brake;
}
