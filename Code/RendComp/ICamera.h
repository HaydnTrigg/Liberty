#pragma once

#ifndef ICAMERA_H
#define ICAMERA_H

#include <DACOM.h>

/*
 * ICamera.h
 *
 * The camera interface as the render components of rendcomp.dll call it; the
 * application's cameras implement it.
 *
 * Ported from Conquest's <ICamera.h> and reconciled against the vtable offsets
 * the shipped rendcomp.dll calls through. Against the Conquest interface,
 * get_transform became get_orientation, get_look_pos is gone and
 * get_inverse_transform returns a reference.
 */

class Vector;
class Matrix;
class Transform;

//--------------------------------------------------------------------------//
// vis_state
//--------------------------------------------------------------------------//

// The order matters: the states increase from invisible to fully visible.
typedef enum vis_state
{
	VS_UNKNOWN,
	VS_NOT_VISIBLE,
	VS_SUB_PIXEL,			// smaller than one pixel
	VS_PARTIALLY_VISIBLE,
	VS_FULLY_VISIBLE,
	VS_END = 0x7FFFFFFF
} vis_state;

//--------------------------------------------------------------------------//
// ICamera
//--------------------------------------------------------------------------//

struct ViewRect;

struct DACOM_NO_VTABLE ICamera : public IDAComponent
{
	// Camera position and orientation in world space.
	DEFMETHOD_(const Vector&, get_position)(void) const = 0;
	DEFMETHOD_(const Matrix&, get_orientation)(void) const = 0;

	// The pane (viewport rectangle) the camera renders into.
	DEFMETHOD_(const ViewRect*, get_pane)(void) const = 0;

	// Field of view, in degrees.
	DEFMETHOD_(SINGLE, get_fovx)(void) const = 0;
	DEFMETHOD_(SINGLE, get_fovy)(void) const = 0;

	DEFMETHOD_(SINGLE, get_znear)(void) const = 0;
	DEFMETHOD_(SINGLE, get_zfar)(void) const = 0;

	DEFMETHOD_(SINGLE, get_aspect)(void) const = 0;

	// Horizontal / vertical projection constants.
	DEFMETHOD_(SINGLE, get_hpc)(void) const = 0;
	DEFMETHOD_(SINGLE, get_vpc)(void) const = 0;

	DEFMETHOD_(bool, point_to_screen)(float& screen_x, float& screen_y, float& depth, const Vector& world_vector) const = 0;
	DEFMETHOD_(float, screen_to_point)(Vector& world_vector, float screen_x, float screen_y) const = 0;

	// view_pos is in view (camera) space.
	DEFMETHOD_(vis_state, object_visibility)(const Vector& view_pos, float radius) const = 0;

	// World-to-view transform.
	DEFMETHOD_(const Transform&, get_inverse_transform)(void) const = 0;
};

#endif // ICAMERA_H
