#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <Common/Common.h>
#include <Common/PathfindManager.h>

#include "../FastInvSqrt.h"
#include "AiInternal.h"

/*
 * Ideas.cpp
 *
 * The parts the behaviours move the ship with: MoveIdea (fly to a target),
 * MatchThrottle2Idea (keep station with an object), FaceIdea (turn to a
 * target), SplineMoveIdea (fly along a spline), DodgeIdea, BreakAwayIdea,
 * DodgeMissileIdea, IdleIdea, AfterburnerIdea and StopIdea. Each drives the
 * pilot's ThrustManager and steers round what the path finder found in the
 * way (PathfindManager::goal).
 */

// FaceIdea::init: the time over which the angle turned at full turn speed
// is measured.
static const float TURN_TIME_LIMIT = 1000.0f;

// A cruising MoveIdea drops out of cruise within the distance it covers in
// this time at 300.
static const float CRUISE_STOP_TIME = 3.0f;

// DodgeMissileIdea: the cosine between the missile's direction and the
// ship's axis that decides the way out.
static const float EVADE_DOT_LIMIT = 0.7f;

void BaseIdea::set_target_object(unsigned int id)
{
	mgr->pathfindManager->target = id;
}

MoveIdea::MoveIdea()
{
	target = nullptr;
	position.set(0.0f, 0.0f, 0.0f);
	direction.set(0.0f, 0.0f, 0.0f);
	mode = 0;
	cruise = 0;
	target_type = 0;
	turn_rate = PI;
	arrive_distance = 200.0f;
	throttle = 1.0f;
	engine_kill_on_turn = true;
	approach.set(0.0f, 0.0f, 0.0f);
	unknown58 = false;
	max_speed = 0.0f;
	max_turn_speed = 0.0f;
}

bool MoveIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	const bool ok = BaseIdea::init(o, s, m);
	if (ok)
	{
		max_turn_speed = o->get_angular_speed_XY(0.0f, 1.0f);
		max_speed = o->get_speed(1.0f, IObject::ThrustEquipType_Normal);
		stopper.init(owner, state, mgr);
	}
	return ok;
}

// Flies towards the target (or round the obstacle the path finder found)
// and stops within arrive_distance of it: 1 arrived, 2 the engine refused
// the throttle, 0 still flying.
int MoveIdea::update(float dt)
{
	int result = 0;
	if (!owner)
	{
		return 3;
	}

	float dist_sq = 1.7014117e38f;
	const Vector& center = state->info.get_center();
	const Vector pos = state->info.get_orientation() * approach + center;
	switch (target_type)
	{
	case 1:
	{
		const float distance = TurnHelper::get_distance(&state->info, target.get());
		dist_sq = distance * distance;
		break;
	}

	case 2:
		dist_sq = (pos - position).magnitude_squared();
		break;
	}
	if (dist_sq < arrive_distance * arrive_distance)
	{
		stop();
		return 1;
	}

	const PathfindManager::Goal& avoid = mgr->pathfindManager->goal;
	Vector dest(0.0f, 0.0f, 0.0f);
	const bool avoiding = (avoid.type & 2) != 0;
	if (avoiding)
	{
		dest = avoid.point;
	}
	else
	{
		switch (target_type)
		{
		case 1:
			dest = TurnHelper::get_center(target.get());
			break;

		case 2:
			dest = position;
			break;

		case 3:
			dest = direction * 10000.0f + pos;
			break;
		}
	}

	const float stop_sq = static_cast<float>((CRUISE_STOP_TIME * 300.0) * (CRUISE_STOP_TIME * 300.0));
	if (mode == 2 && cruise != 2 && dist_sq < stop_sq)
	{
		mode = 0;
	}

	float stop_distance = 0.0f;
	switch (cruise)
	{
	case 0:
		stop_distance = TurnHelper::get_stop_distance(owner, state->info.get_speed());
		break;

	case 1:
		stop_distance = TurnHelper::get_distance_travelled(owner, -1.0f, state->info.get_speed(), 0.0f,
			mode == 1 ? 3 : 1);
		break;
	}
	stop_distance *= 0.8f;

	int m = mode;
	if (avoiding && (avoid.kind == 1 || avoid.throttle < 1.0f))
	{
		m = 0;
	}
	const float range = stop_distance + arrive_distance;
	const bool close = dist_sq < range * range;

	switch (m)
	{
	case 0:
		if (close && state->info.get_speed() > 0.1f)
		{
			switch (cruise)
			{
			case 0:
				state->thrust.set_throttle(0.0f, 0);
				state->thrust.set_engine(true);
				break;

			case 1:
				stopper.update(dt);
				break;
			}
		}
		else if (TurnHelper::get_angle(owner, dest) < turn_rate)
		{
			float t = throttle;
			if (avoid.type)
			{
				if (avoid.throttle < t)
				{
					t = avoid.throttle;
				}
			}
			else
			{
				const float a = TurnHelper::get_approach_throttle(owner, dest, max_turn_speed, max_speed);
				if (a < t)
				{
					t = a;
				}
			}
			if (!state->thrust.set_throttle(t, 0))
			{
				result = 2;
			}
		}
		else
		{
			state->thrust.set_throttle(0.0f, 0);
			state->thrust.set_engine(!engine_kill_on_turn);
		}
		break;

	case 1:
		if (close && state->info.get_speed() > 0.1)
		{
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		}
		else
		{
			state->thrust.set_nudge_vec(normalized(dest - pos) * throttle);
		}
		break;

	case 2:
		if (close && state->info.get_speed() > 0.1)
		{
			state->thrust.engage_cruise(false);
			switch (cruise)
			{
			case 0:
				state->thrust.set_throttle(0.0f, 2);
				break;

			case 1:
				stopper.update(dt);
				break;
			}
		}
		else if (TurnHelper::get_angle(owner, dest) < turn_rate)
		{
			state->thrust.set_throttle(throttle, 2);
		}
		else
		{
			state->thrust.engage_cruise(false);
		}
		break;
	}
	return result;
}

void MoveIdea::stop()
{
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	if (mode != 1 && cruise >= 0 && cruise <= 1)
	{
		state->thrust.set_throttle(0.0f, 0);
		state->thrust.set_throttle(0.0f, 2);
	}
	set_target_object(0);
	mgr->pathfindManager->goal_position = Vector(0.0f, 0.0f, 0.0f);
}

unsigned short MoveIdea::get_type()
{
	return 6;
}

void MoveIdea::set_target(IObjRW* obj)
{
	PathfindManager* pathfind = mgr->pathfindManager;
	if (obj)
	{
		target_type = 1;
		target = obj;
		set_target_object(target.get()->get_id());
		pathfind->goal_position = target.get()->get_position();
	}
	else
	{
		target_type = 0;
		target = nullptr;
		set_target_object(0);
		pathfind->goal_position = Vector(0.0f, 0.0f, 0.0f);
	}
}

void MoveIdea::set_target_position(const Vector& pos)
{
	target_type = 2;
	position = pos;
	mgr->pathfindManager->goal_position = position;
}

void MoveIdea::set_direction(const Vector& dir)
{
	target_type = 3;
	direction = dir;
	direction.normalize();
}

void MoveIdea::set_direction(const Matrix& orient)
{
	set_direction(-orient.get_k());
}

// The engine of the old mode is stopped.
void MoveIdea::set_mode(int m)
{
	if (mode != m)
	{
		if (mode == 2)
		{
			state->thrust.set_throttle(0.0f, 2);
		}
		else if (mode == 0 && m != 2)
		{
			state->thrust.set_throttle(0.0f, 0);
		}
		else if (mode == 1)
		{
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		}
	}
	mode = m;
}

void MoveIdea::set_unknown58(bool on)
{
	unknown58 = on;
}

// The throttle that gives 'speed' with the engine of the mode.
void MoveIdea::set_speed_limit(float speed)
{
	// The modes are 0 - 2; another one would leave the shipped code's
	// thrust type unset (handled in port: the main engine's).
	int type = 1;
	if (mode == 1)
	{
		type = 3;
	}
	else if (mode == 2)
	{
		type = 4;
	}
	throttle = TurnHelper::get_projected_throttle(owner, speed, type);
}

void MoveIdea::set_engine_kill_on_turn(bool on)
{
	engine_kill_on_turn = on;
}

void MoveIdea::set_approach(const Vector& offset)
{
	approach = offset;
}

void MoveIdea::set_arrive_distance(float distance)
{
	arrive_distance = distance;
}

void MoveIdea::set_turn_rate(float rate)
{
	turn_rate = rate;
}

void MoveIdea::set_throttle(float t)
{
	throttle = t;
}

void MoveIdea::set_cruise(int c)
{
	cruise = c;
}

MatchThrottle2Idea::MatchThrottle2Idea()
{
	target = nullptr;
	offset.set(0.0f, 0.0f, 0.0f);
	correction_scale = 0.0f;
	throttle_correction = 0.0f;
	keep_throttle = false;
	match_nudge = false;
	use_afterburner = false;
	catching_up = false;
	match_cruise = true;
	cruise_to_catch_up = true;
	angle = PI / 4;
	overshoot_distance = -200.0f;
	overshoot_correction = -0.5f;
	unknown48 = 0.05f;
	correction_dead_zone = 5.0f;
	catch_up_distance = 500.0f;
}

bool MatchThrottle2Idea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	const bool ok = BaseIdea::init(o, s, m);
	if (ok)
	{
		const float cruise_speed = TurnHelper::get_speed(o, 1.0f, 4);
		cruise_correction_scale = TurnHelper::get_time_to_accelerate(owner, 0.0f, cruise_speed, 0.0f, 4) + 300.0f;
		const float speed = TurnHelper::get_speed(owner, 1.0f, 1);
		engine_correction_scale = TurnHelper::get_time_to_accelerate(owner, 0.0f, speed, 0.0f, 1) + 50.0f;
	}
	return ok;
}

// The cruise engine follows the target's: on when the target cruises faster
// than 30, kept while update asks for it.
void MatchThrottle2Idea::update_cruise(float)
{
	if (!target.get() || !owner)
	{
		return;
	}
	if (match_cruise)
	{
		bool cruising = false;
		target.get()->is_cruise_active(cruising);
		const Vector v = target.get()->get_velocity();
		const bool own_cruise = state->thrust.cruise_on;
		if (cruising)
		{
			if (v.magnitude_squared() > 900.0f && !own_cruise)
			{
				state->thrust.engage_cruise(true);
			}
		}
		else if (own_cruise && !catching_up)
		{
			state->thrust.engage_cruise(true);
		}
	}
	else
	{
		state->thrust.engage_cruise(false);
	}
}

// Flies to the point at 'offset' (or 'distance' behind the target) with the
// throttle that matches the target's speed, corrected by how far the ship
// is ahead or behind; matches the target's nudge as well (match_nudge).
int MatchThrottle2Idea::update(float dt)
{
	catching_up = false;
	if (!target.get() || !owner)
	{
		return 3;
	}

	IObjRW* obj = target.get();
	const Vector rel = state->info.get_center() - obj->get_position();
	const float sq = rel.magnitude_squared();
	const float gap = fast_inv_sqrt(sq) * sq;
	bool cruising = false;
	bool charging = false;
	if (match_cruise)
	{
		target.get()->is_cruise_active(cruising, charging);
	}
	const float speed = target.get()->get_velocity().magnitude();
	const float own_speed = owner->get_velocity().magnitude();
	const float throttle = TurnHelper::get_projected_throttle(owner, speed, cruising && !charging ? 4 : 1);

	Vector to;
	if (distance > 0.0f)
	{
		const Vector p = TurnHelper::get_center(target.get());
		float range = distance;
		if (gap < range * 0.95)
		{
			to.set(0.0f, 0.0f, 0.0f);
		}
		else
		{
			range = state->info.get_radius() + TurnHelper::get_radius(target.get()) + range;
			to = normalized(state->info.get_center() - p) * range;
			to += p;
			to -= state->info.get_center();
		}
		offset = p;
	}
	else
	{
		to = offset - state->info.get_center();
	}

	const Vector heading = TurnHelper::get_heading(target.get());
	float t;
	int type;
	if (dot_product(heading, state->info.get_heading()) > 0.0f || distance > 0.0f)
	{
		const float dot = TurnHelper::clamped_dot(heading, normalized(to));
		const float closing = dot * to.magnitude();
		if (cruising)
		{
			type = 4;
			correction_scale = cruise_correction_scale;
		}
		else
		{
			type = 1;
			correction_scale = engine_correction_scale;
		}
		throttle_correction = 0.0f;
		if (fabs(closing) > correction_dead_zone)
		{
			throttle_correction = closing / correction_scale;
			if (speed > 0.01 && own_speed > speed && closing > 0.0f)
			{
				const float time = TurnHelper::get_time_to_accelerate(owner, 0.0f, own_speed, speed, type);
				correction_scale = TurnHelper::get_distance_travelled(owner, 0.0f, own_speed, time, type);
				if (closing <= correction_scale && correction_scale > 0.01)
				{
					throttle_correction = 0.0f;
				}
			}
			if (closing < overshoot_distance)
			{
				throttle_correction = overshoot_correction;
			}
		}
		t = throttle + throttle_correction;
		if (t < 0.0f)
		{
			t = 0.0f;
		}
	}
	else
	{
		t = 1.0f;
	}

	if (cruising)
	{
		type = 2;
		if (throttle > 0.8f && t < 0.8f)
		{
			t = 0.8f;
		}
	}
	else
	{
		type = 0;
	}

	if (TurnHelper::get_angle(owner, offset) > angle && TurnHelper::get_clearance(&state->info, offset) > 200.0f)
	{
		state->thrust.set_throttle(type == 2 ? t : 0.0f, type);
	}
	else
	{
		if (cruise_to_catch_up && gap > catch_up_distance)
		{
			catching_up = true;
			t = 1.2f;
			type = 2;
		}
		if (use_afterburner || state->surroundings.afterburner_active())
		{
			if (!state->info.is_player() && !type)
			{
				state->thrust.engage_afterburner(t > 2.0f);
			}
		}
		else
		{
			state->thrust.engage_afterburner(false);
		}
		state->thrust.set_throttle(t, type);
	}

	if (!(mgr->pathfindManager->goal.type & 1) && match_nudge)
	{
		Vector nudge(0.0f, 0.0f, 0.0f);
		target.get()->get_nudge_vec(nudge);
		const float n = nudge.magnitude();
		if (n > 0.1f)
		{
			const float s = target.get()->get_speed(n, IObject::ThrustEquipType_Nudge);
			const float own = owner->get_projected_throttle(s, IObject::ThrustEquipType_Nudge);
			owner->set_nudge_vec(own * normalized(nudge));
		}
		else
		{
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		}
	}
	return 0;
}

unsigned short MatchThrottle2Idea::get_type()
{
	return 6;
}

void MatchThrottle2Idea::stop()
{
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	if (!keep_throttle)
	{
		state->thrust.set_throttle(0.0f, 0);
		state->thrust.engage_cruise(false);
	}
	state->thrust.engage_afterburner(false);
	mgr->pathfindManager->goal_position = Vector(0.0f, 0.0f, 0.0f);
}

void MatchThrottle2Idea::set_target(IObjRW* obj, const Vector& o)
{
	target = obj;
	offset = o;
	distance = 0.0f;
	mgr->pathfindManager->goal_position = target.get()->get_position();
}

void MatchThrottle2Idea::set_target(IObjRW* obj, float d)
{
	target = obj;
	offset = Vector(0.0f, 0.0f, 0.0f);
	distance = d;
	mgr->pathfindManager->goal_position = target.get()->get_position();
}

void MatchThrottle2Idea::set_match_cruise(bool on)
{
	match_cruise = on;
}

void MatchThrottle2Idea::set_keep_throttle(bool on)
{
	keep_throttle = on;
}

void MatchThrottle2Idea::set_match_nudge(bool on)
{
	match_nudge = on;
}

void MatchThrottle2Idea::set_use_afterburner(bool on)
{
	use_afterburner = on;
}

void MatchThrottle2Idea::set_catch_up_distance(float v)
{
	catch_up_distance = v;
}

void MatchThrottle2Idea::set_angle(float v)
{
	angle = v;
}

// The owner is not known yet: speed_limit gets the answer for no ship (0).
FaceIdea::FaceIdea()
{
	target = nullptr;
	direction.set(0.0f, 0.0f, 0.0f);
	memset(static_cast<void*>(&orientation), 0, sizeof(orientation));
	tolerance = PI / 32;
	ease_angle = 0.61f;
	unknown9C = PI / 16;
	face_mode = 0;
	use_up = false;
	speed_limit = TurnHelper::get_projected_turn_throttle(owner, 1.0f);
	max_throttle = 1.0f;
	angle = PI;
	unknownBC = 0.98f;
}

bool FaceIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	const bool ok = BaseIdea::init(o, s, m);
	if (ok)
	{
		const float speed = TurnHelper::get_turn_speed(o, 1.0f, 0.0f);
		ease_angle = TurnHelper::get_angular_distance_travelled(owner, 0.0f, 0.0f, speed, TURN_TIME_LIMIT);
		unknown9C = PI / 16;
		has_up = false;
	}
	return ok;
}

// Turns the ship towards the orientation of the face mode (or round the
// obstacle the path finder found), levelled where the ship flies level, a
// moving target led; 1 once within 'tolerance' of it.
int FaceIdea::update(float dt)
{
	if (!owner)
	{
		return 3;
	}

	const PathfindManager::Goal& avoid = mgr->pathfindManager->goal;
	Vector throttle(0.0f, 0.0f, 0.0f);
	Matrix target_orient;
	switch (face_mode)
	{
	case 0:
		return 3;

	case 1:
	{
		if (!target.get())
		{
			return 2;
		}
		const Vector w = target.get()->get_angular_velocity();
		const Vector to = TurnHelper::get_center(target.get()) - state->info.get_center();
		if (use_up && w.magnitude_squared() < 0.01)
		{
			const Vector& up = TurnHelper::get_orientation(target.get()).get_j();
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), to, &up);
		}
		else if (state->thrust.get_level_status())
		{
			target_orient = TurnHelper::get_level_orientation(state->info.get_orientation(), to,
				mgr->get_ship_up_direction());
		}
		else
		{
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), to, nullptr);
		}
		break;
	}

	case 2:
	{
		const Vector to = position - state->info.get_center();
		if (use_up)
		{
			const Vector up = up_orientation.get_j();
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), to, &up);
		}
		else if (state->thrust.get_level_status())
		{
			target_orient = TurnHelper::get_level_orientation(state->info.get_orientation(), to,
				mgr->get_ship_up_direction());
		}
		else
		{
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), to, nullptr);
		}
		break;
	}

	case 3:
		if (state->thrust.get_level_status())
		{
			target_orient = TurnHelper::get_level_orientation(state->info.get_orientation(), direction,
				mgr->get_ship_up_direction());
		}
		else
		{
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), direction, nullptr);
		}
		break;

	case 4:
		target_orient = orientation;
		break;

	case 5:
		// The turn throttle as given (a player's in the ship's frame unless
		// the camera and the ship are levelled).
		target_orient = state->info.get_orientation();
		if (state->info.is_player() && !(mgr->get_camera_level_status() && state->thrust.get_level_status()))
		{
			throttle = TurnHelper::rotate(state->info.get_orientation(), turn_throttle.x, turn_throttle.y,
				turn_throttle.z);
		}
		else
		{
			throttle = turn_throttle;
			TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), target_orient, throttle, false);
		}
		state->thrust.set_axis_throttle(throttle);
		return 0;
	}

	if (avoid.type & 2)
	{
		const Vector to = avoid.point - state->info.get_center();
		if (state->thrust.get_level_status())
		{
			target_orient = TurnHelper::get_level_orientation(state->info.get_orientation(), to,
				mgr->get_ship_up_direction());
		}
		else
		{
			target_orient = TurnHelper::get_orientation(state->info.get_orientation(), to, nullptr);
		}
	}
	if (state->info.is_player())
	{
		mgr->level_ship_up(true);
	}
	throttle = TurnHelper::get_angular_throttle(state->info.get_orientation(), target_orient, &angle);
	if ((state->info.is_player() && mgr->get_camera_level_status() && state->thrust.get_level_status()) ||
		!state->info.is_player())
	{
		TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), target_orient, throttle, true);
	}

	if (target.get() && TurnHelper::get_current_speed(target.get()) > 1.0)
	{
		// A moving target: the angle between it and where it will be in a
		// second.
		const Vector& center = state->info.get_center();
		const Vector to = normalized(TurnHelper::get_center(target.get()) - center);
		const Vector ahead = normalized(TurnHelper::get_center(target.get()) + target.get()->get_velocity() - center);
		const float a = static_cast<float>(acos(TurnHelper::clamped_dot(to, ahead)));
		throttle = TurnHelper::get_turn_throttle(owner, throttle, target_orient, a, 0.35f, true);
	}
	else
	{
		throttle = TurnHelper::get_turn_throttle(owner, throttle, target_orient, 0.0f, ease_angle, true);
	}
	const float m = dot_product(throttle, throttle);
	if (m > max_throttle * max_throttle)
	{
		throttle *= 1.0f / static_cast<float>(sqrt(m));
		throttle = max_throttle * throttle;
	}
	if (has_up)
	{
		throttle += TurnHelper::rotate(state->info.get_orientation(), up.x, up.y, up.z);
	}
	has_up = false;
	state->thrust.set_axis_throttle(throttle);
	return angle < tolerance ? 1 : 0;
}

unsigned short FaceIdea::get_type()
{
	return 0x10;
}

void FaceIdea::stop()
{
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
}

void FaceIdea::face_object(IObjRW* obj)
{
	if (obj)
	{
		face_mode = 1;
		target = obj;
	}
	else
	{
		face_mode = 0;
		target = nullptr;
	}
}

void FaceIdea::face_position(const Vector& pos)
{
	face_mode = 2;
	position = pos;
}

void FaceIdea::face_direction(const Vector& dir)
{
	face_mode = 3;
	direction = dir;
}

void FaceIdea::face_orientation(const Matrix& orient)
{
	face_mode = 4;
	orientation = orient;
}

void FaceIdea::turn(const Vector& t)
{
	face_mode = 5;
	turn_throttle = t;
}

void FaceIdea::set_speed_limit(float speed)
{
	speed_limit = speed;
	max_throttle = TurnHelper::get_projected_turn_throttle(owner, speed);
}

void FaceIdea::set_up(const Vector& u)
{
	if (u.x == 0.0f && u.y == 0.0f && u.z == 0.0f)
	{
		has_up = false;
	}
	else
	{
		has_up = true;
		up = u;
	}
}

void FaceIdea::set_tolerance(float a)
{
	tolerance = a;
}

void FaceIdea::set_throttle(float t)
{
	max_throttle = t;
}

bool StopIdea::init(IObjRW*, PilotState*, IBehaviorManager*)
{
	return true;
}

int StopIdea::update(float)
{
	return 0;
}

unsigned short StopIdea::get_type()
{
	return 2;
}

void StopIdea::stop()
{
}

void DirectionPicker::set_weights(float left, float right, float up, float down)
{
	weight[0] = left;
	weight[1] = right;
	weight[2] = up;
	weight[3] = down;
}

int DirectionPicker::pick()
{
	const float w0 = last == 1 ? 0.0f : weight[0];
	const float w1 = last == 2 ? 0.0f : weight[1];
	const float w2 = last == 3 ? 0.0f : weight[2];
	const float w3 = last == 4 ? 0.0f : weight[3];
	const float r = rand() * (w3 + w2 + w1 + w0) * (1.0f / 32768.0f);
	if (r < w0)
	{
		last = 1;
	}
	else if (r < w1 + w0)
	{
		last = 2;
	}
	else if (r < w2 + w1 + w0)
	{
		last = 3;
	}
	else
	{
		last = 4;
	}
	return last;
}

DodgeIdea::DodgeIdea()
{
	interval_time = 5.0f;
	interval_variance = 0.0f;
	cone_angle = PI / 3;
	cone_angle_variance = 0.0f;
	waggle_axis_cone_angle = 0.0f;
	roll_angle = 0.0f;
	distance = 150.0f;
	distance_factor = 0.0f;
	distance_variance = 0.2f;
	timer = 0.0f;
	has_direction = false;
	threat = nullptr;
	has_threat = false;
	orientation.zero();
	slide_direction = Vector(0.0f, 0.0f, 0.0f);
	turn_throttle = 1.0f;
	slide_throttle = 1.0f;
	use_axis = false;
	corkscrew_throttle = Vector(0.1f, 0.0f, 1.0f);
	roll_flip = false;
	unknownD9 = false;
	afterburner = false;
	speed_factor = 1.0f;
	style = 1;
	unknownC4 = 30.0f;
}

bool DodgeIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	return BaseIdea::init(o, s, m);
}

// Every interval a new dodge of the style: 0 a waggle to one side, 1 a turn
// within the cone round the dodge direction (or away from the threat), 2 a
// slide, 3 the corkscrew. Out of the user zone the ship turns back in. The
// throttle keeps the ship 'distance' ahead of a threat.
int DodgeIdea::update(float dt)
{
	if (!owner)
	{
		return 3;
	}

	const PathfindManager::Goal& avoid = mgr->pathfindManager->goal;
	timer -= dt;
	float angle = 0.0f;
	if (timer <= 0.0f)
	{
		const float r = rand() * (1.0f / 32768.0f);
		timer = interval_time - interval_variance * interval_time * r;
		distance_factor = rand() * distance_variance * (1.0f / 32768.0f) + 1.0f;
		Vector dir;
		if (!mgr->pathfindManager->get_zone_direction(dir))
		{
			const Matrix m = TurnHelper::get_orientation(state->info.get_orientation(), dir, nullptr);
			orientation = TurnHelper::get_random_orientation(m, PI / 16, 0.0f);
		}
		else
		{
			switch (style)
			{
			case 2:
			{
				const Vector random = RandomVector(1.0f);
				if (dot_product(random, slide_direction) > 0.7f)
				{
					slide_direction = -random;
				}
				else
				{
					slide_direction = random;
				}
				break;
			}

			case 1:
			{
				const float cone = (1.0f - rand() * cone_angle_variance * (1.0f / 32768.0f)) * cone_angle;
				Matrix m;
				if (has_direction)
				{
					m = TurnHelper::get_orientation(state->info.get_orientation(), dodge_direction, nullptr);
				}
				else
				{
					Vector away = -state->info.get_orientation().get_k();
					if (threat.get())
					{
						const Vector heading = TurnHelper::get_heading(threat.get());
						away = has_threat ? heading : -heading;
					}
					m = TurnHelper::get_orientation(state->info.get_orientation(), away, nullptr);
				}
				if (state->info.is_player())
				{
					Matrix level;
					if (state->thrust.get_level_status() &&
						TurnHelper::is_aligned(dodge_direction, &level, 0.999f, nullptr))
					{
						orientation = TurnHelper::get_random_orientation(level, cone, 0.0f);
					}
					else
					{
						orientation =
							TurnHelper::get_random_orientation(state->info.get_orientation(), cone, roll_angle);
					}
				}
				else
				{
					orientation = TurnHelper::get_random_orientation(m, cone, roll_angle);
				}
				break;
			}

			case 0:
			{
				const float cone = (1.0f - rand() * cone_angle_variance * (1.0f / 32768.0f)) * cone_angle;
				const float r2 = rand() * (1.0f / 32768.0f);
				const float roll = r2 * waggle_axis_cone_angle * 2.0f - waggle_axis_cone_angle;
				const Vector up(0.0f, 1.0f, 0.0f);
				const Vector ahead = has_direction ? dodge_direction : -state->info.get_orientation().get_k();
				orientation = TurnHelper::get_orientation(state->info.get_orientation(), ahead, &up);
				switch (pick())
				{
				case 1:
					orientation.y_rotate_right(cone);
					orientation.x_rotate_right(roll);
					break;

				case 2:
					orientation.y_rotate_right(-cone);
					orientation.x_rotate_right(roll);
					break;

				case 3:
					orientation.x_rotate_right(cone);
					orientation.y_rotate_right(roll);
					break;

				case 4:
					orientation.x_rotate_right(-cone);
					orientation.y_rotate_right(roll);
					break;
				}
				break;
			}

			case 3:
				if (roll_flip)
				{
					corkscrew_throttle.z = -corkscrew_throttle.z;
				}
				break;
			}
		}
	}

	if (avoid.type == 2)
	{
		orientation = TurnHelper::get_orientation(state->info.get_orientation(), avoid.point - state->info.get_center(),
			nullptr);
	}

	float t = throttle;
	if (threat.get() && !state->info.is_player())
	{
		const float d = TurnHelper::get_distance(&state->info, threat.get());
		if (has_threat)
		{
			float speed = TurnHelper::get_speed(threat.get(), 1.0f, 1);
			const float hold = distance_factor * distance;
			if (d > hold + 5.0)
			{
				speed *= speed_factor;
			}
			else if (d < hold - 5.0)
			{
				speed = TurnHelper::get_speed(owner, 1.0f, 1);
			}
			if (speed < 50.0)
			{
				speed = 50.0f;
			}
			t = TurnHelper::get_projected_throttle(owner, speed, 1);
		}
	}

	if (state->surroundings.afterburner_active())
	{
		afterburner = true;
		state->thrust.engage_afterburner(true);
		t = 1.0f;
	}
	else
	{
		if (afterburner)
		{
			state->thrust.engage_afterburner(false);
		}
		afterburner = false;
	}
	state->thrust.set_throttle(t, 0);

	switch (style)
	{
	case 2:
		if (!avoid.type)
		{
			if (fabs(dot_product(state->info.get_orientation().get_k(), slide_direction)) < 0.9999f)
			{
				const Vector side = cross_product(slide_direction, state->info.get_orientation().get_k());
				state->thrust.ramp_nudge_vec(slide_throttle * normalized(side), dt);
			}
			else
			{
				state->thrust.set_nudge_vec(state->info.get_orientation().get_i());
			}
			Matrix level = TurnHelper::get_level_orientation(state->info.get_orientation(),
				-state->info.get_orientation().get_k(), Vector(0.0f, 1.0f, 0.0f));
			Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), level, &angle);
			TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), level, turn, true);
			turn = TurnHelper::get_turn_throttle(state->ship.get(), turn, level, 0.0f, PI / 8, true);
			if (state->surroundings.roll_active())
			{
				turn = TurnHelper::rotate(state->info.get_orientation(), 0.0f, 0.0f, 1.0f);
			}
			state->thrust.set_axis_throttle(turn);
		}
		break;

	case 0:
	case 1:
	{
		Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), orientation, &angle);
		turn = turn * turn_throttle;
		TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), orientation, turn, true);
		turn = TurnHelper::get_turn_throttle(state->ship.get(), turn, orientation, 0.0f, PI / 8, true);
		if (state->surroundings.roll_active())
		{
			turn = TurnHelper::rotate(state->info.get_orientation(), 0.0f, 0.0f, 1.0f);
		}
		state->thrust.set_axis_throttle(turn);
		break;
	}

	case 3:
		state->thrust.set_axis_throttle(TurnHelper::rotate(state->info.get_orientation(), corkscrew_throttle.x,
			corkscrew_throttle.y, corkscrew_throttle.z));
		break;
	}
	return 0;
}

unsigned short DodgeIdea::get_type()
{
	return 0x12;
}

void DodgeIdea::stop()
{
	timer = 0.0f;
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.engage_afterburner(false);
	distance_factor = 0.0f;
}

void DodgeIdea::set_waggle_axis_cone_angle(float a)
{
	waggle_axis_cone_angle = a;
}

void DodgeIdea::set_direction(const Vector& dir)
{
	dodge_direction = dir;
	has_direction = true;
}

void DodgeIdea::set_threat(IObjRW* obj)
{
	threat = obj;
	has_threat = true;
}

void DodgeIdea::set_turn_throttle(float t)
{
	turn_throttle = t;
}

void DodgeIdea::set_style(int s)
{
	style = s;
}

void DodgeIdea::set_slide_throttle(float t)
{
	slide_throttle = t;
}

void DodgeIdea::set_corkscrew_turn_throttle(float t)
{
	corkscrew_throttle.x = t;
}

void DodgeIdea::set_roll_throttle(float t)
{
	corkscrew_throttle.z = t;
}

void DodgeIdea::set_roll_flip(bool flip)
{
	roll_flip = flip;
}

void DodgeIdea::set_interval_time(float time)
{
	interval_time = time;
}

void DodgeIdea::set_interval_variance(float percent)
{
	interval_variance = percent;
}

void DodgeIdea::set_cone_angle(float a)
{
	cone_angle = a;
}

void DodgeIdea::set_cone_angle_variance(float percent)
{
	cone_angle_variance = percent;
}

void DodgeIdea::set_roll_angle(float a)
{
	roll_angle = a;
}

void DodgeIdea::set_distance(float d)
{
	distance = d;
}

void DodgeIdea::set_throttle(float t)
{
	throttle = t;
}

BreakAwayIdea::BreakAwayIdea()
{
	target = nullptr;
	throttle = 1.0f;
	turn_throttle = 1.0f;
	roll_throttle = 1.0f;
	interval_time = 100000.0f;
	timer = 100000.0f;
	style = 0;
	unknown44 = false;
	reverse_time = 0.0f;
	reverse_timer = 0.0f;
	reversing = false;
	afterburner_delay = 0.0f;
	afterburner_timer = 0.0f;
	is_threat = true;
	break_distance = 350.0f;
	unknown3C = true;
	attempt_reverse_time = 4.0f;
	max_reverse_time = 6.0f;
	reverse_distance = 100.0f;
}

bool BreakAwayIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	return BaseIdea::init(o, s, m);
}

// Turns back into the user zone when the ship left it; else breaks off in a
// new direction every interval by the style: 0 sideways with a roll, 1 away
// from (or along) the target, 2 backing away. 1 once out of the target's
// reach.
int BreakAwayIdea::update(float dt)
{
	if (!owner)
	{
		return 3;
	}

	Vector dir;
	if (!mgr->pathfindManager->get_zone_direction(dir))
	{
		const Matrix m = TurnHelper::get_orientation(state->info.get_orientation(), dir, nullptr);
		Matrix zone = TurnHelper::get_random_orientation(m, PI / 16, 0.0f);
		float angle = 0.0f;
		Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), zone, &angle);
		if (angle > PI / 16)
		{
			TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), zone, turn, true);
			state->thrust.set_axis_throttle(turn);
		}
		else
		{
			state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
		}
		state->thrust.set_throttle(1.0f, 0);
		return 0;
	}

	timer += dt;
	if (timer >= interval_time)
	{
		const Vector up(0.0f, 1.0f, 0.0f);
		orientation = TurnHelper::get_orientation(state->info.get_orientation(), -state->info.get_orientation().get_k(),
			&up);
		switch (pick())
		{
		case 1:
			orientation.y_rotate_right(2.0f * PI / 3.0f);
			break;

		case 2:
			orientation.y_rotate_right(-(2.0f * PI / 3.0f));
			break;

		case 3:
			orientation.x_rotate_right(2.0f * PI / 3.0f);
			break;

		case 4:
			orientation.x_rotate_right(-2.0f * PI / 3.0f);
			break;
		}
		timer = 0.0f;
	}

	switch (style)
	{
	case 0:
	{
		state->thrust.set_axis_throttle(TurnHelper::rotate(state->info.get_orientation(), 0.0f, 0.0f, roll_throttle));
		state->thrust.set_throttle(throttle, 0);
		afterburner_timer += dt;
		if (afterburner_timer >= afterburner_delay)
		{
			state->thrust.engage_afterburner(true);
		}
		if (!target.get())
		{
			return 0;
		}
		if (!TurnHelper::is_reachable(&state->info, target.get(), break_distance))
		{
			return 1;
		}
		break;
	}

	case 1:
	{
		state->thrust.set_throttle(throttle, 0);
		Vector away = -owner->get_orientation().get_k();
		if (target.get())
		{
			away = is_threat ? -target.get()->get_orientation().get_k() : target.get()->get_orientation().get_k();
		}
		if (dot_product(state->info.get_heading(), away) > 0.0f)
		{
			Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), orientation, nullptr);
			turn *= turn_throttle;
			turn = TurnHelper::get_turn_throttle(owner, turn, orientation, 0.0f, 1.0f, true);
			TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), orientation, turn, false);
			state->thrust.set_axis_throttle(turn);
			return 0;
		}
		state->thrust.set_axis_throttle(TurnHelper::rotate(state->info.get_orientation(), 0.0f, 0.0f, roll_throttle));
		afterburner_timer += dt;
		if (afterburner_timer >= afterburner_delay)
		{
			state->thrust.engage_afterburner(true);
		}
		if (!TurnHelper::is_reachable(&state->info, target.get(), break_distance))
		{
			return 1;
		}
		break;
	}

	case 2:
		if (reverse_time < attempt_reverse_time)
		{
			switch (reverse())
			{
			case 0:
				reverse_timer += dt;
				if (reverse_timer > max_reverse_time)
				{
					reverse_timer = 0.0f;
					return 1;
				}
				break;

			case 1:
				reverse_time = 0.0f;
				reverse_timer = 0.0f;
				return 1;

			case 2:
				reversing = false;
				reverse_time += dt;
				break;
			}
		}
		else
		{
			reverse_time = 0.0f;
			reverse_timer = 0.0f;
			reversing = false;
		}
		break;
	}
	return 0;
}

// Backs away from the target while the way behind is clear: 0 reversing, 1
// done (facing the target), 2 not possible.
int BreakAwayIdea::reverse()
{
	if (!target.get())
	{
		return 2;
	}
	bool clear = false;
	if (!reversing)
	{
		clear = TurnHelper::is_clear(target.get()->get_position(), owner, -0.9999f);
		if (clear)
		{
			state->thrust.set_nudge_vec(Vector(1.0f, 0.0f, 0.0f));
		}
		else
		{
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		}
	}
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
	const float d = TurnHelper::get_distance(&state->info, target.get());
	if (reversing ||
		(d < reverse_distance && TurnHelper::is_clear(target.get()->get_position(), owner, -0.707f) && !clear))
	{
		reversing = true;
		state->thrust.set_throttle(-1.0f, 0);
		if (target.get() && TurnHelper::is_facing(&state->info, target.get(), 0.0f))
		{
			reversing = false;
			return 1;
		}
		return 0;
	}
	reversing = false;
	return 2;
}

void BreakAwayIdea::set_reverse_distance(float d)
{
	reverse_distance = d;
}

void BreakAwayIdea::set_afterburner_delay(float delay)
{
	afterburner_delay = delay;
}

unsigned short BreakAwayIdea::get_type()
{
	return 0x52;
}

void BreakAwayIdea::stop()
{
	timer = 100000.0f;
	afterburner_timer = 0.0f;
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
	if (!state->info.is_player())
	{
		state->thrust.engage_afterburner(false);
	}
}

void BreakAwayIdea::set_target(IObjRW* obj)
{
	target = obj;
	is_threat = false;
}

void BreakAwayIdea::set_threat(IObjRW* obj)
{
	target = obj;
	is_threat = true;
}

void BreakAwayIdea::set_interval_time(float time)
{
	interval_time = time;
}

void BreakAwayIdea::set_turn_throttle(float t)
{
	turn_throttle = t;
}

void BreakAwayIdea::set_roll_throttle(float t)
{
	roll_throttle = t;
}

void BreakAwayIdea::set_style(int s)
{
	style = s;
}

void BreakAwayIdea::set_throttle(float t)
{
	throttle = t;
}

void BreakAwayIdea::set_attempt_reverse_time(float time)
{
	attempt_reverse_time = time;
}

DodgeMissileIdea::DodgeMissileIdea()
{
}

bool DodgeMissileIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	return BaseIdea::init(o, s, m);
}

// Turns back into the user zone when the ship left it; else by the style: 0
// full afterburner, 1 a turn across the missile's path with the afterburner,
// 2 a nudge sideways while the missile comes along the ship's axis. 1 once
// the missile is gone.
int DodgeMissileIdea::update(float)
{
	if (!owner)
	{
		return 3;
	}
	if (!missile.get())
	{
		return 1;
	}

	Vector dir;
	if (!mgr->pathfindManager->get_zone_direction(dir))
	{
		const Matrix m = TurnHelper::get_orientation(state->info.get_orientation(), dir, nullptr);
		Matrix zone = TurnHelper::get_random_orientation(m, PI / 16, 0.0f);
		float angle = 0.0f;
		Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), zone, &angle);
		if (angle > PI / 16)
		{
			TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), zone, turn, true);
			state->thrust.set_axis_throttle(turn);
		}
		else
		{
			state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
		}
		state->thrust.set_throttle(1.0f, 0);
		return 0;
	}

	switch (style)
	{
	case 0:
		state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
		state->thrust.set_throttle(1.0f, 0);
		state->thrust.engage_afterburner(true);
		break;

	case 1:
	{
		const Vector away = normalized(missile.get()->get_position() - state->info.get_center());
		Vector side;
		if (fabs(dot_product(away, state->info.get_orientation().get_k())) < EVADE_DOT_LIMIT)
		{
			side = cross_product(away, state->info.get_orientation().get_k());
		}
		else
		{
			side = cross_product(away, state->info.get_orientation().get_j());
		}
		side = normalized(side);
		const Vector up = state->info.get_orientation().get_j();
		Matrix target = TurnHelper::get_orientation(state->info.get_orientation(), side, &up);
		Vector turn = TurnHelper::get_angular_throttle(state->info.get_orientation(), target, nullptr);
		TurnHelper::add_roll(&state->info, mgr->get_ship_up_direction(), target, turn, true);
		state->thrust.set_axis_throttle(turn);
		state->thrust.set_throttle(1.0f, 0);
		state->thrust.engage_afterburner(true);
		break;
	}

	case 2:
	{
		const Vector away = normalized(missile.get()->get_position() - state->info.get_center());
		if (fabs(dot_product(away, state->info.get_orientation().get_k())) > EVADE_DOT_LIMIT)
		{
			state->thrust.set_nudge_vec(normalized(cross_product(away, state->info.get_orientation().get_j())));
		}
		break;
	}
	}
	return 0;
}

unsigned short DodgeMissileIdea::get_type()
{
	return 0x56;
}

void DodgeMissileIdea::stop()
{
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.engage_afterburner(false);
}

void DodgeMissileIdea::set_missile(IObjRW* m)
{
	missile = m;
}

void DodgeMissileIdea::set_style(int s)
{
	style = s;
}

IdleIdea::IdleIdea()
{
}

bool IdleIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	return BaseIdea::init(o, s, m);
}

// Every engine off.
int IdleIdea::update(float)
{
	if (!owner)
	{
		return 3;
	}
	state->thrust.set_throttle(0.0f, 2);
	state->thrust.set_throttle(0.0f, 0);
	state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	state->thrust.set_strafe_dir(static_cast<StrafeDir>(0));
	state->thrust.engage_afterburner(false);
	return 0;
}

unsigned short IdleIdea::get_type()
{
	return 0x12;
}

void IdleIdea::stop()
{
}

SplineMoveIdea::SplineMoveIdea() : cruise_engine(false), end_cruise(0)
{
	search_step = 10.0f;
	arrive_distance = 50.0f;
	throttle = 1.0f;
}

bool SplineMoveIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	const bool ok = BaseIdea::init(o, s, m);
	if (ok)
	{
		move.init(o, s, m);
		face.init(o, s, m);
		spline = nullptr;
		set_target_object(0);
		t = 0.0f;
	}
	return ok;
}

// Flies along the spline: the move to its end with the throttle that lets
// the ship coast round the bend ahead (the cruise engine when set), the face
// at the point a little further on; 1 once past the end with the way out
// clear.
int SplineMoveIdea::update(float dt)
{
	if (!initialized || !spline || !owner)
	{
		return 3;
	}

	SpeedLimit limit = {};
	if (state->formation.get_speed_limit(limit))
	{
		move.set_throttle(limit.throttle);
	}

	const Vector pos = state->info.get_center();
	const float t0 = spline->get_t_from_point(pos, t, search_step / length);
	t = t0;
	const Vector v = owner->get_velocity();
	const Vector dir = v.magnitude() < 1.0f ? state->info.get_heading() : normalized(v);
	const Vector look = dir * stop_distance + pos;
	const float t1 = spline->get_t_from_point(look, t0, search_step / length);

	float th = 1.0f;
	Vector next;
	if (!cruise_engine)
	{
		next = spline->calculate_spline_vector((state->info.get_radius() + 50.0f) / length + t1);
		const Vector d = next - look;
		float f;
		if (d.magnitude() < 0.9999f)
		{
			f = 1.0f;
		}
		else
		{
			f = TurnHelper::clamped_dot(normalized(d), dir);
			if (f < 0.1f)
			{
				f = 0.1f;
			}
		}
		const float speed = TurnHelper::get_coast_speed(owner, f * stop_distance);
		th = TurnHelper::get_projected_throttle(owner, speed, 1);
	}
	else
	{
		next = spline->calculate_spline_vector((state->info.get_radius() + 200.0f) / length + t1);
		move.set_mode(2);
	}
	if (th >= limit.throttle)
	{
		th = limit.throttle;
	}
	if (th > throttle)
	{
		th = throttle;
	}
	move.set_throttle(th);
	move.set_turn_rate(PI);
	move.set_target_position(spline->points[2]);
	move.mgr->pathfindManager->dock_id = 0x30038010;
	const int r = move.update(dt);
	if (t1 < 1.0)
	{
		face.face_position(next);
	}
	else
	{
		face.face_direction(spline->points[3] - spline->points[2]);
	}
	face.update(dt);
	if (r == 1 || t0 > 1.0)
	{
		const Vector d = normalized(spline->points[3] - spline->points[2]);
		const float back = -arrive_distance - 1.0f;
		if (TurnHelper::is_clear(Vector(d.x * back, d.y * back, d.z * back) + spline->points[2], owner, 0.0f))
		{
			move.set_cruise(end_cruise);
			stop();
			return 1;
		}
	}
	return 0;
}

unsigned short SplineMoveIdea::get_type()
{
	return 0x16;
}

void SplineMoveIdea::stop()
{
	set_target_object(0);
	move.stop();
	face.stop();
	state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
	t = 0.0f;
}

void SplineMoveIdea::start(ICRSplineSegment* s)
{
	move.set_arrive_distance(arrive_distance);
	spline = s;
	move.set_cruise(2);
	move.set_engine_kill_on_turn(false);
	speed = TurnHelper::get_speed(owner, 1.0f, 1);
	stop_distance = TurnHelper::get_stop_distance(owner, speed);
	length = spline->get_spline_length();
}

float SplineMoveIdea::get_progress()
{
	return face.angle;
}

void SplineMoveIdea::set_cruise(int cruise)
{
	end_cruise = cruise;
}

void SplineMoveIdea::set_cruise_engine(bool on)
{
	cruise_engine = on;
	move.set_mode(on ? 2 : 0);
}

void SplineMoveIdea::set_throttle(float th)
{
	throttle = th;
}

void SplineMoveIdea::set_speed_limit(float speed)
{
	throttle = TurnHelper::get_projected_throttle(owner, speed, 1);
}

AfterburnerIdea::AfterburnerIdea()
{
}

bool AfterburnerIdea::init(IObjRW* o, PilotState* s, IBehaviorManager* m)
{
	return BaseIdea::init(o, s, m);
}

int AfterburnerIdea::update(float)
{
	if (!owner)
	{
		return 3;
	}
	state->thrust.engage_afterburner(true);
	state->thrust.set_throttle(1.0f, 0);
	return 0;
}

unsigned short AfterburnerIdea::get_type()
{
	return 2;
}

void AfterburnerIdea::stop()
{
	state->thrust.engage_afterburner(false);
}
