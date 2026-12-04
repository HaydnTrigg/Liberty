#pragma once

#ifndef THORNUTIL_H
#define THORNUTIL_H

#include "ThornInterface.h"

/*
 * ThornUtil.h
 *
 * Helpers shared by the script reader and the entity / event classes of
 * thorn.dll. Private to the library.
 */

// Builds the orientation whose 'front' axis points along 'direction' and whose
// 'up' axis points as close to the up axis of the scene as that allows.
// scene_front / scene_up may be NULL or K_AXIS_UNDEFINED: the scene is then
// taken to have Y up and Z front.
void compute_orientation(Matrix& orientation, const Vector& direction, U32 front, U32 up, const Axis* scene_front, const Axis* scene_up);

// Turns the light properties of a script into the description of a D3D light.
void compute_d3d_light(const ThornLightProperties* props, D3DLIGHT8* light);

#endif // THORNUTIL_H
