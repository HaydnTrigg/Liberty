#include <math.h>
#include <stdlib.h>

#include <algorithm>

#include <x86math/3dMath.h>

#include <Common/AIOps.h>
#include <Common/CEqObj.h>
#include <Common/CObject.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IBehaviorManager.h>
#include <Common/IObjRW.h>
#include <Common/PathfindManager.h>
#include <Common/StateGraph.h>

#include "../CommonInternal.h"
#include "AiInternal.h"
#include "BehaviorEvents.h"

/*
 * IBehaviorManager.cpp
 *
 * The AI pilot's behaviour manager: it owns the pilot (PilotState), the path
 * finder and one behaviour of each type. update picks the current behaviour
 * from the state graph's weights and the behaviours' evaluations, runs the
 * target choice and the weapons, and updates the current behaviour; the
 * player's input, the directives and the events of the ship's objects are
 * handed on to it.
 */

namespace
{
	// cos 45 degrees: the ship's up axis and the vertical.
	const float LEVEL_COSINE = 0.707f;

	// Added to LEVEL_COSINE for the camera's level orientation.
	const float LEVEL_MARGIN = 0.1f;

	// The behaviours are evaluated anew, the current one is updated, and the
	// target choice is renewed at these intervals (seconds).
	const float EVALUATE_INTERVAL = 3.0f;
	const float UPDATE_INTERVAL = 0.2f;
	const float TARGET_INTERVAL = 1.0f;

	// The range within which a target in the ship's sights is reported.
	const float SIGHTS_RANGE = 600.0f;

	// The number of directive callbacks.
	const int DIRECTIVE_CALLBACK_COUNT = 5;

	// A random time into an interval: the managers' evaluations and updates
	// are spread over time.
	float random_phase(float interval)
	{
		return rand() * (1.0f / 32768.0f) * interval;
	}

	// While the pilot updates, the surroundings keep their list of ships.
	class ScanListLock
	{
	public:
		explicit ScanListLock(Surroundings* s) : surroundings(s)
		{
			surroundings->scanlist_held = true;
		}

		~ScanListLock()
		{
			surroundings->scanlist_held = false;
		}

		ScanListLock(const ScanListLock&) = delete;
		ScanListLock& operator=(const ScanListLock&) = delete;

	private:
		Surroundings* surroundings;
	};
}

IBehaviorManager::IBehaviorManager(IObjRW* ship) : target_time(0.0f), target_period(1.0f)
{
	stopped = false;
	stateGraph = nullptr;
	owner = ship;
	db = nullptr;
	pathfindManager = nullptr;
	update_now = false;
	scan_state = true;
	targeting = true;
	for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
	{
		directiveCallbacks[i] = nullptr;
	}
	contentCallback = nullptr;
	behavior_result = 0;
	result_behavior = -1;
	pathfindManager = new PathfindManager(this);
	PilotState* state = new PilotState;
	sys = state;
	state->init(ship, this);
	for (int i = 0; i < BEHAVIOR_COUNT; i++)
	{
		behaviors[i] = CREATE_BEHAVIOR(i);
		behaviors[i]->init(ship, this, state);
	}
	behaviorID = 0;
	evaluate_time = random_phase(EVALUATE_INTERVAL);
	update_time = random_phase(UPDATE_INTERVAL);
	time = 0.0f;
	target_time = random_phase(target_period);
	target_period = TARGET_INTERVAL;
	default_behavior = ship && ship->is_player() ? BEHAVIOR_FREE_FLIGHT : BEHAVIOR_IDLE;
	levelCamera = true;
	direction.set(0.0f, 0.0f, 0.0f);
	unknown130 = false;
	shipUp.set(0.0f, 1.0f, 0.0f);
	cameraUp.set(0.0f, 1.0f, 0.0f);
	userTurningInput = false;
	unknown14C = 0;
	cameraMode = static_cast<IBehaviorCameraMode>(0);
	disabledManeuvers = 0;
	maneuversLocked = false;
	in_sights = 0;
	turn_sensitivity = 0.75f;
	creationType = 3;
}

// The current behaviour is not deactivated: the ship is going away.
IBehaviorManager::~IBehaviorManager()
{
	behaviorID = -1;
	delete pathfindManager;
	pathfindManager = nullptr;
	delete GetPilotState(this);
	sys = nullptr;
	for (int i = 0; i < BEHAVIOR_COUNT; i++)
	{
		delete behaviors[i];
		behaviors[i] = nullptr;
	}
}

void IBehaviorManager::connect(IObjDB* objects)
{
	db = objects;
	for (int i = 0; i < BEHAVIOR_COUNT && behaviors[i]; i++)
	{
		behaviors[i]->set_db(db);
	}
	GetPilotState(this)->set_db(objects);
	pathfindManager->connect(objects);
}

void IBehaviorManager::refresh_state_graph()
{
	if (stateGraph)
	{
		set_state_graph(stateGraph->id, true);
	}
}

// A player's ship gets graph 0 and no target choice; neither does a ship
// whose type has bits other than 0x200. A new graph ends the directive.
void IBehaviorManager::set_state_graph(int id, bool reset)
{
	if (stateGraph && stateGraph->id == id && !reset)
	{
		return;
	}
	if (owner.get()->is_player())
	{
		id = 0;
		targeting = false;
	}
	unsigned int type;
	owner.get()->get_type(type);
	if (type & 0xFDFF)
	{
		targeting = false;
	}
	const IStateGraph* graph = pub::StateGraph::get_state_graph_internal(id);
	if (graph == stateGraph)
	{
		return;
	}
	stateGraph = graph;
	if (!graph)
	{
		COMMON_WARNING("IBehaviorManager: state graph not found in database!");
		return;
	}
	IDirectiveInfo none;
	none.kind = 0;
	set_current_directive(none, nullptr);
}

void IBehaviorManager::set_behavior_result(int behavior, int result)
{
	behavior_result = result;
	result_behavior = behavior;
}

bool IBehaviorManager::follow_event(unsigned int ship, unsigned int leader, int status, float distance)
{
	if (GetPilotState(this)->targets.mode && behaviorID == BEHAVIOR_FOLLOW && contentCallback)
	{
		contentCallback->follow_event(ship, leader, static_cast<pub::AI::ContentCallback::FollowStatusType>(status), distance);
		return true;
	}
	return false;
}

// The goto and the dock behaviours keep pace with an object.
bool IBehaviorManager::pace_event(unsigned int ship, unsigned int object, int what, const Vector& pos)
{
	if (GetPilotState(this)->targets.mode && (behaviorID == BEHAVIOR_GOTO || behaviorID == BEHAVIOR_DOCK) && contentCallback)
	{
		contentCallback->tether_object_event(ship, object, static_cast<pub::AI::ContentCallback::TetherStatusType>(what), pos);
		return true;
	}
	return false;
}

bool IBehaviorManager::lead_object_event(unsigned int ship, unsigned int object, int progress, float distance, const Vector& pos)
{
	if (GetPilotState(this)->targets.mode && behaviorID == BEHAVIOR_GUIDE && contentCallback)
	{
		contentCallback->lead_object_event(ship, object, static_cast<pub::AI::ContentCallback::LeadProgressType>(progress),
			distance, pos);
		return true;
	}
	return false;
}

bool IBehaviorManager::request_flee_destination(unsigned int ship, int reason, int& type, Vector& pos, unsigned int& obj,
	float& range)
{
	if (contentCallback)
	{
		return contentCallback->request_flee_destination(ship, static_cast<pub::AI::ContentCallback::FleeReason>(reason),
			reinterpret_cast<pub::AI::ContentCallback::FleeDestinationType&>(type), pos, obj, range);
	}
	return false;
}

pub::AI::ScanResponse IBehaviorManager::get_scan_response(unsigned int scanner)
{
	return GetPilotState(this)->targets.get_scan_response(scanner);
}

// The end of a directive: when the behaviour that carried it (or the launch)
// has a result, the default behaviour takes over and the callbacks are told.
void IBehaviorManager::check_directive_result()
{
	if (result_behavior != -1 && (result_behavior == behaviorID || result_behavior == BEHAVIOR_LAUNCH))
	{
		directive.kind = 0;
		set_behavior(default_behavior, true, nullptr);
		for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
		{
			if (directiveCallbacks[i])
			{
				directiveCallbacks[i]->directive_event(result_behavior, behavior_result);
			}
		}
	}
	result_behavior = -1;
}

void IBehaviorManager::update(float dt)
{
	if (stopped || !owner.get())
	{
		return;
	}

	PilotState* state = GetPilotState(this);
	ScanListLock lock(&state->surroundings);
	update_events(dt);
	if (!stateGraph)
	{
		return;
	}

	state->update(dt);
	state->formation.update_leader();
	const bool player = state->info.is_player();

	// The target choice and the weapons; the content callback hears of a
	// target in the ship's sights.
	if (targeting)
	{
		target_time += dt;
		if (target_time > target_period)
		{
			target_time = fmodf(target_time, target_period);
			state->targets.choose_target();
		}
		if (IObjRW* target = state->targets.get_target())
		{
			state->maneuvers.update_weapons(target, dt, state->targets.get_subtarget());
			if (contentCallback && !state->info.is_player() && TurnHelper::is_facing(&state->info, target, -0.7f) &&
				TurnHelper::is_reachable(&state->info, target, SIGHTS_RANGE))
			{
				if (in_sights != target->get_id())
				{
					in_sights = target->get_id();
					contentCallback->ship_in_sights_event(in_sights);
				}
			}
			else
			{
				in_sights = 0;
			}
		}
	}
	if (!player)
	{
		state->maneuvers.update_turrets(dt);
		state->maneuvers.fire_turrets();
	}
	pathfindManager->update(dt);
	if (owner.get()->is_player() && direction.magnitude_squared() != 0.0f)
	{
		update_current_behavior_direction(direction);
	}

	// Scanning: no target, the goto behaviour, no directive that holds fire.
	if (contentCallback)
	{
		const bool scanning = state->targets.mode == 2 && behaviorID == BEHAVIOR_GOTO &&
			!(directive.kind && directive.fireWeapons != 1);
		if (scanning != scan_state)
		{
			scan_state = scanning;
			contentCallback->scan_state_change(scanning);
		}
	}

	// The current behaviour is evaluated every EVALUATE_INTERVAL (always
	// while idle); 'choose' says whether a behaviour is chosen anew.
	bool choose = false;
	bool evaluate = false;
	evaluate_time += dt;
	update_time += dt;
	time += dt;
	if (evaluate_time >= EVALUATE_INTERVAL)
	{
		evaluate_time = fmodf(evaluate_time, EVALUATE_INTERVAL);
		choose = evaluate = true;
	}
	const bool directed = directive.kind && !directive.fireWeapons;
	const bool idle = behaviorID == BEHAVIOR_IDLE;
	if (idle)
	{
		evaluate_time = 0.0f;
		choose = evaluate = true;
	}
	if (behaviorID == -1 || !behaviors[behaviorID])
	{
		return;
	}

	Behavior* behavior = behaviors[behaviorID];
	if (evaluate)
	{
		const int status = behavior->evaluate(time);
		if (!idle && directed)
		{
			choose = false;
		}
		if (status == 4)
		{
			set_behavior_result(behaviorID, 2);
			check_directive_result();
			return;
		}
	}

	const int result = behavior->get_result();
	if (result == 2 || result == 3)
	{
		choose = true;
	}
	if (result == 0)
	{
		choose = false;
	}
	if (!directed)
	{
		if (state->surroundings.engine_kill_face_active() && behaviorID != BEHAVIOR_FACE)
		{
			choose = true;
		}
		if (state->surroundings.is_missile_near() && behaviorID != 5)
		{
			choose = true;
		}
	}

	// A player's ship: back to free flight when the behaviour is over; the
	// docking port the client shows (the dock behaviour's target, or the
	// formation leader's while it docks).
	if (owner.get()->is_player())
	{
		if (result == 2 || result == 3)
		{
			set_behavior(default_behavior, true, nullptr);
		}
		port.reset();
		choose = false;
		if (behaviorID != -1 && behaviorID != BEHAVIOR_FREE_FLIGHT)
		{
			Behavior* current = behaviors[behaviorID];
			port.steerable = current->allow_steering();
			if (!result || maneuversLocked)
			{
				port.valid = true;
			}
			port.kind = 0;
			IObjRW* dock_target = nullptr;
			bool follower = false;
			if (behaviorID == BEHAVIOR_DOCK)
			{
				dock_target = current->get_target2();
			}
			else if (behaviorID == BEHAVIOR_FORMATION)
			{
				follower = true;
				if (IObjRW* leader = state->formation.get_formation_leader())
				{
					if (SinglePlayer())
					{
						CShip* ship = CShip::cast(const_cast<CObject*>(leader->cobject()));
						if (ship)
						{
							IBehaviorManager* mgr = ship->get_behavior_interface();
							if (mgr && mgr->behaviorID == BEHAVIOR_DOCK)
							{
								dock_target = mgr->behaviors[BEHAVIOR_DOCK]->get_target2();
							}
						}
					}
					else if (leader->get_behavior_id() == BEHAVIOR_DOCK)
					{
						leader->get_target(dock_target);
					}
				}
			}
			if (dock_target)
			{
				unsigned int type = 0;
				dock_target->get_type(type);
				if (!follower || (dock_target->get_position() - owner.get()->get_position()).magnitude_squared() < 1000000.0f)
				{
					port.kind = (type & 0x80) ? 2 : 1;
				}
			}
		}
	}

	// A new behaviour by the weights of the graph's row for the current one
	// (a directive's behaviour weighs little): a behaviour whose evaluation
	// insists (0) is taken, those that refuse (2 - 4) are left out, else one
	// is drawn by weight.
	if (maneuversLocked)
	{
		choose = false;
	}
	else if (choose)
	{
		int count = 0;
		bool forced = false;
		for (int i = 0; i < BEHAVIOR_COUNT; i++)
		{
			float weight = stateGraph->weights[behaviorID][i];
			if (directive.kind == 1 && directive.behavior == i)
			{
				weight = 0.001f;
			}
			if (weight == 0.0f)
			{
				continue;
			}
			switch (behaviors[i]->evaluate(time))
			{
			case 0:
				weight = 1.0f;
				break;

			case 2:
			case 3:
			case 4:
				weight = 0.0f;
				break;
			}
			if (weight > 0.0f)
			{
				candidates[count].weight = weight;
				candidates[count].behavior = i;
				if (weight == 1.0f)
				{
					forced = true;
				}
				count++;
			}
		}

		if (count == 0)
		{
			if (directive.kind == 1)
			{
				set_behavior_result(directive.behavior, 2);
				directive.kind = 0;
			}
			if (behaviorID != default_behavior)
			{
				set_behavior(default_behavior, false, nullptr);
			}
		}
		else
		{
			int choice = -1;
			if (!forced)
			{
				// The weights summed up; the first candidate past a random
				// point of the sum. (The original searched all 21 slots and
				// could have read past the array when none was past the point,
				// which the arithmetic rules out; the port stops at the last
				// candidate.)
				float total = 0.0f;
				for (int j = 0; j < count; j++)
				{
					const float w = candidates[j].weight;
					candidates[j].weight += total;
					total += w;
				}
				const float pick = rand() * (1.0f / 32768.0f) * (total - 0.00001f) + 0.00001f;
				int k = 0;
				while (k < count - 1 && !(candidates[k].weight > pick))
				{
					k++;
				}
				choice = candidates[k].behavior;
			}
			else
			{
				// The last of the insisting ones.
				for (int j = 0; j < count; j++)
				{
					if (candidates[j].weight == 1.0f)
					{
						choice = candidates[j].behavior;
					}
				}
			}
			set_behavior(choice, false, nullptr);
		}
	}

	behavior = behaviors[behaviorID];
	if (update_time >= UPDATE_INTERVAL || update_now || choose)
	{
		behavior->set_dt(update_time);
		behavior->update();
		update_time = 0.0f;
		update_now = false;
	}
	behavior->frame_update();
	check_directive_result();
}

bool IBehaviorManager::set_behavior(int behavior, bool force, const pub::AI::BaseOp* op)
{
	int next_behavior = behavior;
	PilotState* state = GetPilotState(this);
	if (state->info.is_player())
	{
		if ((disabledManeuvers & (2 << behavior)) || maneuversLocked)
		{
			return false;
		}

		// A player's ship idles in free flight, with every engine stopped.
		if (behavior == BEHAVIOR_IDLE)
		{
			next_behavior = default_behavior;
			state->thrust.set_throttle(0.0f, 2);
			state->thrust.set_throttle(0.0f, 0);
			state->thrust.set_axis_throttle(Vector(0.0f, 0.0f, 0.0f));
			state->thrust.set_nudge_vec(Vector(0.0f, 0.0f, 0.0f));
			state->thrust.set_strafe_dir(static_cast<StrafeDir>(0));
			state->thrust.engage_afterburner(false);
		}
	}
	if (behaviorID == next_behavior && !force)
	{
		return true;
	}

	Behavior* old = behaviorID != -1 ? behaviors[behaviorID] : nullptr;
	Behavior* next = next_behavior != -1 ? behaviors[next_behavior] : nullptr;
	bool result = true;
	if (old)
	{
		old->deactivate();
	}
	if (next)
	{
		if (op)
		{
			result = next->set_directive(op);
		}
		next->activate();
	}
	behaviorID = next_behavior;
	if (CEqObj* eqobj = CEqObj::cast(const_cast<CObject*>(owner.get()->cobject())))
	{
		eqobj->behaviorID = next_behavior;
	}
	return result;
}

void IBehaviorManager::level_ship_up(bool force)
{
	if (!levelCamera)
	{
		return;
	}
	const Matrix orient = owner.get()->get_orientation();
	if (force && fabsf(dot_product(orient.get_k(), Vector(0.0f, 1.0f, 0.0f))) < LEVEL_COSINE)
	{
		levelCamera = false;
		if (GetPilotState(this)->thrust.get_level_status())
		{
			shipUp = Vector(0.0f, 1.0f, 0.0f);
			unknown130 = false;
		}
		levelCamera = true;
	}
}

// The turn input clamped to -1 .. 1 in x and y; with the camera levelled
// (mode 1) it is turned into the ship's frame of the level orientation.
void IBehaviorManager::update_current_behavior_direction(const Vector& dir)
{
	Vector d = dir;
	d.x = std::clamp(d.x, -1.0f, 1.0f);
	d.y = std::clamp(d.y, -1.0f, 1.0f);
	const bool none = d.magnitude_squared() == 0.0f;
	userTurningInput = !none;

	Behavior* behavior;
	if (behaviorID != -1 && (behavior = behaviors[behaviorID]) != nullptr)
	{
		update_now = true;
		if (cameraMode == 1 && levelCamera)
		{
			const Matrix orient = owner.get()->get_orientation();
			Matrix level;
			level.set_identity();
			level_ship_up(none);
			if (!none)
			{
				shipUp = cameraUp;
			}
			const Vector up = shipUp;
			if (TurnHelper::is_aligned(-orient.get_k(), &level, LEVEL_COSINE + LEVEL_MARGIN, &up))
			{
				Vector right = transpose_mul(orient, level.get_i());
				Vector top = transpose_mul(orient, level.get_j());
				right.x *= d.x;
				right.y *= -d.x;
				top.x *= -d.y;
				top.y *= d.y;
				Vector turn = right + top;
				turn.z = d.z;
				behavior->update_direction(turn);
			}
			else
			{
				behavior->update_direction(Vector(0.0f, 0.0f, 0.0f));
			}
		}
		else
		{
			unknown130 = false;
			behavior->update_direction(d);
		}
	}
	direction = d;
}

// (As shipped: the current behaviour is not checked against -1.)
void IBehaviorManager::reset_current_behavior_direction()
{
	update_now = true;
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		behaviors[behaviorID]->update_direction(Vector(0.0f, 0.0f, 0.0f));
	}
	direction.zero();
}

void IBehaviorManager::update_current_behavior_throttle(float throttle)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		update_now = true;
		behaviors[behaviorID]->update_throttle(throttle);
	}
}

void IBehaviorManager::update_current_behavior_engage_engine(bool on)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		behaviors[behaviorID]->update_engage_engine(on);
	}
}

// Refused by the path finder: the ship's dock request 4 is cancelled.
void IBehaviorManager::update_current_behavior_cruise(bool on)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		if (pathfindManager && pathfindManager->is_clear())
		{
			update_now = true;
			behaviors[behaviorID]->update_cruise(on);
		}
		else
		{
			owner.get()->request_dock_cancel(4, 0);
		}
	}
}

void IBehaviorManager::update_current_behavior_afterburner(bool on)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		update_now = true;
		behaviors[behaviorID]->update_afterburner(on);
	}
}

void IBehaviorManager::update_current_behavior_slide_strafe_burst(StrafeDir dir)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		update_now = true;
		behaviors[behaviorID]->update_slide_strafe_burst(dir);
	}
}

void IBehaviorManager::update_current_behavior_brake_reverse(bool on)
{
	if (behaviorID != -1 && behaviors[behaviorID])
	{
		update_now = true;
		behaviors[behaviorID]->update_brake_reverse(on);
	}
}

void IBehaviorManager::update_current_behavior_auto_level(bool on)
{
	GetPilotState(this)->thrust.set_auto_level(on);
	update_current_behavior_direction(Vector(0.0f, 0.0f, 0.0f));
}

void IBehaviorManager::update_current_behavior_auto_avoidance(bool on)
{
	GetPilotState(this)->thrust.set_auto_avoidance(on);
}

void IBehaviorManager::update_level_camera(bool on)
{
	levelCamera = on;
}

// Kind 0: no directive any more; 1: the behaviour of the directive (at once
// unless the directive lets the ship fire); 2: by name, the default
// behaviour until it is done.
bool IBehaviorManager::set_current_directive(const IDirectiveInfo& info, const pub::AI::BaseOp* op)
{
	bool result = true;
	directive = info;
	if (!info.kind)
	{
		directive.behavior = 0;
		if (behaviorID != -1)
		{
			behaviors[behaviorID]->clear_directed();
		}
		set_behavior(default_behavior, false, nullptr);
		GetPilotState(this)->formation.set_follow_leader(nullptr);
		return result;
	}
	if (directive.fireWeapons == 1 && info.kind == 1)
	{
		set_behavior(info.behavior, false, op);
		return result;
	}
	for (int i = 0; i < BEHAVIOR_COUNT; i++)
	{
		behaviors[i]->clear_directed();
	}
	if (info.kind == 1)
	{
		result = set_behavior(directive.behavior, true, op);
	}
	else
	{
		set_behavior(default_behavior, false, nullptr);
	}
	return result;
}

const IDirectiveInfo* IBehaviorManager::get_current_directive()
{
	return &directive;
}

pub::AI::OP_RTYPE IBehaviorManager::set_directive_priority(pub::AI::DirectivePriority priority)
{
	if (directive.kind)
	{
		directive.fireWeapons = priority;
		return static_cast<pub::AI::OP_RTYPE>(1);
	}
	return static_cast<pub::AI::OP_RTYPE>(3);
}

// The first free slot of five, or the callback's own; none when all five
// hold others.
void IBehaviorManager::set_directive_callback(pub::AI::DirectiveCallback* callback)
{
	for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
	{
		if (!directiveCallbacks[i] || directiveCallbacks[i] == callback)
		{
			directiveCallbacks[i] = callback;
			return;
		}
	}
}

void IBehaviorManager::set_content_callback(pub::AI::ContentCallback* callback)
{
	contentCallback = callback;
	if (callback)
	{
		creationType = callback->get_creation_type();
	}
}

void IBehaviorManager::remove_directive_callback(pub::AI::DirectiveCallback* callback)
{
	for (int i = 0; i < DIRECTIVE_CALLBACK_COUNT; i++)
	{
		if (directiveCallbacks[i] == callback)
		{
			directiveCallbacks[i] = nullptr;
		}
	}
}

// Whether the player may switch to the behaviour (its check), 2 when the
// maneuver is disabled or locked.
EvaluateResult IBehaviorManager::external_player_evaluate(int behavior)
{
	if ((!maneuversLocked || behavior == behaviorID) && !(disabledManeuvers & (2 << behavior)))
	{
		return static_cast<EvaluateResult>(behaviors[behavior]->check(time));
	}
	return static_cast<EvaluateResult>(2);
}

// The events of the ship's objects (see BehaviorEvent).
void IBehaviorManager::receive(const Message& message)
{
	if (behaviorID == -1)
	{
		return;
	}

	PilotState* state = GetPilotState(this);
	switch (message.type)
	{
	case 3:
	{
		// An object is gone (left the system, docked or died).
		const ObjectGoneEvent* gone = static_cast<const ObjectGoneEvent*>(message.data);
		state->maneuvers.clear_gun_targets();
		if (CShip* ship = CShip::cast(const_cast<CObject*>(owner.get()->cobject())))
		{
			unsigned int id = gone->ship;
			ship->leaving_system_update(id);
		}
		if (gone->ship == state->info.get_id())
		{
			state->formation.set_leader_gate(0);
		}
		state->object_destroyed(gone->ship);
		for (int i = 0; i < BEHAVIOR_COUNT; i++)
		{
			if (behaviors[i])
			{
				behaviors[i]->object_destroyed(gone->ship);
			}
		}
		if (gone->gateType & 0xC40)
		{
			IObjRW* leader = nullptr;
			owner.get()->get_formation_leader(leader);
			if (leader && leader->get_id() == gone->ship && leader->get_id() != owner.get()->get_id())
			{
				state->formation.set_leader_gate(gone->gate);
			}
			behaviors[behaviorID]->notify(message);
		}
		if ((gone->gateType & 0x840) && state->info.is_player() && behaviorID == BEHAVIOR_FORMATION &&
			gone->ship == state->info.get_id())
		{
			set_behavior(default_behavior, true, nullptr);
		}
		break;
	}

	case 2:
		// The behaviour of a directive by name is done (the data's third word,
		// read through ObjectGoneEvent).
		if (directive.kind == 2 && static_cast<const ObjectGoneEvent*>(message.data)->ship == static_cast<unsigned int>(directive.behavior))
		{
			const int behavior = directive.behavior;
			directive.kind = 0;
			directive.behavior = -1;
			set_behavior_result(behavior, 0);
		}
		break;

	case 4:
	{
		// A ship went into a trade lane or out of it: the leader's lane is
		// kept for the followers.
		const TradelaneEvent* lane_event = static_cast<const TradelaneEvent*>(message.data);
		IObjRW* leader = state->formation.get_formation_leader();
		if (leader && leader->get_id() == lane_event->ship)
		{
			state->formation.set_formation_info(lane_event->enter, lane_event->target, lane_event->nextRing,
				lane_event->instant, lane_event->position);
		}
		behaviors[behaviorID]->notify(message);
		break;
	}

	case 5:
	{
		const FormationEvent* value = static_cast<const FormationEvent*>(message.data);
		IObjRW* leader = state->formation.get_formation_leader();
		if (leader && leader->get_id() == value->leader && (value->flags & 0x120))
		{
			state->formation.set_leader_dock(value->value, value->flag);
		}
		break;
	}

	case 1:
		state->surroundings.object_added(*static_cast<const unsigned int*>(message.data));
		break;

	case 0:
		state->surroundings.on_damage(static_cast<const DamageEvent*>(message.data));
		break;

	case 6:
		state->surroundings.add_missile(static_cast<const MissileEvent*>(message.data));
		break;

	case 7:
		// The ship itself stops for good; for another the formation is left.
		if (*static_cast<const unsigned int*>(message.data) == state->info.get_id())
		{
			set_behavior(default_behavior, false, nullptr);
			stopped = true;
		}
		else
		{
			state->formation.set_leader_dying();
		}
		break;
	}
}

bool IBehaviorManager::get_camera_level_status()
{
	return cameraMode == 1 && levelCamera;
}

void IBehaviorManager::submit_camera_up(const Vector& up)
{
	cameraUp = up;
}

void IBehaviorManager::set_ship_up_direction(const Vector& up)
{
	shipUp = up;
}

const Vector IBehaviorManager::get_ship_up_direction()
{
	return shipUp;
}

void IBehaviorManager::set_user_turning_input_state(bool state)
{
	userTurningInput = state;
}

bool IBehaviorManager::get_user_turning_input_state()
{
	return userTurningInput;
}

bool IBehaviorManager::cancel_behavior(CancelRequestType type)
{
	if (behaviorID != -1)
	{
		return behaviors[behaviorID]->cancel(type);
	}
	return true;
}

bool IBehaviorManager::allow_head_tracking()
{
	if (behaviorID != -1)
	{
		return behaviors[behaviorID]->allow_head_tracking();
	}
	return false;
}

void IBehaviorManager::set_personality(const pub::AI::Personality& personality)
{
	PilotState* state = GetPilotState(this);
	state->personality = personality;
	state->update_personality();
}

void IBehaviorManager::get_personality(pub::AI::Personality& personality)
{
	personality = GetPilotState(this)->personality;
}

void IBehaviorManager::update_events(float dt)
{
	auto it = events.begin();
	while (it != events.end())
	{
		it->delay -= dt;
		if (it->delay <= 0.0f)
		{
			switch (it->type)
			{
			case 0:
				notify_followers(it->leader.get(), it->event, 0.0f);
				break;

			case 1:
				notify_object(it->object.get(), it->event, 0.0f);
				break;
			}
			it = events.erase(it);
		}
		else
		{
			++it;
		}
	}
}

void IBehaviorManager::notify_followers(IObjRW* leader, int event, float delay)
{
	if (delay > 0.0f)
	{
		FollowerEvent e;
		e.type = 0;
		e.leader = leader;
		e.object = nullptr;
		e.event = event;
		e.delay = delay;
		events.push_back(e);
	}
	else if (leader)
	{
		IObjRW* followers[16];
		const int count = leader->get_formation_followers(followers, 16);
		for (int i = 0; i < count; i++)
		{
			if (followers[i])
			{
				notify_object(followers[i], event, 0.0f);
			}
		}
	}
}

// Events 0 and 1: the follower's formation is no longer forced to attack
// (for 0 after its formation behaviour had an update); 2: it is; 3: its own
// followers are told 1.
void IBehaviorManager::notify_object(IObjRW* obj, int event, float delay)
{
	if (delay > 0.0f)
	{
		FollowerEvent e;
		e.type = 1;
		e.leader = owner.get();
		e.object = obj;
		e.event = event;
		e.delay = delay;
		events.push_back(e);
		return;
	}
	if (!obj)
	{
		return;
	}

	CEqObj* eqobj = CEqObj::cast(const_cast<CObject*>(obj->cobject()));
	if (!eqobj)
	{
		return;
	}
	IBehaviorManager* mgr = eqobj->get_behavior_interface();
	if (!mgr)
	{
		return;
	}

	switch (event)
	{
	case 0:
		if (mgr->behaviorID == BEHAVIOR_FORMATION && mgr->behaviors[BEHAVIOR_FORMATION])
		{
			mgr->behaviors[BEHAVIOR_FORMATION]->update();
		}
		[[fallthrough]];

	case 1:
		GetPilotState(mgr)->formation.set_force_attack(false);
		break;

	case 2:
		GetPilotState(mgr)->formation.set_force_attack(true);
		break;

	case 3:
		mgr->notify_followers(mgr->owner.get(), 1, 0.0f);
		break;
	}
}

const IObjRW* IBehaviorManager::get_debugger_target() const
{
	if (behaviorID != -1)
	{
		if (IObjRW* target = behaviors[behaviorID]->get_target())
		{
			return target;
		}
		return GetPilotState(this)->targets.get_target();
	}
	return nullptr;
}

unsigned int IBehaviorManager::get_parent_id()
{
	return GetPilotState(this)->info.get_id();
}

float IBehaviorManager::get_closest_trailing_ship() const
{
	return GetPilotState(this)->surroundings.get_closest_trailing_ship();
}

// A player's maneuver: set_behavior refuses a disabled one.
bool IBehaviorManager::enable_maneuver(int maneuver, bool enable)
{
	if (maneuver == -1)
	{
		return false;
	}
	const unsigned int bit = 2 << maneuver;
	if (enable)
	{
		disabledManeuvers &= ~bit;
	}
	else
	{
		disabledManeuvers |= bit;
	}
	return true;
}

bool IBehaviorManager::enable_all_maneuvers()
{
	disabledManeuvers = 0;
	return true;
}

// The sensitivity is kept as 1 - the value clamped to 0 .. 0.9.
void IBehaviorManager::set_turn_sensitivity(float sensitivity)
{
	turn_sensitivity = 1.0f - std::clamp(sensitivity, 0.0f, 0.9f);
}

float IBehaviorManager::get_turn_sensitivity()
{
	return turn_sensitivity;
}

// The dock behaviour's target and port while the player's ship docks.
bool IBehaviorManager::get_docking_port(const IObjRW*& port_object, int& kind)
{
	if (behaviorID == BEHAVIOR_DOCK && port.valid && port.kind == 1)
	{
		if (const DockBehavior* dock = static_cast<const DockBehavior*>(behaviors[BEHAVIOR_DOCK]))
		{
			port_object = dock->target.get();
			kind = dock->dock_index;
			return true;
		}
	}
	return false;
}

bool IBehaviorManager::lock_maneuvers(bool lock)
{
	maneuversLocked = lock;
	return true;
}

const IStateGraph* IBehaviorManager::get_state_graph()
{
	return stateGraph;
}

SystemManager* IBehaviorManager::get_sys()
{
	return sys;
}

void IBehaviorManager::set_camera_mode(IBehaviorCameraMode mode)
{
	cameraMode = mode;
}

// The behaviour manager of a ship or solar, made when it has none.
IBehaviorManager* GetBehaviorManager(IObjRW* object)
{
	if (!object)
	{
		return nullptr;
	}
	CEqObj* eqobj = CEqObj::cast(const_cast<CObject*>(object->cobject()));
	if (!eqobj)
	{
		return nullptr;
	}
	IBehaviorManager* mgr = eqobj->get_behavior_interface();
	if (!mgr)
	{
		mgr = eqobj->create_behavior_interface(object, 0);
	}
	return mgr;
}
