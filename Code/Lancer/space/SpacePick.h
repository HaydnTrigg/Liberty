#pragma once

#ifndef LANCER_SPACE_SPACEPICK_H
#define LANCER_SPACE_SPACEPICK_H

#include <x86math/3dMath.h>

/*
 * space/SpacePick.h
 *
 * The pick of space objects by a ray from the camera (space/SpacePick.cpp):
 * the first object the ray hits - not the one to ignore (the player's ship)
 * nor a part of it, not a shield part and, if asked, not a cloaked ship - as
 * its root object, with the engine instance of the part hit, the point and its
 * distance from the camera.
 */

struct CObject;
struct ICamera;

// What a ray picks.
struct PickResult
{
	PickResult() : object(nullptr), instance(-1), position(0.0f, 0.0f, 0.0f), distance(0.0f)
	{
	}

	CObject* object;					// the root object hit (null: none)
	INSTANCE_INDEX instance;						// the engine instance of the part hit
	Vector position;					// the point hit
	float distance;						// from the camera
};

// The object at a point of the screen: the ray from the camera through it.
PickResult Space_PickScreen(ICamera* camera, float x, float y, CObject* ignore, bool skipCloaked);

#endif // LANCER_SPACE_SPACEPICK_H
