#pragma once

#ifndef THRUSTMANAGER_H
#define THRUSTMANAGER_H

#include <x86math/3dMath.h>

#include "Common.h"
#include "IObjInspect.h"

/*
 * ThrustManager.h
 *
 * The engines of an AI pilot (part of its PilotState): throttle, axis
 * throttle and nudge, strafing, afterburner, cruise and auto-levelling, each
 * handed to the ship only when it changes. Only engage_cruise is exported;
 * the other members are Common.dll's (the pilot's code).
 */

struct PilotState;

class ThrustManager
{
public:
	COMMON_DEC void engage_cruise(bool on);

	ThrustManager()
	{
		state = nullptr;
	}

	bool init(PilotState* pilot);
	void update();

	// 'throttle' up to max_throttle.
	bool set_throttle(float throttle, int type);
	void set_axis_throttle(const Vector& throttle);
	void set_nudge_vec(const Vector& nudge);

	// Turns the ship's nudge towards 'nudge' (in the ship's frame) by
	// 'scale'.
	void ramp_nudge_vec(const Vector& nudge, float scale);
	void set_strafe_dir(StrafeDir dir);

	// Not while cruising.
	void engage_afterburner(bool on);

	// Turns the equipment of class 0x20000 on or off.
	void set_engine(bool on);
	bool get_level_status();
	void set_auto_level(bool on);
	bool get_auto_avoidance();
	void set_auto_avoidance(bool on);

	PilotState* state;
	float max_throttle;
	Vector axis_throttle;			// the last set_axis_throttle
	bool cruise_on;					// the last cruise toggle
	bool cruise_allowed;			// the path finder's answer, each frame
	bool engine_on;					// the last set_engine
	bool auto_level;				// get_level_status
	bool auto_avoidance;			// false for a player's ship
	unsigned char unknown19[3];
};

#endif // THRUSTMANAGER_H
