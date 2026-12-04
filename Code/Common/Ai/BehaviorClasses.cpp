#include <math.h>
#include <stdlib.h>

#include <Common/CEquip.h>
#include <Common/CLoot.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IObjDB.h>
#include <Common/PathfindManager.h>
#include <Common/PhySys.h>
#include <Common/Reputation.h>
#include <Common/Universe.h>

#include "../CommonInternal.h"
#include "../FastInvSqrt.h"
#include "AiInternal.h"

/*
 * BehaviorClasses.cpp
 *
 * The AI behaviours other than Goto and Dock (GotoBehavior.cpp,
 * DockBehavior.cpp): Buzz, FreeFlight, Flee, Evade, DrasticEvade, Face,
 * Strafe, Trail, the followers (Formation, Follow), Idle, Launch, Cruise,
 * Loot, InstantTradeLane, Guide, Large Ship and Delay. Each one is a Behavior
 * that the behaviour manager evaluates, activates, updates and deactivates;
 * they fly the ship through their ideas (Ideas.cpp).
 */

BuzzBehavior::BuzzBehavior(int type) : Behavior(type)
{
	afterburner_delay = 1.5f;
	buzz_state = HEAD_TOWARD;
	head_toward_style = 0;
	pass_by_style = 0;
	pass_by_timer = 0.0f;
	head_away_timer = 0.0f;
	roll_throttle = 0.0f;
	engine_throttle = 1.0f;
	turn_throttle = 1.0f;
	unknown328 = 1.5f;
	head_toward_distance = 500.0f;
	pass_by_distance = 100.0f;
	unknown330 = 5.0f;
	pass_by_time = 3.0f;
	head_away_time = 6.0f;
}

bool BuzzBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		unknown300 = 300.0f;
		unknown304 = false;
		move.init(owner, state, m);
		move.set_cruise(2);
		move.set_turn_rate(PI);
		move.set_mode(0);
		move.set_arrive_distance(0.0f);
		face.init(owner, state, m);
		afterburner.init(owner, state, m);
		dodge.init(owner, state, m);
		break_away.init(owner, state, m);
	}
	return ok;
}

// The styles of the run, picked by the personality's weights, and its
// parameters.
void BuzzBehavior::activate()
{
	Behavior::activate();
	set_avoidance(true, 3);
	fly_along_distance = 300.0f;
	fly_along_timer = 0.0f;
	unknown304 = false;
	unknown2F4 = RandomVector(1.0f);
	fly_along_time = 5.0f;
	aligned_timer = 0.0f;
	buzz_state = HEAD_TOWARD;
	pass_by_timer = 0.0f;
	head_away_timer = 0.0f;

	const pub::AI::Personality::BuzzHeadTowardUseStruct& head = state->personality.buzz_head_toward;
	const pub::AI::Personality::BuzzPassByUseStruct& pass = state->personality.buzz_pass_by;

	// buzz_head_toward_style_weight: straight_to, slide, waggle.
	float total = head.buzz_head_toward_style_weight[1];
	total += head.buzz_head_toward_style_weight[2];
	total += head.buzz_head_toward_style_weight[0];
	float r = rand() * total * (1.0f / 32768.0f);
	if (r < head.buzz_head_toward_style_weight[1])
	{
		head_toward_style = 1;
	}
	else if (r < head.buzz_head_toward_style_weight[2] + head.buzz_head_toward_style_weight[1])
	{
		head_toward_style = 2;
	}
	else
	{
		head_toward_style = 0;
	}

	// buzz_pass_by_style_weight: straight_by, break_away, engine_kill.
	total = pass.buzz_pass_by_style_weight[0];
	total += pass.buzz_pass_by_style_weight[2];
	total += pass.buzz_pass_by_style_weight[1];
	r = rand() * total * (1.0f / 32768.0f);
	if (r < pass.buzz_pass_by_style_weight[0])
	{
		pass_by_style = 1;
	}
	else if (r < pass.buzz_pass_by_style_weight[2] + pass.buzz_pass_by_style_weight[0])
	{
		pass_by_style = 2;
	}
	else
	{
		pass_by_style = 0;
	}

	head_toward_distance = head.buzz_min_distance_to_head_toward;
	r = rand() * (1.0f / 32768.0f);
	const float spread = r * 2.0f - 1.0f;
	head_toward_distance *= spread * head.buzz_min_distance_to_head_toward_variance_percent + 1.0f;
	head_away_time = head.buzz_max_time_to_head_away;
	pass_by_distance = pass.buzz_distance_to_pass_by;
	pass_by_time = pass.buzz_pass_by_time;
	engine_throttle = head.buzz_head_toward_engine_throttle;
	turn_throttle = head.buzz_head_toward_turn_throttle;

	dodge.set_throttle(engine_throttle);
	dodge.set_cone_angle(head.buzz_dodge_cone_angle);
	dodge.set_cone_angle_variance(head.buzz_dodge_cone_angle_variance_percent);
	dodge.set_waggle_axis_cone_angle(head.buzz_dodge_waggle_axis_cone_angle);
	dodge.set_roll_angle(head.buzz_dodge_roll_angle);
	dodge.set_turn_throttle(head.buzz_dodge_turn_throttle);
	dodge.set_weights(head.buzz_dodge_direction_weight[0], head.buzz_dodge_direction_weight[1],
		head.buzz_dodge_direction_weight[2], head.buzz_dodge_direction_weight[3]);
	dodge.set_roll_throttle(head.buzz_head_toward_roll_throttle);
	dodge.set_roll_flip(head.buzz_head_toward_roll_flip_direction);
	dodge.set_slide_throttle(head.buzz_slide_throttle);
	break_away.set_weights(pass.buzz_break_direction_weight[0], pass.buzz_break_direction_weight[1],
		pass.buzz_break_direction_weight[2], pass.buzz_break_direction_weight[3]);
	roll_throttle = pass.buzz_pass_by_roll_throttle;
}

void BuzzBehavior::deactivate()
{
	face.stop();
	move.stop();
	afterburner.stop();
	dodge.stop();
	break_away.stop();
	Behavior::deactivate();
}

// A run at a fighter or freighter the ship targets, while it does not follow
// a leader; not again right after a run that took too long.
int BuzzBehavior::evaluate(float)
{
	int s = 2;
	if (head_away_timer >= head_away_time)
	{
		head_away_timer = 0.0f;
	}
	else if (!state->formation.is_following())
	{
		IObjRW* target = state->targets.get_target();
		if (target && (TurnHelper::get_dock_flags(target) & (OBJ_FIGHTER | OBJ_FREIGHTER)))
		{
			s = 1;
		}
	}
	return set_status(s);
}

// Turns to the target and flies away from it (after a pass, or when it is
// too far to head toward).
void BuzzBehavior::head_away()
{
	IObjRW* target = state->targets.get_target();
	face.set_target_object(target->get_id());
	face.set_throttle(turn_throttle);
	face.face_object(target);
	if (state->surroundings.roll_active())
	{
		face.set_up(Vector(0.0f, 0.0f, 1.0f));
	}
	face.update(dt);
	if (TurnHelper::is_facing(&state->info, target, 0.0f))
	{
		afterburner.update(dt);
		move.set_throttle(1.0f);
	}
	else
	{
		afterburner.stop();
		move.set_throttle(engine_throttle);
	}
	move.set_target_object(target->get_id());
	move.set_direction(-state->info.get_orientation().get_k());
	move.update(dt);
}

// The run: head toward the target (straight, sliding or waggling), pass it
// by, head away (break away, fly straight on or turn with the engine
// killed), then again. A target that closes in fast is flown along with.
int BuzzBehavior::update()
{
	ShipInfo target_info(owner, state->targets.get_target());
	if (!owner || !target_info.ship)
	{
		return result = 3;
	}

	const pub::AI::Personality::BuzzHeadTowardUseStruct& head = state->personality.buzz_head_toward;
	const pub::AI::Personality::FormationUseStruct& formation = state->personality.formation;
	int r = 1;
	if (buzz_state != HEAD_AWAY && TurnHelper::is_closing(&state->info, &target_info, 0.0f) &&
		TurnHelper::get_distance(&state->info, &target_info) < fly_along_distance)
	{
		// Too close: fly along with the target.
		const Matrix& orient = target_info.get_orientation();
		face.face_orientation(orient);
		face.set_tolerance(PI / 8);
		face.set_throttle(1.0f);
		if (face.update(dt) == 1)
		{
			if (aligned_timer > afterburner_delay)
			{
				afterburner.update(dt);
			}
			aligned_timer += dt;
		}
		else
		{
			aligned_timer = 0.0f;
		}
		move.set_direction(orient);
		move.set_throttle(1.0f);
		move.update(dt);
		fly_along_timer += dt;
		r = fly_along_timer > fly_along_time ? 0 : 1;
	}
	else
	{
		fly_along_timer = 0.0f;
		const Vector target_pos = target_info.get_center();

		if (buzz_state == HEAD_TOWARD)
		{
			if (!TurnHelper::is_within(&state->info, &target_info, head_toward_distance))
			{
				afterburner.stop();
				face.stop();
				move.stop();
				buzz_state = PASS_BY;
				if (formation.break_apart_formation_on_buzz_head_toward)
				{
					state->formation.break_formation(formation.break_formation_on_buzz_head_toward_time);
				}
				if (formation.regroup_formation_on_buzz_head_toward)
				{
					state->formation.regroup();
				}
			}
			else
			{
				switch (head_toward_style)
				{
				case 0:
					if (head.buzz_head_toward_roll_throttle == 0.0f)
					{
						afterburner.update(dt);
						move.set_throttle(1.0f);
						move.set_direction(-state->info.get_orientation().get_k());
						move.update(dt);
						face.face_direction(state->info.get_center() - target_pos);
						face.set_throttle(1.0f);
						if (state->surroundings.roll_active())
						{
							face.set_up(Vector(0.0f, 0.0f, 1.0f));
						}
						face.update(dt);
					}
					else
					{
						afterburner.update(dt);
						dodge.set_style(3);
						dodge.set_interval_time(head.buzz_dodge_interval_time);
						dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
						dodge.update(dt);
					}
					break;

				case 1:
					afterburner.update(dt);
					dodge.set_style(2);
					dodge.set_interval_time(head.buzz_slide_interval_time);
					dodge.set_interval_variance(head.buzz_slide_interval_time_variance_percent);
					dodge.update(dt);
					break;

				case 2:
					afterburner.update(dt);
					dodge.set_style(0);
					dodge.set_interval_time(head.buzz_dodge_interval_time);
					dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
					dodge.update(dt);
					break;
				}
				head_away_timer += dt;
				r = head_away_timer < head_away_time ? 1 : 2;
			}
		}

		if (buzz_state == PASS_BY)
		{
			if (TurnHelper::is_within(&state->info, &target_info, pass_by_distance))
			{
				face.stop();
				move.stop();
				if (state->surroundings.afterburner_active())
				{
					afterburner.update(dt);
				}
				else
				{
					afterburner.stop();
				}
				buzz_state = HEAD_AWAY;
				if (formation.break_apart_formation_on_buzz_pass_by)
				{
					state->formation.break_formation(formation.break_formation_on_buzz_pass_by_time);
				}
				if (formation.regroup_formation_on_buzz_pass_by)
				{
					state->formation.regroup();
				}
				if (state->personality.buzz_pass_by.buzz_drop_bomb_on_pass_by)
				{
					state->maneuvers.drop_mines();
				}
			}
			else if (!TurnHelper::is_within(&state->info, &target_info, head_toward_distance))
			{
				engine_throttle = 1.0f;
				turn_throttle = 1.0f;
				head_away();
				engine_throttle = head.buzz_head_toward_engine_throttle;
				turn_throttle = head.buzz_head_toward_turn_throttle;
				r = 0;
			}
			else
			{
				const float angle = TurnHelper::get_angle(state->info.get_orientation(), state->info.get_center(),
					target_info.get_center());
				switch (head_toward_style)
				{
				case 0:
					if (angle < PI / 8 && head.buzz_head_toward_roll_throttle != 0.0f)
					{
						dodge.set_style(3);
						dodge.set_interval_time(head.buzz_dodge_interval_time);
						dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
						dodge.update(dt);
					}
					else
					{
						head_away();
					}
					break;

				case 1:
					if (angle < PI / 16)
					{
						dodge.set_style(2);
						dodge.set_interval_time(head.buzz_slide_interval_time);
						dodge.set_interval_variance(head.buzz_slide_interval_time_variance_percent);
						dodge.update(dt);
					}
					else
					{
						head_away();
					}
					break;

				case 2:
					if (angle < PI / 2)
					{
						dodge.set_style(0);
						dodge.set_interval_time(head.buzz_dodge_interval_time);
						dodge.set_interval_variance(head.buzz_dodge_interval_time_variance_percent);
						dodge.set_direction(target_info.get_center() - state->info.get_center());
						dodge.update(dt);
					}
					else
					{
						head_away();
					}
					break;
				}
				r = 0;
			}
		}

		if (buzz_state == HEAD_AWAY)
		{
			pass_by_timer += dt;
			if (pass_by_timer < pass_by_time)
			{
				switch (pass_by_style)
				{
				case 0:
					break_away.set_turn_throttle(state->personality.buzz_pass_by.buzz_break_turn_throttle);
					break_away.set_style(1);
					break_away.set_target(target_info.ship);
					break_away.update(dt);
					break;

				case 1:
					face.set_target_object(0);
					face.turn(Vector(0.0f, 0.0f, roll_throttle));
					face.update(dt);
					move.set_target_object(0);
					move.set_throttle(1.0f);
					move.set_direction(-state->info.get_orientation().get_k());
					move.update(dt);
					break;

				case 2:
					state->thrust.set_engine(false);
					face.face_object(target_info.ship);
					face.set_throttle(1.0f);
					face.update(dt);
					break;
				}
				r = 0;
			}
			else
			{
				pass_by_timer = 0.0f;
				head_away_timer = 0.0f;
				buzz_state = HEAD_TOWARD;
				r = 2;
			}
		}
	}

	if (state->surroundings.evade_break_active())
	{
		r = 2;
	}
	return result = r;
}

FreeFlightBehavior::FreeFlightBehavior(int type) : GotoBehavior(type)
{
	throttle_set = true;
}

// The goto behaviour flying ahead (towards a far point) by the player's
// input, with the ship's throttle and cruise as they are.
void FreeFlightBehavior::activate()
{
	Behavior::activate();
	directed = true;
	first_update = true;
	unknown3FC = false;
	move.set_turn_rate(PI);
	arrive_distance = 0.0f;
	move.set_arrive_distance(0.0f);
	move.set_unknown58(false);
	move.set_cruise(2);
	set_avoidance(state->thrust.get_auto_avoidance(), 3);
	goto_mode = 1;
	turning = true;
	turn.set(0.0f, 0.0f, 0.0f);
	owner->get_throttle(throttle);
	owner->is_cruise_active(cruise);
	if (throttle < 0.0f)
	{
		throttle = 1.0f;
		brake_reverse = true;
	}
	else
	{
		brake_reverse = false;
	}
	target_position.set(1000000.0f, 1000000.0f, 1000000.0f);
}

void FreeFlightBehavior::deactivate()
{
	Behavior::deactivate();
}

bool FreeFlightBehavior::set_directive(const pub::AI::BaseOp*)
{
	finished = false;
	directed = true;
	turn.set(0.0f, 0.0f, 0.0f);
	throttle = 0.0f;
	cruise = false;
	return true;
}

void FreeFlightBehavior::update_engage_engine(bool engage)
{
	engine_engaged = engage;
	cruise = false;
}

FleeBehavior::FleeBehavior(int type) : Behavior(type)
{
	started = false;
	with_leader = false;
	destination = 0;
	reason = 4;
}

// Flee when the formation leader flees (flee_when_leader_flees_style), the
// hull and shield are below flee_when_hull_damaged_percent, the threat of
// the scene is above flee_scene_threat_style, or the ship has no weapons
// (flee_no_weapons_style). The reasons are the content callback's
// FleeReason: 0 threat, 1 leader, 2 damage, 3 no weapons.
int FleeBehavior::evaluate(float)
{
	with_leader = false;
	int s = 2;
	if (state->personality.job.flee_when_leader_flees_style)
	{
		IObjRW* leader = state->formation.get_formation_leader();
		if (leader && GetBehaviorManager(leader)->behaviorID == 4)
		{
			with_leader = true;
			started = true;
			reason = 1;
		}
	}
	if (started)
	{
		return set_status(0);
	}

	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	dock = static_cast<DockBehavior*>(mgr->behaviors[7]);
	formation = mgr->behaviors[10];

	float shield = 0.0f;
	float max_shield = 0.0f;
	bool shield_up = false;
	state->ship.get()->get_shield_status(shield, max_shield, shield_up);
	bool flee = (state->info.get_hit_points() + shield) / (state->info.get_max_hit_points() + max_shield) <
		state->personality.job.flee_when_hull_damaged_percent;
	if (flee)
	{
		reason = 2;
	}
	if (state->targets.threat > state->personality.get_toughness_ratio(state->personality.job.flee_scene_threat_style))
	{
		flee = true;
		reason = 0;
	}
	if (state->personality.job.flee_no_weapons_style && !state->maneuvers.has_weapons())
	{
		flee = true;
		reason = 3;
	}
	if (flee)
	{
		s = 0;
	}
	return set_status(s);
}

// At the start the content callback names the destination (an object or a
// position to fly to, an object to dock with; else 10000 along x); the goto
// or dock behaviour flies there, the formation behaviour when the leader
// flees. The directive they had is given back afterwards (resume).
int FleeBehavior::update()
{
	if (!started)
	{
		started = true;
		float range = 500.0f;
		int type;
		unsigned int obj;
		Vector pos;
		if (!mgr->request_flee_destination(state->info.get_id(), reason, type, pos, obj, range))
		{
			type = 3;
			const Vector& center = state->info.get_center();
			pos = Vector(center.x + 10000.0f, center.y, center.z);
			range = 500.0f;
		}
		destination = type;
		switch (type)
		{
		case 1:
		case 3:
		{
			pub::AI::DirectiveGotoOp op;
			if (type == 3)
			{
				op.gotoType = 1;
				op.position = pos;
			}
			else
			{
				op.gotoType = 0;
				op.target = obj;
			}
			op.range = range;
			resume = false;
			const IDirectiveInfo* current = mgr->get_current_directive();
			if (current && current->behavior == BEHAVIOR_GOTO && go->get_directive(saved_goto))
			{
				resume = true;
			}
			go->set_directive(&op);
			go->activate();
			break;
		}

		case 2:
		{
			pub::AI::DirectiveDockOp op;
			op.target = obj;
			resume = false;
			const IDirectiveInfo* current = mgr->get_current_directive();
			if (current && current->behavior == BEHAVIOR_DOCK && dock->get_directive(saved_dock))
			{
				resume = true;
			}
			dock->set_directive(&op);
			dock->activate();
			break;
		}

		default:
			COMMON_ERROR("FleeBehavior::perform() has uninitialized flee type from callback. Come get Joel W");
			break;
		}
	}

	if (with_leader)
	{
		formation->activate();
		formation->set_dt(dt);
		formation->update();
	}
	else
	{
		int r;
		switch (destination)
		{
		case 1:
		case 3:
			go->set_dt(dt);
			r = go->update();
			break;

		case 2:
			dock->set_dt(dt);
			r = dock->update();
			break;

		default:
			r = 2;
			break;
		}
		if (r == 2 || r == 3)
		{
			started = false;
			mgr->set_behavior_result(4, 0);
			return result = 2;
		}
	}
	return result = 1;
}

void FleeBehavior::activate()
{
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	dock = static_cast<DockBehavior*>(mgr->behaviors[7]);
	formation = mgr->behaviors[10];
	if (started)
	{
		if (with_leader)
		{
			formation->activate();
		}
		else if (destination == 1 || destination == 3)
		{
			go->activate();
		}
		else if (destination == 2)
		{
			dock->activate();
		}
	}
}

void FleeBehavior::deactivate()
{
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	dock = static_cast<DockBehavior*>(mgr->behaviors[7]);
	formation = mgr->behaviors[10];
	if (with_leader)
	{
		formation->deactivate();
		return;
	}
	switch (destination)
	{
	case 1:
	case 3:
		if (go)
		{
			go->deactivate();
			const IDirectiveInfo* current = mgr->get_current_directive();
			if (current && current->behavior == BEHAVIOR_GOTO && resume)
			{
				go->set_directive(&saved_goto);
			}
		}
		break;

	case 2:
		if (dock)
		{
			dock->deactivate();
			dock->finish();
			const IDirectiveInfo* current = mgr->get_current_directive();
			if (current && current->behavior == BEHAVIOR_DOCK && resume)
			{
				dock->set_directive(&saved_dock);
			}
		}
		break;
	}
}

void FleeBehavior::notify(const BehaviorEvent& event)
{
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	dock = static_cast<DockBehavior*>(mgr->behaviors[7]);
	formation = mgr->behaviors[10];
	if (with_leader)
	{
		if (formation)
		{
			formation->notify(event);
		}
		return;
	}
	switch (destination)
	{
	case 1:
	case 3:
		if (go)
		{
			go->notify(event);
		}
		break;

	case 2:
		if (dock)
		{
			dock->notify(event);
		}
		break;

	default:
		COMMON_ERROR("FleeBehavior::event_handler() has failed because of uninitialized values. Come get Joel W");
		break;
	}
}

EvadeBehavior::EvadeBehavior(int type) : Behavior(type)
{
	threat = nullptr;
	forced = false;
	dodge_more = false;
	mode = NONE;
	no_dodge = false;
	no_break = false;
	dodge_ahead_cos = 0.0f;
	break_time = 3.0f;
	threat_ahead_cos = 0.707f;
}

bool EvadeBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		dodge.init(owner, state, m);
		dodge.set_cone_angle(PI / 2);
		dodge.set_distance(50.0f);
		dodge.set_interval_time(6.0f);
		break_away.init(owner, state, m);
		dodge_missile.init(owner, state, m);
		face.init(owner, state, m);
		afterburner.init(owner, state, m);
		dodge_time = 10.0f;
		timer = 0.0f;
	}
	return ok;
}

// Evade a missile, the damage reaction under force_attack_formation, or a
// threat within evade_activate_range that is moving, has the ship (or one
// of its formation) in its sights and targets it.
int EvadeBehavior::evaluate(float)
{
	int s = 2;
	if (state->personality.job.force_attack_formation && state->surroundings.evade_break_active())
	{
		forced = true;
		timer = dodge_time;
		s = 0;
	}
	if (state->surroundings.is_missile_near())
	{
		return set_status(0);
	}
	if (state->formation.is_following())
	{
		return set_status(2);
	}

	threat = state->surroundings.find_threat(state->personality.evade_dodge.evade_activate_range);
	if (threat.get())
	{
		IObjRW* target = nullptr;
		threat.get()->get_target(target);
		if (target)
		{
			if (TurnHelper::get_current_speed(threat.get()) > 1.0f &&
				TurnHelper::is_clear(threat.get()->get_position(), owner, threat_ahead_cos) &&
				target->get_id() == state->info.get_id())
			{
				return set_status(1);
			}
			IObjRW* followers[16];
			const int count = owner->get_formation_followers(followers, 16);
			for (int i = 0; i < count; i++)
			{
				if (followers[i] && TurnHelper::is_clear(threat.get()->get_position(), followers[i], threat_ahead_cos) &&
					target->get_id() == followers[i]->get_id())
				{
					return set_status(1);
				}
			}
		}
	}
	return set_status(s);
}

void EvadeBehavior::frame_update()
{
	forced = false;
	if (state->personality.job.force_attack_formation)
	{
		forced = state->surroundings.evade_break_active();
	}
	if (forced)
	{
		timer = dodge_time;
	}
	if (!dodge_more)
	{
		dodge_more = state->surroundings.evade_dodge_more_active();
	}
}

// Dodge the missile, back away (the brake-reverse damage reaction), dodge
// for evade_dodge_time (harder after the dodge-more damage reaction), then
// break away for evade_break_time.
int EvadeBehavior::update()
{
	if (!state->info.is_player() &&
		(!threat.get() || !TurnHelper::is_clear(threat.get()->get_position(), owner, threat_ahead_cos)))
	{
		return result = 2;
	}

	const int old_mode = mode;
	if (state->surroundings.is_missile_near())
	{
		mode = MISSILE;
	}
	else if (state->surroundings.brake_reverse_active())
	{
		mode = FORMATION;
	}
	else if (!no_dodge && timer < dodge_time)
	{
		mode = DODGE;
	}
	else if (!no_break && break_time + dodge_time > timer)
	{
		mode = BREAK;
	}
	else
	{
		return result = 2;
	}

	if (old_mode != mode)
	{
		const pub::AI::Personality::FormationUseStruct& formation = state->personality.formation;
		if (mode == DODGE)
		{
			if (formation.break_apart_formation_on_evade_dodge)
			{
				state->formation.break_formation(formation.break_formation_on_evade_dodge_time);
			}
			if (formation.regroup_formation_on_evade_dodge)
			{
				state->formation.regroup();
			}
		}
		if (mode == BREAK)
		{
			if (formation.break_apart_formation_on_evade_break)
			{
				state->formation.break_formation(formation.break_formation_on_evade_break_time);
			}
			if (formation.regroup_formation_on_evade_break)
			{
				state->formation.regroup();
			}
		}
		deactivate();
	}

	timer += dt;
	switch (mode)
	{
	case MISSILE:
	{
		int style = -1;
		if (state->surroundings.is_missile_break_time())
		{
			style = 1;
		}
		else if (state->surroundings.is_missile_slide_time())
		{
			style = 2;
		}
		else if (state->surroundings.is_missile_afterburn_time())
		{
			style = 0;
		}
		if (style >= 0)
		{
			dodge_missile.set_missile(state->surroundings.missile.get());
			dodge_missile.set_style(style);
			dodge_missile.update(dt);
		}
		return result = 1;
	}

	case FORMATION:
		if (threat.get() && !TurnHelper::is_clear(threat.get()->get_position(), owner, 0.7f))
		{
			return result = 2;
		}
		break_away.set_style(2);
		return result = break_away.update(dt) ? 2 : 0;

	case DODGE:
		if (threat.get() && !TurnHelper::is_clear(threat.get()->get_position(), owner, dodge_ahead_cos))
		{
			state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
			state->thrust.set_throttle(1.0f, 0);
			return result = 0;
		}
		if (dodge_more)
		{
			const pub::AI::Personality::EvadeDodgeUseStruct& evade = state->personality.evade_dodge;
			dodge.set_cone_angle((std::min)(evade.evade_dodge_cone_angle * 3.0f, PI / 2));
			dodge.set_waggle_axis_cone_angle((std::min)(evade.evade_dodge_waggle_axis_cone_angle * 3.0f, PI / 2));
			const float interval = evade.evade_dodge_interval_time;
			dodge.set_interval_time(interval > 1.0f ? interval * 0.5f : interval * 2.0f);
			dodge.set_turn_throttle(1.0f);
			dodge.set_slide_throttle(1.0f);
		}
		dodge.update(dt);
		if (TurnHelper::is_reachable(&state->info, threat.get(), 50.0f))
		{
			afterburner.update(dt);
		}
		else
		{
			afterburner.stop();
		}
		return result = 0;

	case BREAK:
		return result = break_away.update(dt) ? 2 : 0;
	}
	return result = 2;
}

// The dodge and break styles and parameters from the personality.
void EvadeBehavior::activate()
{
	Behavior::activate();
	mode = NONE;
	set_avoidance(true, 3);
	timer = 0.0f;
	dodge.set_threat(threat.get());
	break_away.set_threat(threat.get());
	if (state->info.is_player())
	{
		float throttle = 1.0f;
		owner->get_throttle(throttle);
		dodge.set_throttle(throttle);
		break_away.set_throttle(throttle);
	}

	const pub::AI::Personality::EvadeDodgeUseStruct& evade = state->personality.evade_dodge;
	const pub::AI::Personality::EvadeBreakUseStruct& evade_break = state->personality.evade_break;
	dodge.set_cone_angle(evade.evade_dodge_cone_angle);
	dodge.set_cone_angle_variance(evade.evade_dodge_cone_angle_variance_percent);
	dodge.set_waggle_axis_cone_angle(evade.evade_dodge_waggle_axis_cone_angle);
	dodge.set_roll_angle(evade.evade_dodge_roll_angle);
	dodge.set_interval_time(evade.evade_dodge_interval_time);
	dodge.set_interval_variance(evade.evade_dodge_interval_time_variance_percent);
	dodge.set_distance(evade.evade_dodge_distance);
	dodge_time = evade.evade_dodge_time;
	break_time = evade_break.evade_break_time;
	dodge.set_turn_throttle(evade.evade_dodge_turn_throttle);
	dodge.set_slide_throttle(evade.evade_dodge_slide_throttle);
	dodge.set_corkscrew_turn_throttle(evade.evade_dodge_corkscrew_turn_throttle);
	dodge.set_roll_throttle(evade.evade_dodge_corkscrew_roll_throttle);
	dodge.set_roll_flip(evade.evade_dodge_corkscrew_roll_flip_direction);
	dodge.set_weights(evade.evade_dodge_direction_weight[0], evade.evade_dodge_direction_weight[1],
		evade.evade_dodge_direction_weight[2], evade.evade_dodge_direction_weight[3]);
	const int dodge_style = pick_dodge_style();
	dodge.set_style(dodge_style);
	if (dodge_style == 2)
	{
		dodge_ahead_cos = static_cast<float>(-cos(PI / 3));
	}

	// evade_break_style_weight: sideways, outrun, reverse.
	float total = evade_break.evade_break_style_weight[1];
	total += evade_break.evade_break_style_weight[0];
	total += evade_break.evade_break_style_weight[2];
	const float r = rand() * total * (1.0f / 32768.0f);
	int break_style;
	if (r < evade_break.evade_break_style_weight[2])
	{
		break_style = 2;
	}
	else if (r < evade_break.evade_break_style_weight[1] + evade_break.evade_break_style_weight[2])
	{
		break_style = 0;
	}
	else
	{
		break_style = 1;
	}
	break_away.set_style(break_style);
	break_away.set_attempt_reverse_time(evade_break.evade_break_attempt_reverse_time);
	break_away.set_reverse_distance(evade_break.evade_break_reverse_distance);
	break_away.set_turn_throttle(evade_break.evade_break_turn_throttle);
	break_away.set_roll_throttle(evade_break.evade_break_roll_throttle);
	break_away.set_interval_time(evade_break.evade_break_interval_time);
	break_away.set_weights(evade_break.evade_break_direction_weight[0], evade_break.evade_break_direction_weight[1],
		evade_break.evade_break_direction_weight[2], evade_break.evade_break_direction_weight[3]);
	float spread = evade_break.evade_break_afterburner_delay;
	spread *= evade_break.evade_break_afterburner_delay_variance_percent;
	const float jitter = rand() * spread * (1.0f / 32768.0f);
	break_away.set_afterburner_delay(evade_break.evade_break_afterburner_delay - jitter);
	if (state->info.is_player())
	{
		dodge.set_direction(-state->info.get_orientation().get_k());
	}
}

void EvadeBehavior::deactivate()
{
	dodge_more = false;
	dodge.stop();
	break_away.stop();
	dodge_missile.stop();
	afterburner.stop();
	Behavior::deactivate();
}

// The directive's threat, or the nearest one.
bool EvadeBehavior::set_directive(const pub::AI::BaseOp* op)
{
	if (op)
	{
		threat = state->surroundings.find(static_cast<const pub::AI::DirectiveEvadeOp*>(op)->target);
	}
	else
	{
		threat = state->surroundings.find_threat(state->personality.evade_dodge.evade_activate_range);
	}
	directed = true;
	return true;
}

// evade_dodge_style_weight: waggle, waggle_random, slide, corkscrew.
int EvadeBehavior::pick_dodge_style()
{
	const float* weight = state->personality.evade_dodge.evade_dodge_style_weight;
	float total = weight[0];
	total += weight[1];
	total += weight[2];
	total += weight[3];
	const float r = rand() * total * (1.0f / 32768.0f);
	float sum = weight[0];
	if (r < sum)
	{
		return 0;
	}
	sum += weight[1];
	if (r < sum)
	{
		return 1;
	}
	sum += weight[2];
	if (r < sum)
	{
		return 2;
	}
	return 3;
}

DrasticEvadeBehavior::DrasticEvadeBehavior(int type) : Behavior(type), evade_type(0)
{
	time = 4.0f;
	nudge.set(0.0f, 0.0f, 0.0f);
}

int DrasticEvadeBehavior::evaluate(float)
{
	return set_status(directed ? 0 : 2);
}

void DrasticEvadeBehavior::activate()
{
	Behavior::activate();
	timer = 0.0f;
}

void DrasticEvadeBehavior::deactivate()
{
	Behavior::deactivate();
	directed = true;
}

bool DrasticEvadeBehavior::set_directive(const pub::AI::BaseOp* op)
{
	const pub::AI::DirectiveDrasticEvadeOp* evade = static_cast<const pub::AI::DirectiveDrasticEvadeOp*>(op);
	evade_type = evade->evadeType;
	if (!evade_type)
	{
		nudge = evade->nudge;
	}
	time = evade->time;
	directed = true;
	return true;
}

// For 'time' seconds: type 0 nudges along the directive's x / y, type 1
// reverses.
int DrasticEvadeBehavior::update()
{
	switch (evade_type)
	{
	case 0:
		timer += dt;
		if (timer < time)
		{
			owner->set_nudge_vec(Vector(nudge.x, nudge.y, 0.0f));
			return result = 1;
		}
		owner->set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
		return result = 2;

	case 1:
		timer += dt;
		if (timer < time)
		{
			state->thrust.set_throttle(-1.0f, 0);
			return result = 1;
		}
		state->thrust.set_throttle(0.0f, 0);
		return result = 2;
	}
	return result = 3;
}

FaceBehavior::FaceBehavior(int type) : Behavior(type)
{
	face_type = 0;
	target = nullptr;
	engine_kill = false;
	engine_kill_timer = 0.0f;
	turn_speed = 0.0f;
	turning = false;
	kill_engine = true;
	unknown1D0 = 0.9f;
	turn.set(0.0f, 0.0f, 0.0f);
	throttle_changed = false;
	afterburner_timer = 0.0f;
}

bool FaceBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		face.init(o, s, m);
		afterburner.init(o, s, m);
		turn_speed = TurnHelper::get_turn_speed(owner, 0.0f, 1.0f);
	}
	return ok;
}

// The directive's object (1), orientation (3), position (2), or straight
// ahead (4).
bool FaceBehavior::set_directive(const pub::AI::BaseOp* op)
{
	if (op)
	{
		const pub::AI::DirectiveFaceOp* face_op = static_cast<const pub::AI::DirectiveFaceOp*>(op);
		kill_engine = face_op->engineKill;
		face_type = face_op->faceType;
		switch (face_type)
		{
		case 1:
			target = state->surroundings.find(face_op->target);
			if (!target.get())
			{
				break;
			}
			directed = true;
			return true;

		case 3:
			orientation = face_op->orientation;
			directed = true;
			return true;

		case 2:
			position = face_op->position;
			directed = true;
			return true;

		case 4:
			directed = true;
			return true;
		}
	}
	directed = false;
	return false;
}

// The engine kill: a fighter or freighter threat within
// engine_kill_max_target_distance while the ship flies faster than 50 (not
// while the engine-kill damage reaction holds).
int FaceBehavior::evaluate(float)
{
	int s = 2;
	if (directed && face_type == 1 && target.get())
	{
		return set_status(1);
	}
	unsigned int obstacle;
	if (state->formation.is_following() || mgr->pathfindManager->get_obstacle(obstacle))
	{
		return set_status(s);
	}
	target = state->surroundings.find_threat(state->personality.engine_kill.engine_kill_max_target_distance);
	if (target.get())
	{
		unsigned int type;
		target.get()->get_type(type);
		if (type & (OBJ_FIGHTER | OBJ_FREIGHTER))
		{
			if (state->info.get_velocity().magnitude_squared() > 2500.0f)
			{
				s = !state->surroundings.engine_kill_face_active();
			}
		}
	}
	return set_status(s);
}

// The player faces his target when the player's trail is available.
int FaceBehavior::check(float)
{
	if (PlayerTrailAvailable)
	{
		IObjRW* t = nullptr;
		owner->get_target(t);
		state->targets.set_target(t, SUBOBJ_ID_NONE);
		return 1;
	}
	return 2;
}

// The AI's engine kill: turn with the afterburner while the threat is behind
// (engine_kill_use_afterburner), search for it engine_kill_search_time,
// then face it engine_kill_face_time. The ship turns as the face type says
// (a player's by his input).
int FaceBehavior::update()
{
	if (throttle_changed)
	{
		throttle_changed = false;
		return result = 2;
	}

	int r = 3;
	if (!state->info.is_player())
	{
		const pub::AI::Personality::EngineKillUseStruct& kill = state->personality.engine_kill;
		if (target.get() && kill.engine_kill_use_afterburner != 0.0f &&
			afterburner_timer < kill.engine_kill_afterburner_time &&
			TurnHelper::get_angle(owner, target.get()) > PI / 2.0)
		{
			afterburner_timer += dt;
			afterburner.update(dt);
			face.turn(Vector(0.0f, 0.0f, 0.0f));
			face.update(dt);
			return result = 0;
		}
		afterburner.stop();
		if (engine_kill)
		{
			if (engine_kill_timer < kill.engine_kill_face_time)
			{
				r = 0;
				engine_kill_timer += dt;
			}
			else
			{
				engine_kill_timer = 0.0f;
				target = nullptr;
				r = 2;
			}
		}
		else if (target.get())
		{
			face_type = 1;
			if (TurnHelper::get_angle(target.get(), owner) > PI / 16.0)
			{
				if (engine_kill_timer < kill.engine_kill_search_time)
				{
					r = 0;
					engine_kill_timer += dt;
				}
				else
				{
					r = 3;
				}
			}
			else
			{
				engine_kill = true;
				engine_kill_timer = 0.0f;
				r = 1;
				if (TurnHelper::get_distance(&state->info, target.get()) > kill.engine_kill_max_target_distance)
				{
					r = 2;
				}
			}
		}
	}

	switch (face_type)
	{
	case 1:
		if (turning)
		{
			face.turn(turn);
		}
		else
		{
			face.face_object(target.get());
			if (!target.get())
			{
				return result = 3;
			}
		}
		break;

	case 3:
		face.face_orientation(orientation);
		break;

	case 4:
		face.face_direction(-state->info.get_orientation().get_k());
		break;

	case 2:
		if (turning)
		{
			if (turn.magnitude_squared() > 0.0f)
			{
				face.turn(turn);
			}
			else
			{
				face.face_direction(-state->info.get_orientation().get_k());
			}
		}
		else
		{
			const Vector to = position - state->info.get_center();
			if (state->thrust.get_level_status() || !TurnHelper::is_aligned(to, &orientation, 0.999f, nullptr))
			{
				orientation = TurnHelper::get_orientation(state->info.get_orientation(), to, nullptr);
			}
			face.face_orientation(orientation);
		}
		break;
	}
	state->thrust.set_engine(!kill_engine);
	face.update(dt);
	return result = !state->info.is_player() ? r : 1;
}

void FaceBehavior::activate()
{
	Behavior::activate();
	engine_kill = false;
	engine_kill_timer = 0.0f;
	set_avoidance(false, 3);
	state->thrust.set_engine(!kill_engine);
	turning = false;
	turn.set(0.0f, 0.0f, 0.0f);
	afterburner_timer = 0.0f;
}

void FaceBehavior::deactivate()
{
	if (!directed)
	{
		target = nullptr;
	}
	face.stop();
	afterburner.stop();
	Behavior::deactivate();
}

// The player's turning input, taken while the ship faces a position, or an
// object while the player turns.
void FaceBehavior::update_direction(const Vector& dir)
{
	if (face_type == 2 || (face_type == 1 && dir.magnitude_squared() > 0.0f))
	{
		turning = true;
		turn_input(mgr, dir, turn);
		turn.z = dir.z;
	}
	else
	{
		turning = false;
	}
}

void FaceBehavior::update_throttle(float)
{
	throttle_changed = true;
}

StrafeBehavior::StrafeBehavior(int type) : Behavior(type)
{
	unknown060 = 2;
	strafe_state = 2;
}

bool StrafeBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		face.init(o, s, m);
		move.init(o, s, m);
		afterburner.init(o, s, m);
		unknown060 = 2;
		strafe_state = 2;
		unknown064 = false;
		unknown06C = 0;
		unknown068 = 999;
	}
	return ok;
}

bool StrafeBehavior::set_directive(const pub::AI::BaseOp* op)
{
	if (op && state->surroundings.find(static_cast<const pub::AI::DirectiveStrafeOp*>(op)->target))
	{
		directed = true;
		return true;
	}
	directed = false;
	return false;
}

// Strafe a slow target that the ship can strafe, while it does not follow a
// leader.
int StrafeBehavior::evaluate(float)
{
	int s = 2;
	if (state->formation.is_following())
	{
		return set_status(s);
	}
	IObjRW* target = state->targets.get_target();
	if (target && can_strafe(target))
	{
		s = 1;
		unknown060 = 1;
	}
	return set_status(s);
}

// 0 runs to the target (its subtarget when that faces the ship), 1 runs away
// to a point off the target's side (within PI / 20 of the line through it
// when the ship is inside it).
void StrafeBehavior::set_strafe_state(int new_state, IObjRW* target)
{
	switch (new_state)
	{
	case 0:
	{
		strafe_pos = TurnHelper::get_center(target);
		Vector pos;
		if (state->info.get_subtarget() != SUBOBJ_ID_NONE &&
			state->ship.get()->get_sub_obj_center_of_mass(state->info.get_subtarget(), pos) == 0)
		{
			Vector dir = target->get_center_of_mass() - pos;
			dir.normalize();
			if (dot_product(dir, state->info.get_heading()) > 0.2)
			{
				strafe_pos = pos;
			}
		}
		move.set_cruise(2);
		move.set_arrive_distance(1.0f);
		move.set_target_position(strafe_pos);
		face.face_position(strafe_pos);
		break;
	}

	case 1:
	{
		const Vector pos = state->ship.get()->get_position();
		const Vector target_pos = target->get_position();
		const float radius = TurnHelper::get_radius(target);
		const float distance = (pos - target_pos).fast_magnitude();
		Vector dir = target_pos - pos;
		dir.normalize();
		if (distance < radius)
		{
			run_away_dir = random_sphere_constrained_2(dir, 0.0f, PI / 20);
		}
		else
		{
			run_away_dir = cross_product(dir, Vector(0.0f, 1.0f, 0.0f));
			run_away_dir.normalize();
			run_away_dir = random_sphere_constrained_2(run_away_dir, 0.0f, PI / 9);
		}
		run_away_dir.y = 0.0f;
		run_away_dir.normalize();
		strafe_pos = run_away_dir * run_away_distance + pos;
		move.set_target_position(strafe_pos);
		face.face_position(strafe_pos);
		move.set_arrive_distance(static_cast<float>(state->info.get_radius() * 5.0));
		break;
	}
	}
	strafe_state = new_state;
}

// The runs: at the target until the way ahead (a ray from the ship's nose,
// or the target itself) is nearer than the turn distance, then away until
// the ship has passed the target by the run away distance.
int StrafeBehavior::update()
{
	int r = 3;
	IObjRW* target = state->targets.get_target();
	if (target)
	{
		move.set_target_object(target->get_id());
		if (!can_strafe(target))
		{
			return result = 3;
		}

		r = 1;
		const Vector& center = state->info.get_center();
		switch (strafe_state)
		{
		case 1:
		{
			Vector dir = target->get_position() - center;
			const float sq = dir.magnitude_squared();
			const float distance = fast_inv_sqrt(sq) * sq;
			dir /= distance;
			if (dot_product(dir, -state->info.get_transform().get_k()) < 0.0)
			{
				const float limit = TurnHelper::get_radius(target) + run_away_distance;
				if (distance > limit)
				{
					set_strafe_state(0, target);
				}
			}
			break;
		}

		case 0:
		{
			move.set_throttle(TurnHelper::get_angle(owner, target) < PI / 8.0 ? attack_throttle : turn_throttle);
			const Vector nose(0.0f, 0.0f, static_cast<float>(front * 1.2));
			const Vector from = state->info.get_transform().rotate_translate(nose);
			const Vector to = from + -state->info.get_transform().get_k() * 10000.0f;
			PhySys::RayHit hit;
			float sq;
			if (PhySys::FindRayCollisions(state->manager->db->get_system()->get_id(), from, to, &hit, 1) > 0)
			{
				sq = (from - hit.position).magnitude_squared();
			}
			else
			{
				sq = (center - target->get_position()).magnitude_squared();
			}
			if (fast_inv_sqrt(sq) * sq < turn_distance)
			{
				set_strafe_state(1, target);
			}
			r = 0;
			break;
		}

		case 2:
			set_strafe_state(0, target);
			break;
		}
		move.update(dt);
		face.update(dt);
	}
	return result = r;
}

// The turn distance: the time to turn a quarter circle (in steps of 0.1 s,
// at most 10 s) plus a second, at full speed.
void StrafeBehavior::activate()
{
	Behavior::activate();
	set_avoidance(true, 3);
	float time = 0.1f;
	float angle;
	do
	{
		angle = TurnHelper::get_angular_distance_travelled(owner, 1.0f, 0.0f, 0.0f, time);
		time += 0.1f;
		if (time > 10.0)
		{
			break;
		}
	}
	while (angle <= PI / 2.0);
	turn_distance = static_cast<float>(TurnHelper::get_speed(owner, 1.0f, 1) * (time + 1.0));
	Vector lo, hi;
	state->ship.get()->get_archetype_extents(lo, hi);
	front = lo.z;
	run_away_dir = -state->info.get_orientation().get_k();
	unknown064 = false;
	run_away_distance = state->personality.strafe.strafe_run_away_distance;
	attack_throttle = state->personality.strafe.strafe_attack_throttle;
	turn_throttle = state->personality.strafe.strafe_turn_throttle;
	strafe_state = 2;
}

void StrafeBehavior::deactivate()
{
	move.set_target_object(0);
	move.stop();
	face.stop();
	afterburner.stop();
	Behavior::deactivate();
}

TrailBehavior::TrailBehavior(int type) : Behavior(type)
{
	trail_offset = 0.0f;
	trail_distance = 50.0f;
	unknown224 = (PI / 16) * (PI / 16);
	unknown228 = 400.0f;
	sights_time = 4.0f;
	turning = false;
	turn.set(0.0f, 0.0f, 0.0f);
	break_time = 2.5f;
	min_no_lock_time = 3.0f;
	unknown200 = 5.0f;
	break_roll_throttle = 0.0f;
	break_afterburner = false;
	max_turn_throttle = 1.0f;
	target_id = 0;
	lock_cos = static_cast<float>(cos(PI / 6.0));
	target = nullptr;
	was_locked = false;
	facing = false;
	unknown240 = 20.0f;
	catch_up_distance = 1500.0f;
}

bool TrailBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		has_directive = false;
		face.init(owner, state, m);
		match.init(owner, state, m);
		match.set_angle(PI);
		match.set_catch_up_distance(catch_up_distance);
		if (!owner->is_player())
		{
			match.set_use_afterburner(true);
		}
		move.init(owner, state, m);
		move.set_mode(1);
		afterburner.init(owner, state, m);
	}
	return ok;
}

// The trail parameters from the personality; a player's ship matches the
// target's cruise while it cruises itself.
void TrailBehavior::activate()
{
	Behavior::activate();
	set_avoidance(true, 3);
	IObjRW* t = state->targets.get_target();
	if (!t)
	{
		t = target.get();
	}
	locked = false;
	break_timer = 0.0f;
	lock_timer = 0.0f;
	if (state->info.is_player())
	{
		bool cruise = false;
		owner->is_cruise_active(cruise);
		match.set_match_cruise(cruise);
	}
	turning = false;
	turn.set(0.0f, 0.0f, 0.0f);
	sights_timer = 0.0f;
	if (t)
	{
		move.set_target_object(t->get_id());
		face.set_target_object(t->get_id());
		target_id = t->get_id();
	}
	else
	{
		move.set_target_object(0);
		target_id = 0;
	}
	const pub::AI::Personality::TrailUseStruct& trail = state->personality.trail;
	lock_cos = static_cast<float>(cos(trail.trail_lock_cone_angle));
	break_time = trail.trail_break_time;
	min_no_lock_time = trail.trail_min_no_lock_time;
	break_roll_throttle = trail.trail_break_roll_throttle;
	break_afterburner = trail.trail_break_afterburner;
	max_turn_throttle = trail.trail_max_turn_throttle;
	face.set_throttle(max_turn_throttle);
	was_locked = false;
	facing = false;
}

void TrailBehavior::deactivate()
{
	has_directive = false;
	target = nullptr;
	face.stop();
	match.set_keep_throttle(true);
	match.stop();
	move.stop();
	afterburner.stop();
	Behavior::deactivate();
}

// Trail a target that moves at 20 or more and is not a large ship, while
// the ship does not follow a leader and the target is not facing it; or the
// directive's target.
int TrailBehavior::evaluate(float)
{
	int s = 2;
	if (!state->formation.is_following())
	{
		IObjRW* t = state->targets.get_target();
		if (t && TurnHelper::get_current_speed(state->targets.get_target()) >= 20.0f)
		{
			unsigned int type;
			t->get_type(type);
			if (type & (OBJ_CRUISER | OBJ_TRANSPORT | OBJ_CAPITAL))
			{
				return set_status(s);
			}
			if (state->info.get_type() & OBJ_SHIPS)
			{
				s = 1;
			}
			if (TurnHelper::get_angle(t, owner) < PI / 2)
			{
				return set_status(2);
			}
		}
		if (has_directive)
		{
			s = 1;
		}
	}
	return set_status(s);
}

// A ship the player can trail: a ship other than a capital ship, not
// guiding, following or launching.
static bool can_trail(IObjRW* obj)
{
	if (!obj)
	{
		return false;
	}
	unsigned int type;
	if (obj->get_type(type))
	{
		return false;
	}
	if (!(type & OBJ_SHIPS) || (type & OBJ_CAPITAL))
	{
		return false;
	}
	const int behavior = obj->get_behavior_id();
	return behavior != BEHAVIOR_GUIDE && behavior != BEHAVIOR_FOLLOW && behavior != BEHAVIOR_LAUNCH;
}

// The player trails his target when the player's trail is available.
int TrailBehavior::check(float)
{
	if (PlayerTrailAvailable)
	{
		IObjRW* t = nullptr;
		owner->get_target(t);
		if (t)
		{
			bool in_lane = false;
			owner->is_using_tradelane(&in_lane);
			if (!in_lane && can_trail(t))
			{
				const unsigned int flags = TurnHelper::get_dock_flags(t);
				if ((flags & OBJ_SHIPS) && !(flags & DOCKABLE_TYPES))
				{
					state->targets.set_target(t, SUBOBJ_ID_NONE);
					return 1;
				}
			}
		}
	}
	return 2;
}

void TrailBehavior::frame_update()
{
	if (facing)
	{
		match.update_cruise(dt);
	}
}

// Behind the target: the match idea keeps the trail point (trail_distance
// behind it) while the ship faces it, the move idea flies there otherwise.
// The AI breaks away with a roll when it has been locked behind the target
// too long (trail_break_time, trail_min_no_lock_time) and reports the
// target in its sights after sights_time.
int TrailBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}
	if (state->surroundings.evade_break_active())
	{
		return result = 2;
	}

	IObjRW* t = nullptr;
	bool from_targets = false;
	if (has_directive && target.get())
	{
		t = target.get();
	}
	else if (state->targets.get_target())
	{
		t = state->targets.get_target();
		if (!state->info.is_player() && t && TurnHelper::get_current_speed(state->targets.get_target()) < 20.0f)
		{
			return result = 3;
		}
		from_targets = true;
	}
	if (!t)
	{
		return result = 2;
	}

	match.set_target_object(t->get_id());
	face.set_target_object(t->get_id());
	move.set_target_object(t->get_id());
	if (t->get_id() != target_id)
	{
		activate();
	}
	target_id = t->get_id();

	if (from_targets && !state->info.is_player())
	{
		const Vector dir = normalized(TurnHelper::get_center(t) - state->info.get_center());
		const float dot = TurnHelper::clamped_dot(dir, -state->info.get_orientation().get_k());
		if (was_locked && !locked && lock_timer < unknown200 + min_no_lock_time)
		{
			if (lock_timer > min_no_lock_time)
			{
				lock_timer += dt;
				was_locked = false;
				face.turn(Vector(0.0f, 0.0f, break_roll_throttle));
				face.update(dt);
				return result = 1;
			}
			lock_timer += dt;
		}
		else
		{
			lock_timer = 0.0f;
		}

		if (locked && dot < lock_cos && break_timer < break_time)
		{
			break_timer += dt;
			face.turn(Vector(0.0f, 0.0f, break_roll_throttle));
			if (break_afterburner)
			{
				afterburner.update(dt);
			}
			face.update(dt);
			move.set_mode(0);
			move.set_throttle(1.0f);
			move.set_direction(state->info.get_orientation());
			move.set_turn_rate(PI);
			move.update(dt);
			return result = 0;
		}

		afterburner.stop();
		break_timer = 0.0f;
		locked = dot > lock_cos;
		if (locked)
		{
			was_locked = true;
			const bool before = sights_timer < sights_time;
			sights_timer += dt;
			if (sights_timer > sights_time && before)
			{
				if (pub::AI::ContentCallback* callback = state->manager->contentCallback)
				{
					callback->ship_in_sights_event(t->get_id());
				}
			}
		}
		else
		{
			sights_timer = 0.0f;
		}
	}

	if (!state->info.is_player())
	{
		trail_distance = state->personality.trail.trail_distance;
	}
	trail_offset = TurnHelper::get_radius(t) + trail_distance;
	unknown220 = TurnHelper::get_radius(t) + trail_offset;
	const Matrix orient = TurnHelper::get_orientation(t);
	const Vector pos = orient * Vector(0.0f, 0.0f, trail_offset) + TurnHelper::get_center(t);
	facing = TurnHelper::is_facing(&state->info, t, 0.0f);
	if (facing)
	{
		match.set_target(t, pos);
		match.update(dt);
	}
	else
	{
		move.set_mode(0);
		move.set_throttle(1.0f);
		move.set_target(t);
		move.set_turn_rate(PI);
		move.set_arrive_distance(trail_distance);
		move.update(dt);
	}
	face.face_object(t);
	if (state->surroundings.roll_active())
	{
		face.set_up(Vector(0.0f, 0.0f, 1.0f));
	}
	face.update(dt);
	return result = 1;
}

bool TrailBehavior::set_directive(const pub::AI::BaseOp* op)
{
	if (op)
	{
		const pub::AI::DirectiveTrailOp* trail = static_cast<const pub::AI::DirectiveTrailOp*>(op);
		trail_distance = trail->distance;
		if (IObjRW* obj = state->surroundings.find(trail->target))
		{
			target = obj;
			has_directive = true;
			directed = true;
			return true;
		}
	}
	directed = false;
	return false;
}

// The player's turning input; its z sets the trail distance.
void TrailBehavior::update_direction(const Vector& dir)
{
	turning = true;
	turn_input(mgr, dir, turn);
	if (dir.z > 0.0f)
	{
		trail_distance = dir.z;
	}
}

void TrailBehavior::update_cruise(bool cruise)
{
	match.set_match_cruise(cruise);
}

BaseFollowerBehavior::BaseFollowerBehavior(int type) : Behavior(type)
{
	in_lane = false;
	left_lane = false;
	finished = false;
	keep_throttle = false;
	dock = nullptr;
	docking = false;
	go = nullptr;
	going = false;
	catch_up = false;
}

bool BaseFollowerBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		leader = nullptr;
		face.init(owner, state, m);
		match.init(owner, state, m);
		match.set_match_nudge(true);
		match.set_use_afterburner(true);
		move.init(owner, state, m);
		break_away.init(owner, state, m);
		afterburner.init(owner, state, m);
	}
	return ok;
}

void BaseFollowerBehavior::activate()
{
	Behavior::activate();
	finished = false;
	unknown288 = 0;
	in_lane = false;
	left_lane = false;
	state->thrust.set_strafe_dir(static_cast<StrafeDir>(0));
	state->thrust.engage_afterburner(false);
	set_avoidance(true, 3);
	docking = false;
	dock = static_cast<DockBehavior*>(mgr->behaviors[7]);
	going = false;
	if (state->info.is_player())
	{
		catch_up = true;
	}
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
}

void BaseFollowerBehavior::deactivate()
{
	unknown29C = 0;
	if (in_lane && owner->is_player())
	{
		if (CShip* ship = CShip::cast(const_cast<CObject*>(owner->cobject())))
		{
			ship->request_exit_tradelane();
		}
	}
	in_lane = false;
	face.stop();
	match.stop();
	move.stop();
	break_away.stop();
	afterburner.stop();
	if (docking && dock)
	{
		dock->deactivate();
	}
	if (going && go)
	{
		go->deactivate();
	}
	docking = false;
	going = false;
	go = nullptr;
	dock = nullptr;
	Behavior::deactivate();
}

void BaseFollowerBehavior::frame_update()
{
	if (!docking && !in_lane)
	{
		match.update_cruise(dt);
	}
}

// A leader the ship can follow: in multiplayer a player follows a player of
// his own group only; a ship other than a capital ship, not following or
// launching, and the ship not in its chain of leaders.
static bool can_follow(IObjRW* self, IObjRW* leader)
{
	if (!leader)
	{
		return false;
	}
	if (!SinglePlayer())
	{
		const CShip* ship = CShip::cast(const_cast<CObject*>(self->cobject()));
		const CShip* leader_ship = CShip::cast(const_cast<CObject*>(leader->cobject()));
		if (ship && leader_ship && ship->player && leader_ship->player &&
			(!ship->groupID || !leader_ship->groupID || ship->groupID != leader_ship->groupID))
		{
			return false;
		}
	}
	unsigned int type;
	if (leader->get_type(type) || !(type & OBJ_SHIPS) || (type & OBJ_CAPITAL))
	{
		return false;
	}
	const int behavior = leader->get_behavior_id();
	if (behavior == BEHAVIOR_FOLLOW || behavior == BEHAVIOR_LAUNCH)
	{
		return false;
	}
	IObjRW* next = nullptr;
	IObjRW* obj = leader;
	do
	{
		obj->get_follow_leader(next);
		if (!next)
		{
			obj->get_formation_leader(next);
		}
		if (next == obj)
		{
			break;
		}
		if (next && next->get_id() == self->get_id())
		{
			return false;
		}
		obj = next;
	}
	while (next);
	return true;
}

// Follows the formation leader: a player's ship far behind a slow leader
// catches up with the goto behaviour; into a trade lane after the leader
// (docking with its ring first when the ship is not at it); out of the
// formation (formation_exit_mode); else the derived behaviour's flight
// (fly_to_leader).
int BaseFollowerBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}
	if (finished)
	{
		return result = 0;
	}
	leader = state->formation.get_formation_leader();
	if (state->info.is_player() && !can_follow(owner, leader.get()))
	{
		return result = 3;
	}

	int dock_target;
	if (state->formation.get_leader_dock(dock_target))
	{
		match.stop();
		face.stop();
		return result = 1;
	}
	if (!leader.get())
	{
		return result = 2;
	}

	if (catch_up)
	{
		if (!TurnHelper::is_reachable(&state->info, leader.get(), 200.0f) &&
			leader.get()->get_velocity().magnitude_squared() < 100.0f)
		{
			if (!going)
			{
				pub::AI::DirectiveGotoOp op;
				op.gotoType = 0;
				op.target = leader.get()->get_id();
				op.range = 100.0f;
				go->set_directive(&op);
				go->activate();
				going = true;
			}
			go->set_dt(dt);
			const int s = go->update();
			if (s == 1 || s == 0)
			{
				return result = s;
			}
			catch_up = false;
		}
		else
		{
			catch_up = false;
		}
	}
	else if (going)
	{
		going = false;
		go->deactivate();
	}

	if (docking && dock)
	{
		dock->set_dt(dt);
		const int s = dock->update();
		if (s == 1 || s == 0)
		{
			return result = s;
		}
		docking = false;
		dock->deactivate();
	}

	FormationInfo lane;
	state->formation.get_formation_info(lane);
	if (in_lane)
	{
		if (lane.in_lane || !left_lane)
		{
			return result = 0;
		}
		left_lane = false;
		in_lane = false;
	}
	else if (IObjRW* ring = lane.in_lane ? state->surroundings.find(lane.ring) : nullptr)
	{
		float radius;
		Vector pos;
		ring->get_physical_radius(radius, pos);
		if (lane.instant || (state->info.get_center() - pos).magnitude() < radius)
		{
			IObjRW* next_ring = state->surroundings.find(lane.next_ring);
			if (!owner->go_tradelane(ring, next_ring, lane.instant, lane.position))
			{
				in_lane = true;
				return result = 0;
			}
		}
		else
		{
			pub::AI::DirectiveDockOp op;
			op.target = lane.ring;
			op.directionRing = lane.next_ring;
			dock->set_directive(&op);
			dock->set_formation_offset(get_leader_offset());
			dock->activate();
			docking = true;
		}
		return result = 1;
	}

	int request;
	if (state->formation.get_leader_gate(request))
	{
		state->formation.set_leader_gate(0);
		finished = true;
		return result = 0;
	}
	if (state->formation.is_exiting() && state->personality.job.force_attack_formation)
	{
		exit_formation(dt);
		return result = 1;
	}
	fly_to_leader();
	return result = 1;
}

// How the ship leaves the formation (formation_exit_mode):
// break_away_from_center (with the afterburner), brake_reverse, outrun.
void BaseFollowerBehavior::exit_formation(float t)
{
	const pub::AI::Personality::FormationUseStruct& formation = state->personality.formation;
	switch (formation.formation_exit_mode)
	{
	case 1:
		afterburner.update(t);
		[[fallthrough]];

	case 0:
		face.face_direction(state->info.get_center() - TurnHelper::get_center(leader.get()));
		face.set_throttle(formation.formation_exit_top_turn_break_away_throttle);
		face.update(t);
		move.set_direction(-state->info.get_orientation().get_k());
		move.update(t);
		break;

	case 2:
		state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
		state->thrust.set_throttle(-1.0f, 0);
		break;

	case 3:
		break_away.set_roll_throttle(formation.formation_exit_roll_outrun_throttle);
		break_away.set_style(0);
		break_away.update(t);
		break;
	}
}

// Event 4 (the trade lane event): the leader leaves its lane early (the
// ship leaves the lane, or the dock with it, too), or the ship itself left
// its lane.
void BaseFollowerBehavior::notify(const BehaviorEvent& event)
{
	if (docking && dock)
	{
		dock->notify(event);
	}
	if (event.type == 4)
	{
		const TradelaneEvent* lane_event = static_cast<const TradelaneEvent*>(event.data);
		IObjRW* l = state->formation.get_formation_leader();
		const unsigned int id = l ? l->get_id() : 0;
		if (!lane_event->enter && id == lane_event->ship && lane_event->exitLane)
		{
			bool lane = false;
			owner->is_using_tradelane(&lane);
			if (lane)
			{
				CShip::cast(const_cast<CObject*>(owner->cobject()))->request_exit_tradelane();
			}
			else if (docking && dock)
			{
				docking = false;
				dock->deactivate();
			}
		}
		if (state->info.get_id() == lane_event->ship && !lane_event->enter)
		{
			left_lane = true;
			if (!docking)
			{
				const unsigned int target = 0;
				owner->request_cancel(2, target, 0);
			}
		}
	}
}

void BaseFollowerBehavior::update_afterburner(bool)
{
}

void BaseFollowerBehavior::update_slide_strafe_burst(StrafeDir)
{
	state->thrust.set_strafe_dir(static_cast<StrafeDir>(0));
}

bool BaseFollowerBehavior::allow_head_tracking()
{
	return false;
}

void BaseFollowerBehavior::object_destroyed(unsigned int id)
{
	if (leader.get() && leader.get()->get_id() == id)
	{
		leader = nullptr;
	}
}

FormationBehavior::FormationBehavior(int type) : BaseFollowerBehavior(type)
{
	left_lane = false;
	in_lane = false;
	turning = false;
	distance = 200.0f;
	cruise_distance = 500.0f;
}

// While the ship has a formation leader and no follow leader.
int FormationBehavior::evaluate(float)
{
	int s = 2;
	if (finished)
	{
		s = 1;
	}
	if (!state->formation.get_follow_leader())
	{
		leader = state->formation.get_leader();
	}
	else
	{
		leader = nullptr;
	}
	if (leader.get())
	{
		s = 1;
	}
	return set_status(s);
}

// The player joins the formation of his target: a ship he can follow within
// 5000 that is not hostile to him (another player's of his own group only).
int FormationBehavior::check(float)
{
	IObjRW* t = nullptr;
	owner->get_target(t);
	const CShip* ship = CShip::cast(const_cast<CObject*>(owner->cobject()));
	const unsigned int group = ship ? ship->groupID : 0;
	if (t)
	{
		bool lane = false;
		owner->is_using_tradelane(&lane);
		if (!lane && can_follow(owner, t) && (TurnHelper::get_dock_flags(t) & OBJ_SHIPS))
		{
			const CShip* target_ship = CShip::cast(const_cast<CObject*>(t->cobject()));
			if (!ship || !target_ship || !target_ship->player || (group && target_ship->groupID == group))
			{
				const Vector d = t->get_position() - state->info.get_center();
				if (d.magnitude_squared() <= 25000000.0f)
				{
					float attitude = 0.0f;
					t->get_attitude_towards(attitude, owner);
					if (attitude > Reputation::HOSTILE_REPUTATION)
					{
						return 1;
					}
				}
			}
		}
	}
	return 2;
}

void FormationBehavior::activate()
{
	BaseFollowerBehavior::activate();
	owner->get_formation_offset(offset);
	if (state->info.is_player())
	{
		keep_throttle = true;
		match.set_keep_throttle(true);
		move.set_cruise(2);
	}
	turning = false;
}

// A player's ship leaves the formation it joined.
void FormationBehavior::deactivate()
{
	BaseFollowerBehavior::deactivate();
	if (state->info.is_player())
	{
		state->formation.leave();
		const unsigned int id = owner->get_id();
		owner->request_cancel(1, id, static_cast<unsigned int>(-1));
	}
}

bool FormationBehavior::set_directive(const pub::AI::BaseOp*)
{
	directed = true;
	return true;
}

// Flies at the formation point (the ship's offset in the leader's
// formation), looking ahead of it (by distance, cruise_distance in cruise).
void FormationBehavior::fly_to_leader()
{
	leader = state->formation.get_leader();
	if (!leader.get())
	{
		return;
	}
	const Matrix orient = TurnHelper::get_orientation(leader.get());
	const Vector center = TurnHelper::get_center(leader.get());
	owner->get_formation_offset(offset);
	Vector leader_offset(0.0f, 0.0f, 0.0f);
	leader.get()->get_formation_offset(leader_offset);
	const Vector origin = center - orient * leader_offset;
	const Vector pos = orient * offset + origin;
	const Vector leader_heading = TurnHelper::get_heading(leader.get());
	bool cruise = false;
	bool charging = false;
	owner->is_cruise_active(cruise, charging);
	const float ahead = cruise && !charging ? cruise_distance : distance;
	float look = 0.0f;
	if (dot_product(leader_heading, state->info.get_heading()) > 0.0f)
	{
		look = state->info.get_radius() + ahead;
		if (look < 0.0f)
		{
			look = 0.0f;
		}
	}
	Vector o = offset;
	o.z -= look;
	face.face_position(orient * o + origin);
	if (state->surroundings.roll_active())
	{
		face.set_up(Vector(0.0f, 0.0f, 1.0f));
	}
	if (turning)
	{
		face.turn(turn);
		move.set_direction(-state->info.get_orientation().get_k());
	}
	face.update(dt);
	match.set_target(leader.get(), pos);
	match.update(dt);
}

// The formation offset in world space (the leader's orientation).
Vector FormationBehavior::get_leader_offset()
{
	Vector o(0.0f, 0.0f, 0.0f);
	owner->get_formation_offset(o);
	return TurnHelper::get_orientation(leader.get()) * o;
}

void FormationBehavior::update_direction(const Vector& dir)
{
	if (dir.magnitude_squared() > 0.0f)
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

FollowBehavior::FollowBehavior(int type) : BaseFollowerBehavior(type)
{
	in_lane = false;
	left_lane = false;
	distance = 150.0f;
	offset.set(0.0f, 0.0f, 0.0f);
	finished = false;
	unknown2AC = 150.0f;
	lead_time = 2.0f;
	max_range = 400.0f;
	range_margin = 100.0f;
	in_range = true;
}

// With a directive: 1 while the leader is within max_range, else 0.
int FollowBehavior::evaluate(float)
{
	if (directed && leader.get())
	{
		return set_status(TurnHelper::is_reachable(&state->info, leader.get(), max_range) ? 1 : 0);
	}
	return set_status(2);
}

// The player follows his target.
int FollowBehavior::check(float)
{
	IObjRW* t = nullptr;
	owner->get_target(t);
	if (t)
	{
		bool lane = false;
		owner->is_using_tradelane(&lane);
		if (!lane && (TurnHelper::get_dock_flags(t) & OBJ_SHIPS))
		{
			return 1;
		}
	}
	return 2;
}

void FollowBehavior::activate()
{
	BaseFollowerBehavior::activate();
	if (leader.get())
	{
		leader.get()->add_follow_follower(owner);
		state->formation.set_follow_leader(leader.get());
	}
}

void FollowBehavior::deactivate()
{
	BaseFollowerBehavior::deactivate();
	if (leader.get())
	{
		leader.get()->remove_follow_follower(owner);
		state->formation.set_follow_leader(nullptr);
	}
}

// Flies at the follow point (the directive's offset from the leader, or the
// one the leader hands out; without either 'distance' behind the leader),
// looking ahead of it by the leader's speed; reports to the content callback
// when the leader comes within reach or falls out of it.
void FollowBehavior::fly_to_leader()
{
	if (!leader.get())
	{
		return;
	}
	Matrix orient = TurnHelper::get_orientation(leader.get());
	float range = distance;
	const Vector center = TurnHelper::get_center(leader.get());
	Vector pos;
	bool behind = false;
	if (offset.equal(Vector(0.0f, 0.0f, 0.0f), 0.0f))
	{
		Transform follow;
		if (leader.get()->generate_follow_offset(owner, follow))
		{
			pos = follow.translation;
			orient = follow;
			range = 50.0f;
		}
		else
		{
			pos = orient * offset + center;
			behind = true;
		}
	}
	else
	{
		pos = orient * offset + center;
	}

	if (TurnHelper::is_reachable(&state->info, leader.get(), range_margin + distance))
	{
		if (!in_range)
		{
			in_range = true;
			mgr->follow_event(state->info.get_id(), leader.get()->get_id(), 1, range_margin + distance);
		}
	}
	else if (in_range)
	{
		in_range = false;
		mgr->follow_event(state->info.get_id(), leader.get()->get_id(), 2, distance);
	}

	bool update_match = true;
	if (behind)
	{
		match.set_target(leader.get(), range);
		face.face_object(leader.get());
	}
	else
	{
		match.set_target(leader.get(), pos);
		if (TurnHelper::get_distance(&state->info, leader.get()) < offset_length + 100.0f)
		{
			float speed = TurnHelper::get_current_speed(leader.get());
			if (speed < 1.0f)
			{
				// The leader stands: the ship stops where it is.
				speed = 1.0f;
				update_match = false;
				match.set_keep_throttle(false);
				match.stop();
				match.set_keep_throttle(keep_throttle);
			}
			const float along = TurnHelper::project(state->info.get_center() - pos, orient.get_k()).magnitude();
			const Vector ahead = -orient.get_k() * (speed * lead_time + state->info.get_radius() + along);
			face.face_position(pos + ahead);
		}
		else
		{
			face.face_position(pos);
		}
	}
	if (update_match)
	{
		match.update(dt);
	}
	face.update(dt);
}

bool FollowBehavior::set_directive(const pub::AI::BaseOp* op)
{
	if (op)
	{
		const pub::AI::DirectiveFollowOp* follow = static_cast<const pub::AI::DirectiveFollowOp*>(op);
		leader = state->surroundings.find(follow->target);
		if (leader.get())
		{
			offset = follow->offset;
			offset_length = offset.magnitude();
			distance = follow->distance;
			owner->set_follow_offset(offset);
			state->formation.set_follow_leader(leader.get());
			directed = true;
			return true;
		}
		max_range = follow->maxRange;
	}
	directed = false;
	return false;
}

// The follow offset in world space (the leader's orientation).
Vector FollowBehavior::get_leader_offset()
{
	return TurnHelper::get_orientation(leader.get()) * offset;
}

IdleBehavior::IdleBehavior(int type) : Behavior(type)
{
}

bool IdleBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		idle.init(owner, state, m);
	}
	return ok;
}

void IdleBehavior::activate()
{
	Behavior::activate();
}

void IdleBehavior::deactivate()
{
	idle.stop();
	Behavior::deactivate();
}

int IdleBehavior::evaluate(float)
{
	return set_status(1);
}

int IdleBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}
	idle.update(dt);
	return result = 1;
}

bool IdleBehavior::set_directive(const pub::AI::BaseOp*)
{
	directed = true;
	return true;
}

LaunchBehavior::LaunchBehavior(int type) : Behavior(type)
{
	launch_state = 0;
	throttle_out = false;
	turn_round = false;
	port = 0;
	timer = 0.0f;
	wait_time = 3.5f;
	speed_limit = 15.0f;
}

bool LaunchBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		move.init(owner, state, m);
		move.set_mode(0);
		face.init(owner, state, m);
		max_time = state->info.is_player() ? 15.0f : 60.0f;
	}
	return ok;
}

void LaunchBehavior::activate()
{
	Behavior::activate();
	system = db->get_system()->get_id();
	dock_flags = TurnHelper::get_dock_flags(base.get());
	state->maneuvers.enable_avoidance(false);
	launch_state = 1;
	aligned = false;
	wait_timer = 0.0f;
	timer = 0.0f;
	set_avoidance(false, 3);
}

void LaunchBehavior::deactivate()
{
	move.stop();
	face.stop();
	Behavior::deactivate();
	state->maneuvers.enable_avoidance(true);
	set_avoidance(true, 3);
	finished = true;
	directed = false;
	mgr->set_behavior_result(8, 0);
}

// With a directive, until the launch is done or failed.
int LaunchBehavior::evaluate(float)
{
	int s = directed ? 0 : 2;
	if (result == 2 || result == 3)
	{
		s = 2;
	}
	return set_status(s);
}

// The launch (launch_state): wait, read the port's path (the "hpmount"
// hardpoint is the point flown), nudge to the middle hardpoint (unless the
// ship lies on the path already), fly out past the outer one, turn round
// where the dock needs it. A ship that left the system or took longer than
// max_time gives up.
int LaunchBehavior::update()
{
	if (!owner || !base.get())
	{
		return result = 3;
	}
	if (system != db->get_system()->get_id())
	{
		return result = 2;
	}
	if (timer > max_time)
	{
		return result = 3;
	}

	timer += dt;
	switch (launch_state)
	{
	case 1:
		if (wait_timer > wait_time)
		{
			launch_state = 2;
		}
		wait_timer += dt;
		break;

	case 2:
	{
		Transform first(false), second(false), third(false);
		base.get()->get_dock_hardpoints(port, nullptr, &first, &second, &third, nullptr);
		inner.pos = first.translation;
		inner.orient = first;
		middle.pos = second.translation;
		middle.orient = second;
		outer.pos = third.translation;
		outer.orient = third;

		Vector pos;
		Matrix orient;
		if (!owner->get_hardpoint("hpmount", &pos, &orient))
		{
			approach = transpose_mul(state->info.get_orientation(), pos - state->info.get_center());
			move.set_approach(approach);
		}
		launch_state = 3;
		[[fallthrough]];
	}

	case 3:
		if (port >= 0)
		{
			read_dock_path();
			launch_state = 4;
		}
		else if (port == -1)
		{
			launch_state = 2;
		}
		else if (port == -2)
		{
			deactivate();
			return result = 3;
		}
		break;

	case 4:
		if (aligned)
		{
			move.set_arrive_distance(25.0f);
			move.set_mode(0);
			launch_state = 5;
		}
		else
		{
			face.face_orientation(middle.orient);
			face.update(dt);
			move.set_target_position(middle.pos);
			move.set_arrive_distance(5.0f);
			move.set_mode(1);
			move.set_speed_limit(speed_limit);
			move.set_cruise(2);
			if (move.update(dt) == 1)
			{
				move.set_arrive_distance(15.0f);
				launch_state = 5;
			}
		}
		break;

	case 5:
	{
		face.face_orientation(outer.orient);
		face.update(dt);
		move.set_target_position(outer.pos);
		move.set_cruise(2);
		const int r = move.update(dt);
		const Vector out = outer.pos - middle.pos;
		const Vector from = state->info.get_center() - outer.pos;
		if (r == 1 || dot_product(from, out) > 0.0f)
		{
			move.stop();
			state->maneuvers.enable_avoidance(true);
			if (throttle_out)
			{
				state->thrust.set_throttle(0.5f, 0);
			}
			if (turn_round)
			{
				outer.orient.y_rotate_right(PI);
				launch_state = 6;
				break;
			}
			finished = true;
			directed = false;
			return result = 2;
		}
		break;
	}

	case 6:
		face.set_tolerance(PI / 8.0f);
		face.face_orientation(outer.orient);
		if (face.update(dt) == 1)
		{
			finished = true;
			directed = false;
			return result = 2;
		}
		break;
	}
	return result = 0;
}

bool LaunchBehavior::set_directive(const pub::AI::BaseOp* op)
{
	const pub::AI::DirectiveLaunchOp* launch = static_cast<const pub::AI::DirectiveLaunchOp*>(op);
	base = state->surroundings.find(launch->target);
	port = launch->index;
	if (base.get())
	{
		directed = true;
		result = 1;
		return true;
	}
	directed = false;
	return false;
}

// The port's three dock hardpoints; whether the ship lies on their path
// already. The ports of terminal types 1 and 6 - 8 are flown through
// backwards (1 at half throttle), those of 2 - 5 need a turn at the end.
bool LaunchBehavior::read_dock_path()
{
	if (!base.get())
	{
		return false;
	}

	TERMINAL_TYPE type;
	Transform first(false), second(false), third(false);
	base.get()->get_dock_hardpoints(port, &type, &first, &second, &third, nullptr);
	inner.pos = first.translation;
	inner.orient = first;
	middle.pos = second.translation;
	middle.orient = second;
	outer.pos = third.translation;
	outer.orient = third;

	const Vector dir = normalized(middle.pos - inner.pos);
	const Vector out = normalized(outer.pos - middle.pos);
	const float straight = TurnHelper::clamped_dot(dir, out);
	const float facing = TurnHelper::clamped_dot(middle.orient.get_k(), dir);
	const Vector sum = normalized(inner.orient.get_k() + middle.orient.get_k() + outer.orient.get_k());
	const float along = TurnHelper::clamped_dot(dir, sum);
	aligned = straight > 0.999 && facing > 0.99 && along > 0.9999;

	switch (type)
	{
	case TERMINAL_BERTH:
		throttle_out = true;
		[[fallthrough]];

	case TERMINAL_RING:
	case TERMINAL_JUMP:
	case TERMINAL_AIRLOCK:
		inner.orient.y_rotate_right(PI);
		middle.orient.y_rotate_right(PI);
		outer.orient.y_rotate_right(PI);
		break;

	case TERMINAL_UNNAMED_2:
	case TERMINAL_MOOR_SMALL:
	case TERMINAL_MOOR_MEDIUM:
	case TERMINAL_MOOR_LARGE:
		aligned = false;
		turn_round = true;
		break;

	default:
		break;
	}
	return true;
}

CruiseBehavior::CruiseBehavior(int type) : Behavior(type)
{
}

void CruiseBehavior::activate()
{
	Behavior::activate();
	state->thrust.engage_cruise(true);
}

void CruiseBehavior::deactivate()
{
	state->thrust.engage_cruise(false);
	Behavior::deactivate();
}

int CruiseBehavior::evaluate(float)
{
	return set_status(1);
}

int CruiseBehavior::check(float)
{
	return 1;
}

int CruiseBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}
	return result = 1;
}

LootBehavior::LootBehavior(int type) : Behavior(type)
{
	unknown170 = 13.0f;
	unknown16C = true;
	loot.clear();
}

// The tractor beam and its range (three quarters of the tractor's).
bool LootBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		move.init(owner, state, m);
		face.init(owner, state, m);
	}
	loot.clear();
	has_tractor = false;
	tractor_range = 0.0f;

	unsigned short id = SUBOBJ_ID_NONE;
	if (!state->ship.get()->find_equipment(&id, 1, CEquip::TRACTOR_TYPE))
	{
		has_tractor = true;
		EquipmentVal range;
		if (!state->ship.get()->get_equipment_val(range, id, static_cast<EquipmentValType>(5), 0.0f))
		{
			tractor_range = static_cast<float>(range.f * 0.75);
		}
	}
	return ok;
}

void LootBehavior::activate()
{
	Behavior::activate();
}

void LootBehavior::deactivate()
{
	loot.clear();
	move.stop();
	face.stop();
	state->tractor.stop();
	Behavior::deactivate();
}

// While the target manager is in its loot mode and there is loot to take.
int LootBehavior::evaluate(float)
{
	if (has_tractor && state->targets.mode == 2)
	{
		if (!loot.object.get())
		{
			find_loot(loot);
		}
		if (loot.object.get())
		{
			return set_status(0);
		}
	}
	return set_status(2);
}

// A pile of more than one unit may be shared; otherwise no other ship
// around may be looting it already.
bool LootBehavior::is_free(IObjRW* obj)
{
	if (CLoot::cast(const_cast<CObject*>(obj->cobject()))->get_units() <= 1)
	{
		const ScanList* list = nullptr;
		state->surroundings.get_scanlist(list, OBJ_SHIPS);
		if (!list)
		{
			return false;
		}
		for (int i = 0; i < list->count; i++)
		{
			IObjRW* other = list->list[i].get();
			if (other == state->ship.get())
			{
				continue;
			}
			unsigned int type;
			other->get_type(type);
			if (!(type & OBJ_SHIPS))
			{
				continue;
			}
			if (CShip* ship = CShip::cast(const_cast<CObject*>(other->cobject())))
			{
				IBehaviorManager* manager = ship->get_behavior_interface();
				if (manager && manager->behaviorID == 16 &&
					obj == static_cast<LootBehavior*>(manager->behaviors[16])->loot.object.get())
				{
					return false;
				}
			}
		}
	}
	return true;
}

// The ship's hold has more than a fifth of its room left.
bool LootBehavior::has_room()
{
	CShip* ship = CShip::cast(const_cast<CObject*>(state->ship.get()->cobject()));
	const Archetype::Ship* arch = ship->shiparch();
	float room = 0.0f;
	if (arch->holdSize > 0.0)
	{
		room = ship->get_cargo_hold_remaining() / arch->holdSize;
	}
	return room > 0.2;
}

// The nearest loot in the scan list that the personality wants
// (loot_preference: 1 commodities - only the listed goods when a list is
// given -, 4 repair kits and shield batteries) and that is free.
bool LootBehavior::find_loot(Loot& found)
{
	if (!state->personality.job.loot_preference)
	{
		return false;
	}
	if (!has_room())
	{
		return false;
	}

	const Vector& pos = state->info.get_transform().translation;
	IObjRW* nearest = nullptr;
	float nearest_distance = 3.402823466e+38f;
	const ScanList* list = nullptr;
	state->surroundings.get_scanlist(list, OBJ_LOOT);
	if (!list)
	{
		return false;
	}

	for (int i = 0; i < list->count; i++)
	{
		IObjRW* obj = list->list[i].get();
		unsigned int type;
		obj->get_type(type);
		if (!(type & OBJ_LOOT))
		{
			continue;
		}

		const CLoot* loot_object = CLoot::cast(const_cast<CObject*>(obj->cobject()));
		if (!loot_object->can_ai_tractor())
		{
			continue;
		}
		const Archetype::AClassType kind = loot_object->contents_arch()->get_class_type();
		if (kind == Archetype::COMMODITY)
		{
			if (!(state->personality.job.loot_preference & 1))
			{
				continue;
			}
			if (state->personality.job.wanted_good_count > 0)
			{
				unsigned int good = 0;
				if (!obj->get_good_id(good) && !is_wanted(good))
				{
					continue;
				}
			}
		}
		else if ((kind == Archetype::REPAIR_KIT || kind == Archetype::SHIELD_BATTERY) &&
			!(state->personality.job.loot_preference & 4))
		{
			continue;
		}

		if (!loot_object->get_units())
		{
			continue;
		}
		if (!is_free(obj))
		{
			continue;
		}

		const Vector d = obj->get_transform().translation - pos;
		const float sq = d.magnitude_squared();
		const float distance = sq * fast_inv_sqrt(sq);
		if (distance < nearest_distance)
		{
			nearest_distance = distance;
			nearest = obj;
		}
	}
	found.object = nearest;
	found.directed = false;
	return nearest != nullptr;
}

// Flies to the loot and pulls it in with the tractor beam while the hold has
// room.
int LootBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}

	IObjRW* obj = loot.object.get();
	if (!obj)
	{
		return result = 2;
	}
	if (!has_room())
	{
		loot.clear();
		return result = 2;
	}

	// Ships that are neither fighters nor freighters do not fly to the loot:
	// they pull it in when it is within the tractor's range, else they give up.
	if (!(state->info.get_type() & (OBJ_FIGHTER | OBJ_FREIGHTER)))
	{
		const Vector d = state->ship.get()->get_position() - obj->get_position();
		const float sq = d.magnitude_squared();
		if (sq * fast_inv_sqrt(sq) < tractor_range)
		{
			move.stop();
			if (state->tractor.tractor_in(obj))
			{
				loot.clear();
				return result = 2;
			}
		}
		else
		{
			loot.clear();
			return result = 2;
		}
	}
	else
	{
		move.set_target(obj);
		move.set_unknown58(true);
		move.set_arrive_distance(tractor_range);
		if (move.update(dt) == 1)
		{
			move.stop();
			face.face_object(obj);
			if (face.update(dt) == 1 && state->tractor.tractor_in(obj))
			{
				loot.clear();
				return result = 2;
			}
		}
		else
		{
			face.face_object(obj);
			face.update(dt);
		}
	}
	return result = 1;
}

bool LootBehavior::set_directive(const pub::AI::BaseOp* op)
{
	const pub::AI::DirectiveTractorBeamOp* tractor = static_cast<const pub::AI::DirectiveTractorBeamOp*>(op);
	loot.object = state->surroundings.find(tractor->target);
	if (loot.object.get())
	{
		loot.directed = true;
		directed = true;
		return true;
	}
	unknown16C = tractor->unknown10;
	directed = false;
	return false;
}

InstantTradeLaneBehavior::InstantTradeLaneBehavior(int type) : Behavior(type)
{
}

bool InstantTradeLaneBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		requested = false;
		granted = false;
		in_lane = false;
		ring = nullptr;
		next_ring = nullptr;
		position = 0.0f;
	}
	return ok;
}

// In the lane, or with a directive that names a trade lane ring.
int InstantTradeLaneBehavior::evaluate(float)
{
	int s = 2;
	if (owner)
	{
		if (in_lane)
		{
			s = 1;
		}
		if (ring)
		{
			unsigned int type;
			ring->get_type(type);
			if (type & OBJ_TRADELANE_RING)
			{
				s = 1;
			}
		}
	}
	return set_status(s);
}

void InstantTradeLaneBehavior::activate()
{
	if (owner)
	{
		set_avoidance(false, 3);
		itl_state = 0;
		Behavior::activate();
		state->thrust.engage_cruise(false);
	}
}

void InstantTradeLaneBehavior::deactivate()
{
	if (owner)
	{
		requested = false;
		granted = false;
		finished = true;
		if (in_lane)
		{
			in_lane = false;
			CShip::cast(const_cast<CObject*>(owner->cobject()))->request_exit_tradelane();
		}
		Behavior::deactivate();
		ring = nullptr;
		set_avoidance(false, 3);
	}
}

// Finds the next ring (unless the directive names it), puts the ship into
// the lane and tells the followers; 5 / 6 end the behaviour (cancelled /
// refused).
int InstantTradeLaneBehavior::update()
{
	if (finished)
	{
		return result = 2;
	}
	if (!owner)
	{
		return result = 3;
	}

	int r = 1;
	switch (itl_state)
	{
	case 0:
		if (!next_ring)
		{
			const IObjInspect* start = nullptr;
			if (owner->get_lane_start(ring, start, lane_pos, lane_dir))
			{
				return result = 3;
			}
			next_ring = const_cast<IObjRW*>(static_cast<const IObjRW*>(start));
		}
		itl_state = 3;
		granted = true;
		requested = false;
		break;

	case 3:
		if (!owner->go_tradelane(ring, next_ring, true, position))
		{
			mgr->notify_followers(owner, 0, 0.0f);
			r = 0;
			in_lane = true;
			itl_state = 4;
		}
		else
		{
			itl_state = 6;
		}
		break;

	case 6:
		finished = true;
		deactivate();
		mgr->set_behavior_result(9, 2);
		r = 2;
		break;

	case 5:
		finished = true;
		deactivate();
		mgr->set_behavior_result(9, 0);
		r = 2;
		break;
	}
	return result = r;
}

bool InstantTradeLaneBehavior::set_directive(const pub::AI::BaseOp* op)
{
	const pub::AI::DirectiveInstantTradelaneOp* lane = static_cast<const pub::AI::DirectiveInstantTradelaneOp*>(op);
	finished = false;
	ring = state->surroundings.find(lane->target);
	next_ring = state->surroundings.find(lane->nextRing);
	position = lane->position;
	if (ring)
	{
		directed = true;
		return true;
	}
	directed = false;
	return false;
}

// The answer to the ship's request; param -1 when it was not granted.
bool InstantTradeLaneBehavior::response(unsigned int, unsigned int, unsigned int param)
{
	requested = false;
	if (param != static_cast<unsigned int>(-1))
	{
		granted = true;
		itl_state = 3;
		return false;
	}
	itl_state = 6;
	cancel_request();
	if (in_lane)
	{
		in_lane = false;
		itl_state = 6;
	}
	return false;
}

// Event 4 (the trade lane event): the ship left its lane.
void InstantTradeLaneBehavior::notify(const BehaviorEvent& event)
{
	if (event.type == 4)
	{
		const TradelaneEvent* lane_event = static_cast<const TradelaneEvent*>(event.data);
		if (!lane_event->enter && owner->get_id() == lane_event->ship)
		{
			itl_state = 5;
			if (ring)
			{
				const unsigned int id = ring->get_id();
				owner->request_cancel(2, id, 0);
			}
		}
	}
}

GuideBehavior::GuideBehavior(int type) : Behavior(type)
{
	max_angle = PI / 8.0f;
	min_closing = -10.0f;
	max_closing = 10.0f;
	goal_object = nullptr;
	period_timer = 0.0f;
	follow_range = 0.0f;
	range = 0.0f;
	period = 10.0f;
	lead = true;
}

void GuideBehavior::object_destroyed(unsigned int id)
{
	if (target.get() && target.get()->get_id() == id)
	{
		target = nullptr;
	}
}

bool GuideBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	return Behavior::init(o, m, s);
}

// Both the goto and the follow behaviour get their directive; the follow
// behaviour starts.
void GuideBehavior::activate()
{
	Behavior::activate();
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	follow = static_cast<FollowBehavior*>(mgr->behaviors[17]);
	go->set_directive(&goto_op);
	go->activate();
	follow->set_directive(&follow_op);
	follow->keep_throttle = true;
	follow->match.set_keep_throttle(true);
	follow->move.set_cruise(2);
	follow->activate();
	goal = goto_op.position;
	arrive_range = goto_op.range;
	period_timer = 0.0f;
	const Vector d = TurnHelper::get_center(target.get()) - goal;
	leading = lead;
	closing = 0.0f;
	angle = 0.0f;
	last_distance = d.magnitude();
}

void GuideBehavior::deactivate()
{
	if (go)
	{
		go->deactivate();
		go->finish();
	}
	if (follow)
	{
		follow->deactivate();
		follow->finish();
	}
	Behavior::deactivate();
}

// With a directive and the guided ship: 1 while it is within range, else 0.
int GuideBehavior::evaluate(float)
{
	if (!directed)
	{
		return set_status(2);
	}
	if (!target.get())
	{
		mgr->set_behavior_result(14, 1);
		return set_status(2);
	}
	return set_status(TurnHelper::is_reachable(&state->info, target.get(), range) ? 1 : 0);
}

// Every period the guided ship's progress towards the goal is measured
// (how much nearer it came, the angle of its heading off the goal). While
// leading (the goto behaviour flies to the goal) the ship stops leading when
// the guided ship falls back, turns away or comes close; while waiting (the
// follow behaviour follows the guided ship) it leads again when the guided
// ship heads for the goal. Each change is reported to the content callback
// (lead_object_event). Done when the goal is reached with the guided ship
// near.
int GuideBehavior::update()
{
	if (!target.get())
	{
		directed = false;
		return result = 3;
	}
	if (!owner)
	{
		return result = 3;
	}

	if (goto_op.gotoType == 0 && !goal_object.get())
	{
		directed = false;
		mgr->set_behavior_result(14, 1);
		return result = 2;
	}
	if (goto_op.gotoType == 0)
	{
		goal = TurnHelper::get_center(goal_object.get());
	}
	else if (goto_op.gotoType == 1)
	{
		goal = goto_op.position;
	}
	arrive_range = goto_op.range;

	const unsigned int ship = state->info.get_id();
	const unsigned int guided = target.get()->get_id();
	const Vector pos = TurnHelper::get_center(target.get());
	const float distance = TurnHelper::get_distance(&state->info, target.get());
	const float clearance = TurnHelper::get_clearance(&state->info, goal);
	const float goal_distance = TurnHelper::get_distance(pos, goal);
	int go_status = 0;
	bool checked = false;
	bool leads_me = false;
	const bool ahead = goal_distance < clearance;

	if (target.get()->get_behavior_id() == BEHAVIOR_FORMATION)
	{
		IObjRW* leader = nullptr;
		target.get()->get_formation_leader(leader);
		if (leader && leader->get_id() == ship)
		{
			leading = false;
			leads_me = true;
		}
	}
	if (state->formation.is_follower(guided))
	{
		leading = false;
	}

	if (period_timer > period)
	{
		period_timer = 0.0f;
		closing = last_distance - goal_distance;
		angle = static_cast<float>(
			acos(TurnHelper::clamped_dot(-target.get()->get_orientation().get_k(), normalized(goal - pos))));
		last_distance = goal_distance;
		checked = true;
	}
	else
	{
		period_timer += dt;
	}

	if (leading)
	{
		if (checked)
		{
			if (closing < min_closing)
			{
				if (!ahead)
				{
					mgr->lead_object_event(ship, guided, 8, distance, goal);
				}
				leading = false;
			}
			else if (closing > max_closing)
			{
				if (angle > max_angle)
				{
					if (!ahead)
					{
						mgr->lead_object_event(ship, guided, 6, distance, goal);
					}
					leading = false;
				}
				else
				{
					mgr->lead_object_event(ship, guided, 5, distance, goal);
				}
			}
			else if (distance < follow_range)
			{
				if (!ahead)
				{
					mgr->lead_object_event(ship, guided, 7, distance, goal);
				}
				leading = false;
			}
		}
		if (leading)
		{
			follow->set_dt(dt);
			follow->update();
		}
		else
		{
			follow->deactivate();
			go->set_directive(&goto_op);
			go->activate();
		}
	}
	else
	{
		if (checked)
		{
			if (leads_me)
			{
				mgr->lead_object_event(ship, guided, 4, distance, goal);
			}
			else if (closing < min_closing && !ahead)
			{
				mgr->lead_object_event(ship, guided, 3, distance, goal);
			}
			else if (closing > max_closing)
			{
				if (distance < min_range)
				{
					if (angle <= max_angle)
					{
						mgr->lead_object_event(ship, guided, 1, distance, goal);
						leading = true;
					}
				}
				else if (ahead)
				{
					mgr->lead_object_event(ship, guided, 4, distance, goal);
				}
			}
			else if (distance >= min_range && !ahead)
			{
				mgr->lead_object_event(ship, guided, 2, distance, goal);
				leading = true;
			}
		}
		if (!leading)
		{
			go->set_dt(dt);
			go_status = go->update();
		}
		else
		{
			go->deactivate();
			follow->set_directive(&follow_op);
			follow->activate();
		}
	}

	if (go_status == 2 || TurnHelper::get_clearance(&state->info, goal) <= arrive_range)
	{
		if (TurnHelper::get_distance(&state->info, target.get()) <= goto_op.paceNearDistance)
		{
			directed = false;
			mgr->set_behavior_result(14, 0);
			return result = 2;
		}
	}
	return result = 1;
}

// The goto directive (the goal; its escort is the ship to guide) and the
// follow directive (to wait for it), and the progress parameters.
bool GuideBehavior::set_directive(const pub::AI::BaseOp* op)
{
	bool ok = true;
	const pub::AI::DirectiveGuideOp* guide = static_cast<const pub::AI::DirectiveGuideOp*>(op);
	go = static_cast<GotoBehavior*>(mgr->behaviors[2]);
	follow = static_cast<FollowBehavior*>(mgr->behaviors[17]);
	copy_op(goto_op, guide->gotoOp);
	copy_op(follow_op, guide->followOp);
	goal_object = state->surroundings.find(goto_op.target);
	period = guide->period;
	max_angle = guide->maxAngle;
	unknown110 = static_cast<float>(guide->unknownAC);
	max_closing = guide->maxClosing;
	min_closing = guide->minClosing;
	if (guide->gotoOp.paceObject)
	{
		target = state->surroundings.find(guide->gotoOp.paceObject);
		if (target.get())
		{
			min_range = guide->gotoOp.paceNearDistance;
			max_range = guide->gotoOp.paceFarDistance;
			const float offset = guide->followOp.offset.magnitude();
			follow_range = offset > 0.0f ? offset + 100.0f : guide->followOp.distance;
			if (!go->set_directive(&goto_op))
			{
				ok = false;
			}
			if (!follow->set_directive(&follow_op))
			{
				ok = false;
			}
		}
		else
		{
			ok = false;
		}
	}
	range = guide->range;
	lead = guide->lead;
	directed = ok;
	return ok;
}

// LargeShipBehavior's timing and flight.
static const float LARGE_SHIP_MOVE_INTERVAL = 5.0f;		// between new goals
static const float LARGE_SHIP_HOLD_TIME = 30.0f;		// at a goal
static const float LARGE_SHIP_THROTTLE = 0.6f;
static const float LARGE_SHIP_ARRIVE_DISTANCE = 250.0f;
static const float LARGE_SHIP_TARGET_DISTANCE = 500.0f;	// from a target that is a station or large ship

LargeShipBehavior::LargeShipBehavior(int type) : Behavior(type)
{
	weapon_range = 1500.0f;
	move_timer = 0.0f;
	hold_timer = 0.0f;
}

bool LargeShipBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	move.init(owner, state, m);
	move.set_unknown58(true);
	face.init(owner, state, m);
	return ok;
}

void LargeShipBehavior::activate()
{
	Behavior::activate();
	move.set_turn_rate(PI);
	set_avoidance(false, 3);
	float average, longest;
	if (state->maneuvers.get_gun_range(average, longest))
	{
		weapon_range = average;
	}
}

// A cruiser with a target.
int LargeShipBehavior::evaluate(float)
{
	int s = 2;
	unsigned int type;
	owner->get_type(type);
	if ((type & OBJ_CRUISER) && state->targets.get_target())
	{
		s = 1;
	}
	return set_status(s);
}

// Approaches a target that is a station, cruiser or capital ship. Else,
// every few seconds and once the last goal has been held long enough, flies
// to the center of the hostile ships around, pulled back from the cluster
// of large ships near it, kept within 50 of its height and short of the
// first ship or solar on the way. No target: done.
int LargeShipBehavior::update()
{
	IObjRW* target = state->targets.get_target();
	if (!target)
	{
		return result = 2;
	}

	ShipInfo info(owner, target);
	bool held = false;
	hold_timer -= dt;
	if (hold_timer <= 0.0)
	{
		hold_timer = 0.0f;
		held = true;
	}

	if (info.get_type() & (OBJ_CAPITAL | OBJ_CRUISER | OBJ_STATION))
	{
		const Vector center = info.get_center();
		move.set_arrive_distance(LARGE_SHIP_TARGET_DISTANCE);
		move.set_mode(0);
		move.set_throttle(LARGE_SHIP_THROTTLE);
		face.face_position(center);
		move.set_target_position(center);
		hold_timer = LARGE_SHIP_HOLD_TIME;
		return result = 1;
	}

	move_timer -= dt;
	if (move_timer < 0.0f)
	{
		move_timer = LARGE_SHIP_MOVE_INTERVAL;
		const Vector pos = state->ship.get()->get_position();
		const unsigned int own_id = state->ship.get()->get_id();
		Vector v;
		v.zero();
		int count = 0;
		std::vector<ShipInfo>& ships = state->surroundings.get_ships();
		for (ShipInfo& s : ships)
		{
			float attitude, reverse;
			s.get_attitude(attitude, reverse);
			if (attitude <= Reputation::HOSTILE_REPUTATION)
			{
				v += s.get_transform().translation;
				count++;
			}
		}

		bool stop = count <= 0 || !held;
		if (!stop)
		{
			v *= 1.0f / count;
			int cluster_count = 0;
			Vector cluster;
			cluster.zero();
			for (ShipInfo& s : ships)
			{
				if (s.get_id() != own_id &&
					(s.get_type() == OBJ_CRUISER || s.get_type() == OBJ_TRANSPORT || s.get_type() == OBJ_CAPITAL))
				{
					const float sq = (s.get_transform().translation - pos).magnitude_squared();
					if (sq * fast_inv_sqrt(sq) < 1500.0f)
					{
						cluster_count++;
						cluster += s.get_center();
					}
				}
			}
			if (cluster_count > 1)
			{
				Vector away = scale(cluster, 1.0f / cluster_count) - pos;
				away.normalize();
				goal = v - scale(away, 500.0f);
			}
			else
			{
				goal = v;
			}

			if (pos.y + 50.0f < goal.y)
			{
				goal.y = pos.y + 50.0f;
			}
			if (pos.y - 50.0f > goal.y)
			{
				goal.y = pos.y - 50.0f;
			}

			const float sq = (goal - pos).magnitude_squared();
			if (sq * fast_inv_sqrt(sq) >= 100.0f)
			{
				float nearest = 0.0f;
				Vector dir = goal - pos;
				for (ShipInfo& s : ships)
				{
					if (s.get_id() != own_id && ((s.get_type() & OBJ_SOLARS) || s.get_type() == OBJ_CAPITAL))
					{
						dir.normalize();
						const float radius = s.get_radius() + 500.0f;
						float t = 0.0f;
						const float d_sq = (pos - s.get_center()).magnitude_squared();
						if (d_sq * fast_inv_sqrt(d_sq) < radius)
						{
							stop = true;
						}
						else if (intersect_sphere(pos, dir, s.get_center(), radius, &t) == 1 &&
							(nearest == 0.0 || t < nearest))
						{
							nearest = t;
						}
					}
				}
				if (nearest != 0.0f)
				{
					goal = dir * nearest + pos;
				}

				if (!stop)
				{
					move.set_arrive_distance(LARGE_SHIP_ARRIVE_DISTANCE);
					move.set_mode(0);
					move.set_throttle(LARGE_SHIP_THROTTLE);
					face.face_position(goal);
					move.set_target_position(goal);
					hold_timer = LARGE_SHIP_HOLD_TIME;
				}
			}
		}
		if (stop)
		{
			move.stop();
			face.stop();
		}
	}
	face.update(dt);
	move.update(dt);
	return result = 1;
}

void LargeShipBehavior::deactivate()
{
	face.stop();
	move.stop();
	Behavior::deactivate();
}

DelayBehavior::DelayBehavior(int type) : Behavior(type)
{
}

bool DelayBehavior::init(IObjRW* o, IBehaviorManager* m, PilotState* s)
{
	const bool ok = Behavior::init(o, m, s);
	if (ok)
	{
		idle.init(owner, state, m);
		delay = 0.0f;
		elapsed = 0.0f;
	}
	return ok;
}

void DelayBehavior::activate()
{
	Behavior::activate();
	elapsed = 0.0f;
}

void DelayBehavior::deactivate()
{
	idle.stop();
	Behavior::deactivate();
}

int DelayBehavior::evaluate(float)
{
	return set_status(1);
}

// Idles; the manager is told once the delay ran out.
int DelayBehavior::update()
{
	if (!owner)
	{
		return result = 3;
	}
	idle.update(dt);
	elapsed += dt;
	if (elapsed > delay)
	{
		elapsed = -100000000.0f;
		mgr->set_behavior_result(20, 0);
	}
	return result = 1;
}

bool DelayBehavior::set_directive(const pub::AI::BaseOp* op)
{
	const pub::AI::DirectiveDelayOp* delay_op = static_cast<const pub::AI::DirectiveDelayOp*>(op);
	elapsed = delay = delay_op->time;
	directed = true;
	return true;
}
