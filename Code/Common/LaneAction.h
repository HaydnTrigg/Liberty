#pragma once

#ifndef LANEACTION_H
#define LANEACTION_H

#include <x86math/3dMath.h>

#include "BaseWatcher.h"
#include "IAction.h"
#include "IObjRW.h"
#include "PhySys.h"

/*
 * LaneAction.h
 *
 * Private to Common.dll: carrying a ship through a trade lane.
 *
 * CShip::go_tradelane adds a LaneAction to the ship's ActionDB (IAction's
 * operator new); stop_tradelane, get_tradelane_entrance_ring / _exit_ring
 * and request_exit_tradelane find it by its id. As a physics controller of
 * the ship's core it moves the ship from ring to ring.
 */

struct IObjDB;

// Where an object at 'self' enters the trade lane at 'ring' (the system's
// object database finds the neighbours): the neighbouring ring 'start' (the
// ring after it in the lane's direction when start is null or not
// reachable), the position of the lane hardpoint and the direction to start.
// Returns 0, -4 (no object / ring, no direction, no neighbouring ring) or -5
// (no hardpoint).
int get_lane_start(const IObjInspect* self, const IObjInspect* ring, const IObjInspect*& start, Vector& pos,
	Vector& dir, IObjDB* db);

class LaneAction : public PhySys::Controller, public IAction
{
public:
	// A ring of the lane and the hardpoint the ship passes it at.
	struct Ring
	{
		const IObjInspect* ring;
		Transform hardpoint;	// HpRightLane, turned round when the lane is flown backwards
	};

	enum State
	{
		FINISHED,
		ACCELERATING,			// entering at the ship's speed
		CRUISING,				// at LANE_SPEED
		ARRIVING,				// slowing down towards the last ring
		LEAVING,				// slowing down off the lane
		LEFT,
	};

	LaneAction(const IObjInspect* entrance_ring, const IObjInspect* second_ring, IObjRW* obj, bool instant,
		float position);

	virtual const char* get_id() const;

	virtual bool update(float)
	{
		return state != FINISHED;
	}

	void request_exit();
	unsigned int get_entrance_ring();
	unsigned int get_exit_ring();
	void finish(bool stopped);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

	bool start();
	void get_ring(const IObjInspect* ring, Ring& info);
	bool advance(const Ring& from, const Ring& to, float& progress, Transform& out);

public:
	Watcher<IObjRW> ship;
	const IObjInspect* entrance;	// get_entrance_ring
	const IObjInspect* second;		// the ring after the entrance (its id gives the direction)
	Ring current;					// the ring passed last (get_exit_ring)
	Ring next;						// the ring ahead (null: the lane ends)
	int state;						// State
	bool disrupted;					// request_exit, a damaged ring: the ship turns off the lane
	bool unknown95;
	bool forward;					// the direction through the rings
	bool instant;					// start at LANE_SPEED
	float position;					// the constructor's last argument (go_tradelane's); never read
	Transform xform;				// where the ship is put (beam_object)
	Vector lanePos;					// the position on the lane (xform's without the formation offset)
	Quaternion startOrient;			// the ship's orientation when it entered
	float time;						// seconds since the start
	float speed;					// fraction of LANE_SPEED
	float minSpeed;					// the fraction the ship enters / leaves with
	float exitSpeed;				// the fraction when it began to leave
	bool unknownF8;
};

#endif // LANEACTION_H
