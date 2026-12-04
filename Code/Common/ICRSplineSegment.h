#pragma once

#ifndef ICRSPLINESEGMENT_H
#define ICRSPLINESEGMENT_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * ICRSplineSegment.h
 *
 * A Catmull-Rom spline segment through four control points (the docking
 * path of a ship): points and tangents along it, its length, and the
 * parameter of the point nearest a position. operator= is the implicit one.
 */

struct COMMON_DEC ICRSplineSegment
{
	ICRSplineSegment();

	// Sums the length in 'steps' pieces.
	void calculate_arclength();

	Vector calculate_spline_tangent(float t);
	Vector calculate_spline_vector(float t);
	float get_spline_length();
	float get_t_from_point(const Vector& point, float t, float step);

	Vector points[4];					// the control points
	float length;						// calculate_arclength
	unsigned int steps;					// 20
	unsigned int unknown38;
	unsigned int unknown3C;
};

#endif // ICRSPLINESEGMENT_H
