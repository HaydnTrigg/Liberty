#pragma once

#ifndef BEHAVIOREVENTS_H
#define BEHAVIOREVENTS_H

/*
 * BehaviorEvents.h
 *
 * The data of the events an IBehaviorManager receives (BehaviorEvent::data)
 * as Common.dll's AI reads them. The fields whose meaning is not known are
 * named after their offset.
 */

// Event 0: damage (Surroundings::on_damage).
struct DamageEvent
{
	unsigned int system;
	unsigned int inflictor;
	unsigned int ship;				// the ship hit
	unsigned int equipType;
	unsigned int groupType;
	int type;						// 2 - 7 count
	float amount;
};

// Event 6: a missile on its way to the ship (Surroundings::add_missile).
struct MissileEvent
{
	unsigned int owner;				// the ship that launched it
	unsigned int missile;			// the missile's id
};

// Event 3: an object is gone - destroyed, or into a jump gate or hole
// (Server's BEHAVIOR_MSG_OBJECT_GONE; IBehaviorManager::receive,
// DockBehavior::notify).
struct ObjectGoneEvent
{
	unsigned int gate;				// the jump gate or hole the ship went into (0: it was destroyed)
	unsigned int gateType;			// the gate's object type (0: destroyed)
	unsigned int ship;				// the object that is gone
};

// Event 4: a ship went into a trade lane or out of it (Server's
// BEHAVIOR_MSG_TRADELANE: StarSystem::go_tradelane / stop_tradelane; the
// client's TradelaneEvent). CShip::request_exit_tradelane fills one for each
// follower (false, true, false, 0.0f, 0, its own id, 0, 0).
struct TradelaneEvent
{
	bool enter;						// into the lane (false: out of it)
	bool exitLane;					// the leader leaves its lane early: followers in it leave too
	bool instant;					// the lane is entered at full speed at once (go_tradelane's third argument)
	float position;					// go_tradelane's last argument (Content: how far before the entry ring); never read
	int unknown08;
	unsigned int ship;
	unsigned int target;			// the ring the ship entered the lane at (Server: ring1)
	int nextRing;					// the ring the leader flies to (go_tradelane's exit; Server: ring2)
};

// Event 5: a formation value for the followers of a leader.
struct FormationEvent
{
	int value;						// Formation::set_leader_dock
	unsigned int flags;				// 0x120: the event concerns the formation
	unsigned int leader;
	bool flag;
};

#endif // BEHAVIOREVENTS_H
