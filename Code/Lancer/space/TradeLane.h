#pragma once

#ifndef LANCER_SPACE_TRADELANE_H
#define LANCER_SPACE_TRADELANE_H

/*
 * space/TradeLane.h
 *
 * The trade lanes of the system on the client: the ships travelling a lane
 * between two of its rings, their effects (enter, travel, the splash at the
 * ring ahead, exit, disrupt; the player's tunnel around the camera) and the
 * rings' active effects, faded with the camera's distance. A lane is made
 * when a ship enters it and kept for reuse when the last ship leaves.
 */

struct GameObject;
struct ICamera;
struct Solar;

// What a ship's behaviour manager hears of the ship going into a trade lane
// (GOTRADELANE) or out of it (STOPTRADELANE): IBehaviorManager::Message of
// the type BEHAVIOR_EVENT_TRADELANE, its data a TradelaneEvent.
const int BEHAVIOR_EVENT_TRADELANE = 4;

struct TradelaneEvent
{
	bool enter = false;					// into the lane
	bool exitLane = false;				// never set here (Common: the leader leaves its lane early)
	bool instant = false;				// (enter) the lane starts the ship at full speed (XGoTradelane::instant)
	float position = 0.0f;				// never set here (go_tradelane's last argument; never read)
	unsigned int unknown08 = 0;
	unsigned int ship = 0;
	unsigned int ring1 = 0;
	unsigned int ring2 = 0;				// 0 out of the lane
};

// Each frame: the ships moved along their lanes, the effects updated (the
// camera is not used).
void Tradelane_Update(float dt, ICamera* camera);

// (The system left) every lane let go, the free ones deleted.
void Tradelane_ReleaseAll();

// (GOTRADELANE) the ship going along the lane from ring1 to ring2 (the next
// ring either way; entered: it starts in ring2's lane, already entered).
// False if the rings are not next to each other.
bool Tradelane_StartTravel(GameObject* ring1, GameObject* ring2, GameObject* ship, bool entered);

// (STOPTRADELANE) the ship out of its lane.
void Tradelane_StopTravel(GameObject* ship);

// (ACTIVATEOBJECT on a ring) activate: the ship goes into the ring's lane
// its way; else out of it.
void Tradelane_ActivateRing(Solar* ring, unsigned int shipID, unsigned char activate);

// (The ring's state event) the ring switched on / off: its halves, its
// effects and both of its lanes. Whether it is on.
bool Tradelane_SetRingState(Solar* ring, unsigned char state);

#endif // LANCER_SPACE_TRADELANE_H
