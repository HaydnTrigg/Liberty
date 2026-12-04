#include <math.h>

#include <initializer_list>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <x86math/3dMath.h>

#include "Csys.h"

/*
 * Csys.cpp
 *
 * A coordinate system (a position and an orientation): the frame
 * conversions, the inverse, the interpolation and the engine instances'.
 */

Vector Csys::trans_from_frame(const Vector& position) const
{
	return orient * position + pos;
}

Matrix Csys::trans_from_frame(const Matrix& orientation) const
{
	return orient * orientation;
}

Csys Csys::trans_from_frame(const Csys& frame) const
{
	Csys result;
	result.pos = orient * frame.pos + pos;
	result.orient = orient * frame.orient;
	return result;
}

Vector Csys::trans_to_frame(const Vector& position) const
{
	return transpose_mul(orient, position - pos);
}

Matrix Csys::trans_to_frame(const Matrix& orientation) const
{
	return orient.get_transpose() * orientation;
}

Csys Csys::trans_to_frame(const Csys& frame) const
{
	Csys result;
	result.pos = transpose_mul(orient, frame.pos - pos);
	result.orient = orient.get_transpose() * frame.orient;
	return result;
}

Csys Csys::get_inverse() const
{
	Csys result;
	result.pos = -transpose_mul(orient, pos);
	result.orient = orient.get_transpose();
	return result;
}

Csys operator*(const Csys& a, const Csys& b)
{
	return a.trans_from_frame(b);
}

Csys Csys_identity()
{
	Csys csys;
	csys.set_identity();
	return csys;
}

Csys Csys_init(const Vector& position, const Matrix& orientation)
{
	Csys csys;
	csys.init(position, orientation);
	return csys;
}

Csys DALib_Engine_get_csys(INSTANCE_INDEX instance)
{
	Csys csys;
	csys.set_transform(DALib::Engine->get_transform(instance));
	return csys;
}

void DALib_Engine_set_csys(INSTANCE_INDEX instance, const Csys& csys)
{
	DALib::Engine->set_transform(instance, csys.get_transform());
}

// The position linearly, the orientation by quaternion slerp.
Csys Csys_interpolate(Csys a, Csys b, float t)
{
	Csys result;
	result.pos = (b.pos - a.pos) * t + a.pos;
	result.orient = Matrix(slerp(Quaternion(a.orient), Quaternion(b.orient), t));
	return result;
}

// The largest difference of the twelve components (the position, then the
// orientation's axes).
float Csys_error(const Csys& a, const Csys& b)
{
	const Vector differences[4] =
	{
		a.pos - b.pos,
		a.orient.get_i() - b.orient.get_i(),
		a.orient.get_j() - b.orient.get_j(),
		a.orient.get_k() - b.orient.get_k(),
	};

	float error = 0.0f;
	for (const Vector& difference : differences)
	{
		for (float component : { difference.x, difference.y, difference.z })
		{
			if (fabsf(component) > error)
			{
				error = fabsf(component);
			}
		}
	}
	return error;
}
