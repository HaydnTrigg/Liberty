#pragma once

#ifndef IOBJAFFECT_H
#define IOBJAFFECT_H

#include <vector>

#include <x86math/3dMath.h>

#include "IObjInspect.h"

/*
 * IObjAffect.h
 *
 * The write side of the object interface (IObjRW, <Common/IObjRW.h>): what
 * the AI and the server ask an object to do. None of these functions is
 * exported, so the names are not known for certain; the order is that of
 * the vtables. The int results are 0 for done, negative for failure; the
 * last int argument of many is the client that asked (0: none), which is
 * not told about the change again.
 */

// The answer to a formation request (the enumerators are not known).
enum FORMATION_RTYPE : int
{
};

struct IObjAffect
{
	// The caller's side of request_event: the object hands it the answer;
	// false ends the request.
	struct RequestCB
	{
		virtual bool response(unsigned int type, unsigned int response, unsigned int param) = 0;
	};

	virtual int set_throttle(float throttle) = 0;
	virtual int set_axis_throttle(const Vector& throttle) = 0;
	virtual int set_nudge_vec(const Vector& nudge) = 0;
	virtual int set_strafe_dir(StrafeDir direction) = 0;
	virtual FORMATION_RTYPE set_formation_leader(IObjRW* leader) = 0;
	virtual FORMATION_RTYPE set_formation_offset(const Vector& offset) = 0;
	virtual FORMATION_RTYPE add_formation_follower(IObjRW* follower) = 0;
	virtual FORMATION_RTYPE remove_formation_follower(IObjRW* follower) = 0;
	virtual int get_formation_follower_count() = 0;
	virtual FORMATION_RTYPE set_follow_leader(IObjRW* leader) = 0;
	virtual FORMATION_RTYPE set_follow_offset(const Vector& offset) = 0;
	virtual FORMATION_RTYPE add_follow_follower(IObjRW* follower) = 0;
	virtual FORMATION_RTYPE remove_follow_follower(IObjRW* follower) = 0;

	// The target position may be null.
	virtual int fire_weapons(const unsigned short* guns, unsigned int count, const Vector* target, int client) = 0;
	virtual int jettison_cargo(unsigned short id, unsigned int count, unsigned int client) = 0;

	virtual int tractor_objects(const unsigned short& tractor, const std::vector<IObjRW*>& objects, int client) = 0;
	virtual int tractor_single(const unsigned short& tractor, IObjRW* object, int client) = 0;
	virtual int set_gun_target(const unsigned short& gun, IObjRW* target, unsigned short sub_obj, int client) = 0;
	virtual int set_target(IObjRW* target, unsigned short sub_obj, int client) = 0;
	virtual int toggle_item(const unsigned short& id, bool on, int client) = 0;
	virtual int toggle_cruise(bool on, bool disrupted, int client) = 0;
	virtual int toggle_thrusters(bool on, int client) = 0;
	virtual int use_item(unsigned short id, unsigned int count, int client) = 0;
	virtual int request_event(unsigned int type, const unsigned int& target, const unsigned int& param, unsigned int unknown,
		RequestCB* callback) = 0;
	virtual int request_cancel(unsigned int type, const unsigned int& target, unsigned int unknown) = 0;
	// instant: the ship starts at the lane's full speed (LaneAction); position:
	// how far before the entrance it starts (Content's arrivals), never read.
	virtual int go_tradelane(const IObjInspect* entrance, const IObjInspect* exit, bool instant, float position) = 0;
	virtual int stop_tradelane() = 0;
	virtual int request_dock_cancel(unsigned int target, unsigned int unknown) = 0;
	virtual int instant_dock(unsigned int target) = 0;
	virtual int send_message(unsigned int message) = 0;
};

#endif // IOBJAFFECT_H
