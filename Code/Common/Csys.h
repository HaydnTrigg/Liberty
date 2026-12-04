#pragma once

#ifndef CSYS_H
#define CSYS_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * Csys.h
 *
 * A coordinate system: a position and an orientation (0x30 bytes). The
 * conversions into and out of another frame and the inverse are Common.dll's;
 * the rest is inline. Csys is passed by value through many exports.
 */

class COMMON_DEC Csys
{
public:
	Csys()
	{
	}

	Csys get_inverse() const;

	void set_identity()
	{
		pos = Vector(0.0f, 0.0f, 0.0f);
		orient.set_identity();
	}

	void init(const Vector& position, const Matrix& orientation)
	{
		pos = position;
		orient = orientation;
	}

	Transform get_transform() const
	{
		return Transform(orient, pos);
	}

	void set_transform(const Transform& transform)
	{
		pos = transform.translation;
		orient = transform;
	}

	// This frame's coordinates of something given in 'frame' (from), and
	// the reverse (to).
	Csys trans_from_frame(const Csys& frame) const;
	Matrix trans_from_frame(const Matrix& orientation) const;
	Vector trans_from_frame(const Vector& position) const;
	Csys trans_to_frame(const Csys& frame) const;
	Matrix trans_to_frame(const Matrix& orientation) const;
	Vector trans_to_frame(const Vector& position) const;

	Vector pos;
	Matrix orient;
};

// 'b' placed in the frame 'a'.
COMMON_DEC Csys operator*(const Csys& a, const Csys& b);

// How far apart two coordinate systems are.
COMMON_DEC float Csys_error(const Csys& a, const Csys& b);
COMMON_DEC Csys Csys_identity();
COMMON_DEC Csys Csys_init(const Vector& position, const Matrix& orientation);

// Between 'a' (0) and 'b' (1).
COMMON_DEC Csys Csys_interpolate(Csys a, Csys b, float t);

// The coordinate system of an engine instance (DALib's engine).
COMMON_DEC Csys DALib_Engine_get_csys(INSTANCE_INDEX instance);
COMMON_DEC void DALib_Engine_set_csys(INSTANCE_INDEX instance, const Csys& csys);

#endif // CSYS_H
