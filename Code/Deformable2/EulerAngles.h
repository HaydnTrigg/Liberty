#pragma once

#ifndef EULERANGLES_H
#define EULERANGLES_H

#include <float.h>
#include <math.h>

#include <x86math/Matrix.h>

/*
 * EulerAngles.h
 *
 * Conversion between rotation matrices and Euler angles, for the joint limits
 * of the IK aims (deformIK.cpp). Conquest's defcomp/EulerAngles.h.
 *
 * All the following code is for XEDS (Rx * Ry * Rz * ?)
 */

//
// 'negate' gives the other solution: the angles that lead to the same matrix
// with cos(y) < 0.
//
inline void EulerAnglesFromMatrix(float& x, float& y, float& z, const Matrix& R, bool negate = false)
{
	const Vector i = R.get_i();
	const Vector j = R.get_j();
	const Vector k = R.get_k();

// CY is magnitude of i projected onto x-y plane.
	float cy = sqrt(i.x * i.x + i.y * i.y);

	if (cy > 16 * FLT_EPSILON)
	{
	// i is not parallel to (global) z-axis.
		if (negate)
		{
			float sin0 = j.z;	// use j and k z-components to determine angle about i.
			float cos0 = -k.z;
			x = atan2(sin0, cos0);

			float sin1 = -i.z;
			float cos1 = -cy;
			y = atan2(sin1, cos1);

			float sin2 = i.y;
			float cos2 = -i.x;
			z = atan2(sin2, cos2);
		}
		else
		{
			float sin0 = j.z;	// use j and k z-components to determine angle about i.
			float cos0 = k.z;
			x = atan2(sin0, cos0);

			float sin1 = -i.z;
			float cos1 = cy;
			y = atan2(sin1, cos1);

			float sin2 = i.y;
			float cos2 = i.x;
			z = atan2(sin2, cos2);
		}
	}
	else
	{
	// i is parallel to global z-axis.
		if (negate)
		{
			x = atan2(k.y, -j.y);
			y = atan2(i.z, -cy);
			z = 0;
		}
		else
		{
			x = atan2(-k.y, j.y);
			y = atan2(-i.z, cy);
			z = 0;
		}
	}
}

inline void MatrixFromEulerAngles(Matrix& R, float x, float y, float z)
{
	double sinx = sin(x);
	double cosx = cos(x);
	double siny = sin(y);
	double cosy = cos(y);
	double sinz = sin(z);
	double cosz = cos(z);

	float sysx = siny * sinx;
	float cxsz = cosx * sinz;
	float cxcz = cosx * cosz;

	R.d[0][0] = cosy * cosz;
	R.d[0][1] = sysx * cosz - cxsz;
	R.d[0][2] = siny * cxcz + sinx * sinz;

	R.d[1][0] = cosy * sinz;
	R.d[1][1] = sysx * sinz + cxcz;
	R.d[1][2] = siny * cxsz - sinx * cosz;

	R.d[2][0] = -siny;
	R.d[2][1] = cosy * sinx;
	R.d[2][2] = cosy * cosx;
}

#endif // EULERANGLES_H
