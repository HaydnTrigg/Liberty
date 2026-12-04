#pragma once

#ifndef IBEHAVIORMANAGER_H
#define IBEHAVIORMANAGER_H

#include <list>

#include <x86math/3dMath.h>

#include "AIOps.h"
#include "BaseWatcher.h"
#include "Common.h"
#include "IObjInspect.h"
#include "IObjRW.h"
#include "StateGraph.h"
#include "SystemManager.h"

/*
 * IBehaviorManager.h
 *
 * The AI of a ship (CEqObj::get_behavior_interface, GetBehaviorManager): it
 * evaluates its behaviours (CREATE_BEHAVIOR 0 - 20) and picks the next one
 * by the weights of its state graph, carries out the directive it was given
 * (pub::AI::SubmitDirective) with its personality, and lets the player's
 * input drive the behaviours of a player's ship. It is made, updated and
 * deleted by the ship (CEqObj); the exported members are what the server
 * and the client call.
 */

class Behavior;
class PathfindManager;
struct IObjDB;
struct IObjRW;

// How a behaviour is to be cancelled (cancel_behavior; the enumerators are
// not known).
enum CancelRequestType : int
{
};

// What a behaviour's check answers (external_player_evaluate; the
// enumerators are not known).
enum EvaluateResult : int
{
};

// The directive a ship carries out (set_current_directive /
// get_current_directive): none (kind 0), a behaviour picked for the
// directive (1) or a behaviour by name (2).
struct IDirectiveInfo
{
	IDirectiveInfo() : kind(0), fireWeapons(0), behavior(-1)
	{
	}

	int kind;
	int fireWeapons;				// the op's (set_directive_priority stores its priority here)
	int behavior;					// the behaviour id (-1: none)
};

// What the behaviour manager is told (receive) and hands on to its
// behaviours: the event and its data. 0 damage, 1 an object, 2 a directive's
// behaviour is done, 3 an object is gone, 4 a dock cancelled for the
// formation, 5 a formation value, 6 a missile, 7 the ship stops.
struct BehaviorEvent
{
	int type;
	const void* data;
};

class IBehaviorManager final
{
public:
	// The camera mode of a player's ship: the level camera works in the
	// third person's view only.
	enum IBehaviorCameraMode : int
	{
		CAMERA_FIRST_PERSON = 0,
		CAMERA_THIRD_PERSON = 1,
	};

	typedef ::BehaviorEvent Message;

	// Exported: the class is final, so callers in other modules call it directly.
	COMMON_DEC virtual void receive(const Message& message);

	COMMON_DEC bool allow_head_tracking();
	COMMON_DEC bool cancel_behavior(CancelRequestType type);
	COMMON_DEC bool enable_all_maneuvers();
	COMMON_DEC bool enable_maneuver(int maneuver, bool enable);
	COMMON_DEC EvaluateResult external_player_evaluate(int behavior);
	COMMON_DEC bool get_camera_level_status();
	COMMON_DEC float get_closest_trailing_ship() const;
	COMMON_DEC const IDirectiveInfo* get_current_directive();
	COMMON_DEC const IObjRW* get_debugger_target() const;
	COMMON_DEC bool get_docking_port(const IObjRW*& port, int& kind);
	COMMON_DEC unsigned int get_parent_id();
	COMMON_DEC void get_personality(pub::AI::Personality& personality);
	COMMON_DEC pub::AI::ScanResponse get_scan_response(unsigned int scanner);
	COMMON_DEC const Vector get_ship_up_direction();
	COMMON_DEC const IStateGraph* get_state_graph();
	COMMON_DEC SystemManager* get_sys();
	COMMON_DEC bool get_user_turning_input_state();
	COMMON_DEC bool lock_maneuvers(bool lock);
	COMMON_DEC void refresh_state_graph();
	COMMON_DEC void reset_current_behavior_direction();
	COMMON_DEC void set_camera_mode(IBehaviorCameraMode mode);
	COMMON_DEC void set_content_callback(pub::AI::ContentCallback* callback);
	COMMON_DEC bool set_current_directive(const IDirectiveInfo& info, const pub::AI::BaseOp* op);
	COMMON_DEC void set_directive_callback(pub::AI::DirectiveCallback* callback);
	COMMON_DEC pub::AI::OP_RTYPE set_directive_priority(pub::AI::DirectivePriority priority);
	COMMON_DEC void set_personality(const pub::AI::Personality& personality);
	COMMON_DEC void set_ship_up_direction(const Vector& up);
	COMMON_DEC void set_state_graph(int id, bool reset);
	COMMON_DEC void set_turn_sensitivity(float sensitivity);
	COMMON_DEC void set_user_turning_input_state(bool state);
	COMMON_DEC void submit_camera_up(const Vector& up);

	// Keeps the object database and hands it to every behaviour.
	void connect(IObjDB* objects);

	// The player's input for the current behaviour of a player's ship.
	COMMON_DEC void update_current_behavior_afterburner(bool on);
	COMMON_DEC void update_current_behavior_auto_avoidance(bool on);
	COMMON_DEC void update_current_behavior_auto_level(bool on);
	COMMON_DEC void update_current_behavior_brake_reverse(bool on);
	COMMON_DEC void update_current_behavior_cruise(bool on);
	COMMON_DEC void update_current_behavior_direction(const Vector& dir);
	COMMON_DEC void update_current_behavior_engage_engine(bool on);
	COMMON_DEC void update_current_behavior_slide_strafe_burst(StrafeDir dir);
	COMMON_DEC void update_current_behavior_throttle(float throttle);
	COMMON_DEC void update_level_camera(bool on);

	// The content callback's tether_object_event; true when the callback
	// got it.
	bool pace_event(unsigned int ship, unsigned int object, int what, const Vector& pos);
	void set_behavior_result(int behavior, int result);

	// The content callback's answer (false without a callback); 'reason'
	// and 'type' are its FleeReason / FleeDestinationType.
	bool request_flee_destination(unsigned int ship, int reason, int& type, Vector& pos, unsigned int& obj,
		float& range);
	float get_turn_sensitivity();

	// The leader's formation followers.
	void notify_followers(IObjRW* leader, int event, float delay);

	// While the camera is levelled (and with 'force' when the ship's j axis
	// is more than 45 degrees off the vertical) the ship's up direction is
	// set to (0, 1, 0).
	void level_ship_up(bool force);

	// Clears every slot that holds the callback.
	void remove_directive_callback(pub::AI::DirectiveCallback* callback);

	IBehaviorManager(IObjRW* ship);
	~IBehaviorManager();

	// The content callback's follow_event / lead_object_event while the
	// current behaviour is the follow / the lead one and the pilot is not
	// fighting; true when the callback got it. 'status' is the callback's
	// FollowStatusType.
	bool follow_event(unsigned int ship, unsigned int leader, int status, float distance);
	bool lead_object_event(unsigned int ship, unsigned int object, int progress, float distance, const Vector& pos);
	void update(float dt);

	// Makes 'behavior' the current one, with the directive's op; false when
	// the directive was refused or a player's maneuver is disabled / locked.
	bool set_behavior(int behavior, bool force, const pub::AI::BaseOp* op);

	// Sends the delayed notifications whose time ran out.
	void update_events(float dt);

	// One follower.
	void notify_object(IObjRW* obj, int event, float delay);
	void check_directive_result();

	// A delayed formation notification.
	struct FollowerEvent
	{
		FollowerEvent()
		{
			leader = nullptr;
			object = nullptr;
			delay = 0.0f;
		}

		int type;					// 0: notify_followers (leader), 1: notify_object (object)
		Watcher<IObjRW> leader;
		Watcher<IObjRW> object;
		int event;
		float delay;
	};

	// What get_docking_port answers (a player's ship).
	struct DockingPort
	{
		DockingPort() : steerable(true), valid(false), kind(0)
		{
		}

		void reset()
		{
			steerable = true;
			valid = false;
			kind = 0;
		}

		bool steerable;				// the current behaviour lets the player steer (true in free flight)
		bool valid;
		int kind;					// 1, 2: the target's type has bit 0x80
	};

	// One behaviour the weighted choice of update can pick.
	struct Candidate
	{
		float weight;
		int behavior;
	};

	const IStateGraph* stateGraph;
	SystemManager* sys;							// the pilot (PilotState in Common.dll's own code)
	PathfindManager* pathfindManager;
	Candidate candidates[21];
	unsigned int disabledManeuvers;				// bit (2 << id): the player's maneuver id is disabled
	bool maneuversLocked;
	int behaviorID;								// the current behaviour
	IDirectiveInfo directive;
	float evaluate_time;						// the behaviours are evaluated every EVALUATE_INTERVAL
	float update_time;							// the time step the current behaviour is updated with
	bool update_now;							// set by the player's input
	float time;									// since the manager was made
	float target_time;							// the target choice is renewed every target_period
	float target_period;
	unsigned int in_sights;						// the target last reported to ship_in_sights_event
	IObjDB* db;
	Watcher<IObjRW> owner;						// the ship
	bool scan_state;							// the last scan_state_change sent
	bool levelCamera;
	pub::AI::DirectiveCallback* directiveCallbacks[5];
	pub::AI::ContentCallback* contentCallback;
	int creationType;							// the content callback's get_creation_type
	int behavior_result;						// set_behavior_result (0 at first)
	int result_behavior;						// set_behavior_result (-1 at first)
	int default_behavior;						// 6, for a player's ship 19
	Vector direction;							// the last update_current_behavior_direction
	bool unknown130;							// cleared where the ship's up direction is set
	Vector shipUp;
	Vector cameraUp;
	int unknown14C;
	bool userTurningInput;
	IBehaviorCameraMode cameraMode;
	std::list<FollowerEvent> events;				// the delayed notifications
	float turn_sensitivity;						// 1 - set_turn_sensitivity's clamped argument
	DockingPort port;
	bool stopped;								// event 7 for the ship itself: update does nothing more
	Behavior* behaviors[21];					// one per behaviour type
	bool targeting : 1;							// the target choice runs (not for a player's ship)
};

#endif // IBEHAVIORMANAGER_H
