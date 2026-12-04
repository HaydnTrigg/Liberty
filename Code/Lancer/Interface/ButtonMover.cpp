#include <math.h>

#include <DALib/DALib.h>
#include <x86math/3dMath.h>

#include "cmn/Timing.h"
#include "Interface/ButtonMover.h"
#include "Interface/WinControl.h"

/*
 * Interface/ButtonMover.cpp
 *
 * The interface's two control animators: ButtonMover moves controls from
 * one offset to another (linearly, WIN_SET_OFFSET), ButtonScaler scales
 * their engine instances from one factor to another (eased with a half
 * cosine; the instance's transform set to the scale at its position).
 */

ButtonMover::ButtonMover()
{
	moving = false;
}

void ButtonMover::Add(WinControl* window, const Vector& from, const Vector& to)
{
	moves.push_back(Move(window, from, to));
}

void ButtonMover::Begin(float duration)
{
	this->duration = duration;
	moving = true;
	elapsed = 0.0f;
	moves.clear();
}

// Each control moved to its offset at the elapsed part of the duration.
void ButtonMover::Update()
{
	if (!moving)
		return;

	elapsed = static_cast<float>(elapsed + Timing_GetDelta());
	if (elapsed >= duration)
	{
		elapsed = duration;
		moving = false;
	}

	float t = elapsed / duration;
	for (Move& move : moves)
	{
		Vector offset = move.from + (move.to - move.from) * t;
		if (!ApplyMove(move.window, offset))
			move.window->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
	}

	if (!moving)
		MoveDone();
}

bool ButtonMover::IsActive() const
{
	return moving;
}

// The animation cut short: each control put at its end offset.
void ButtonMover::Finish()
{
	if (!moving)
		return;

	moving = false;
	for (Move& move : moves)
	{
		Vector offset = move.to;
		if (!ApplyMove(move.window, offset))
			move.window->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
	}
	MoveDone();
}

ButtonScaler::ButtonScaler()
{
	scaling = false;
}

void ButtonScaler::Add(WinControl* window, float from, float to)
{
	scales.push_back(Scale(window, from, to));
}

void ButtonScaler::Begin(float duration)
{
	this->duration = duration;
	scaling = true;
	elapsed = 0.0f;
	scales.clear();
}

// Each control's instance scaled (eased) at its position.
void ButtonScaler::Update()
{
	if (!scaling)
		return;

	elapsed = static_cast<float>(elapsed + Timing_GetDelta());
	if (elapsed >= duration)
	{
		elapsed = duration;
		scaling = false;
	}

	float t = 1.0f - (cosf(elapsed / duration * PI) + 1.0f) * 0.5f;
	for (Scale& scale : scales)
	{
		float value = scale.from + (scale.to - scale.from) * t;
		if (scale.window != nullptr && !ApplyScale(scale.window, value))
		{
			INSTANCE_INDEX instance = scale.window->object.instance;
			Transform transform;
			transform.set_position(DALib::Engine->get_transform(instance).get_position());
			transform.scale(value);
			DALib::Engine->set_transform(instance, transform);
			DALib::Engine->update_instance(instance, 0, 0);
		}
	}

	if (!scaling)
		ScaleDone();
}

bool ButtonScaler::IsActive() const
{
	return scaling;
}
