#pragma once

#ifndef LANCER_SPACE_SUBOBJECTFLASH_H
#define LANCER_SPACE_SUBOBJECTFLASH_H

#include <x86math/3dMath.h>

#include "cmn/RGBA.h"

/*
 * space/SubObjectFlash.h
 *
 * The flash of a target's sub-object: when another sub-object is aimed at,
 * the target window flashes a frame of rings around it for a moment.
 */

struct ICamera;

struct SubObjectFlash
{
	SubObjectFlash();

	// The flash moved on; a new sub-object starts it again.
	void update(float dt, unsigned short subObj);

	// A ring of the flash.
	void draw_ring(const Vector& position, float size);

	void draw(ICamera* camera, Vector& position);

	// The colour with each byte times the factor (clamped).
	RGBA get_color(float factor) const;

	unsigned short subObj;			// SUBOBJ_ID_NONE: none
	float time;						// the flash's time left
	float duration;					// (0.6)
	float baseSize;					// the frame's half size at the end of the flash, in pixels (16)
	float unknown10;				// (32)
	float cornerSize;				// a corner square's half side, as a share of the size (2.5 / 11)
	float triangleWidth;			// half a side triangle's base, as a share of the size (3 / 11)
	float triangleDepth;			// half a side triangle's depth, as a share of the size (4 / 11)
	RGBA color;						// (red)
};

#endif // LANCER_SPACE_SUBOBJECTFLASH_H
