#pragma once

#ifndef LANCER_INTERFACE_BUTTONMOVER_H
#define LANCER_INTERFACE_BUTTONMOVER_H

#include <vector>

#include <x86math/3dMath.h>

/*
 * Interface/ButtonMover.h
 *
 * Two animators of interface controls, mixed into the windows that animate
 * their buttons (the nav bar, the neural net's main buttons and map, the
 * mission log, the HUD's status and target windows). Begin clears the list
 * and starts the clock, Add puts a control on it, Update (every frame)
 * interpolates and sets each control's offset / scale until the duration is
 * reached, then calls the Done hook. The windows override the hooks (the
 * Apply hooks: true when the window placed / scaled the control itself).
 */

struct WinControl;

class ButtonMover
{
public:
	// A control moved from one offset to another.
	struct Move
	{
		Move(WinControl* window, const Vector& from, const Vector& to) : from(from), to(to), window(window)
		{
		}

		Vector from;
		Vector to;
		WinControl* window;
	};

	ButtonMover();

	// The animation ended.
	virtual void MoveDone()
	{
	}

	// True: the window placed the control itself.
	virtual bool ApplyMove(WinControl* window, const Vector& offset)
	{
		return false;
	}

	void Add(WinControl* window, const Vector& from, const Vector& to);
	void Begin(float duration);					// (the list cleared)
	void Update();
	bool IsActive() const;
	void Finish();								// each control put at its end

	std::vector<Move> moves;
	float elapsed;
	bool moving;								// a move is under way
	float duration;
};

class ButtonScaler
{
public:
	// A control scaled from one factor to another.
	struct Scale
	{
		Scale(WinControl* window, float from, float to) : from(from), to(to), window(window)
		{
		}

		float from;
		float to;
		WinControl* window;
	};

	ButtonScaler();

	// The animation ended.
	virtual void ScaleDone()
	{
	}

	// True: the window scaled the control itself.
	virtual bool ApplyScale(WinControl* window, const float& scale)
	{
		return false;
	}

	void Add(WinControl* window, float from, float to);
	void Begin(float duration);					// (the list cleared)
	void Update();								// eased: 1 - (cos(t * PI) + 1) / 2
	bool IsActive() const;

	std::vector<Scale> scales;
	float elapsed;
	bool scaling;								// a scaling is under way
	float duration;
};

#endif // LANCER_INTERFACE_BUTTONMOVER_H
