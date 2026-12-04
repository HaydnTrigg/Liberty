#pragma once

#ifndef SPLINEPATH_H
#define SPLINEPATH_H

#include <DACOM.h>

#include <x86math/3dMath.h>		// Vector, Quaternion, Transform

/*
 * SplinePath.h
 *
 * The interfaces of the motion path components of thorn.dll: paths that a
 * script moves its entities along (the MOTION_PATH entities, see
 * ThornInterface.h). Two components implement all three interfaces; both are
 * aggregatable and are created with an AGGDESC naming them:
 *
 *	"CV_CRSplinePath"				a Catmull-Rom spline through control
 *									points; the orientation follows the
 *									direction of the path
 *	"CV_CROrientationSplinePath"	the same with an orientation at every
 *									control point
 *
 * The interfaces are not part of the Conquest tree. The slot order and the
 * argument lists are those of the shipped DLL; the method names are not known
 * and follow what the methods do.
 */

//
// A Catmull-Rom spline through control points: what the path is made from.
// The script reader gives the "control_pts" of a path to set_control_points().
//
#define IID_ICRSpline DACOM_MAKE_IID("ICRSpline")
struct ICRSpline : public IDAComponent
{
	DEFMETHOD(set_control_point)(U32 index, const Vector& point) = 0;
	// replaces the spline (the points are copied)
	DEFMETHOD(set_control_points)(Vector* points, U32 num) = 0;
	DEFMETHOD_(U32, get_num_control_points)(void) = 0;
	DEFMETHOD(get_control_point)(U32 index, Vector& point) = 0;
	// where on the path (0 .. 1) the control point is
	DEFMETHOD(get_control_point_param)(U32 index, SINGLE& t) = 0;
	// a closed path has one control point more: the first one again
	DEFMETHOD(set_closed)(bool closed) = 0;
	DEFMETHOD_(bool, is_closed)(void) = 0;

	// The next six are GR_NOT_IMPLEMENTED in "CV_CRSplinePath":
	DEFMETHOD(set_control_point_orientation)(U32 index, const Quaternion& orientation) = 0;
	// one orientation for every control point there is
	DEFMETHOD(set_control_point_orientations)(Quaternion* orientations, U32 num) = 0;
	DEFMETHOD(get_control_point_orientation)(U32 index, Quaternion& orientation) = 0;
	DEFMETHOD(set_control_point_transform)(U32 index, const Transform& transform) = 0;
	// replaces the spline
	DEFMETHOD(set_control_point_transforms)(Transform* transforms, U32 num) = 0;
	DEFMETHOD(get_control_point_transform)(U32 index, Transform& transform) = 0;
};

//
// A path to move something along; t runs from 0 to 1 over the whole path at
// constant speed.
//
#define IID_IMotionPath DACOM_MAKE_IID("IMotionPath")
struct IMotionPath : public IDAComponent
{
	// position and orientation at t. ("CV_CRSplinePath" derives the orientation
	// from the direction of the path and the orientation that 'transform'
	// holds when it comes in.)
	DEFMETHOD(get_transform)(SINGLE t, Transform& transform) = 0;
	DEFMETHOD(get_position)(SINGLE t, Vector& position) = 0;
	DEFMETHOD(get_orientation)(SINGLE t, Quaternion& orientation) = 0;
	DEFMETHOD(get_tangent)(SINGLE t, Vector& tangent) = 0;
	DEFMETHOD(get_length)(SINGLE& length) = 0;
};

//
// An object that can be written to and read from a string.
// The script reader gives the "path_data" of a path to from_string().
//
#define IID_IPersistString DACOM_MAKE_IID("IPersistString")
struct IPersistString : public IDAComponent
{
	DEFMETHOD(from_string)(const char* string) = 0;
	// fails if the buffer is smaller than get_string_size()
	DEFMETHOD(to_string)(char* buffer, U32 size) = 0;
	DEFMETHOD_(U32, get_string_size)(void) = 0;
};

#define CLSID_CRSplinePath				"CV_CRSplinePath"
#define CLSID_CROrientationSplinePath	"CV_CROrientationSplinePath"

#endif // SPLINEPATH_H
