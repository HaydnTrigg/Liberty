#include "ICRSplineSegment.h"

/*
 * ICRSplineSegment.cpp
 *
 * A Catmull-Rom spline segment: from points[1] (t = 0) to points[2]
 * (t = 1); points[0] and points[3] shape the ends.
 */

ICRSplineSegment::ICRSplineSegment()
{
	steps = 20;
}

Vector ICRSplineSegment::calculate_spline_vector(float t)
{
	const float t2 = t * t;
	const float t3 = t2 * t;
	return 0.5f * ((-points[0] + 3.0f * points[1] - 3.0f * points[2] + points[3]) * t3
		+ (2.0f * points[0] - 5.0f * points[1] + 4.0f * points[2] - points[3]) * t2
		+ (-points[0] + points[2]) * t
		+ 2.0f * points[1]);
}

// The direction of the spline at t (a central difference).
Vector ICRSplineSegment::calculate_spline_tangent(float t)
{
	const Vector before = calculate_spline_vector(t - 0.001f);
	const Vector after = calculate_spline_vector(t + 0.001f);
	Vector tangent = after - before;
	tangent.normalize();
	return tangent;
}

// The distances between steps + 1 points (points[0], then the spline at
// i / steps), each scaled by 1 / steps.
void ICRSplineSegment::calculate_arclength()
{
	length = 0.0f;
	Vector last = points[0];
	const float step = 1.0f / steps;

	for (unsigned int i = 1; i <= steps; i++)
	{
		const Vector point = calculate_spline_vector(i * step);
		length += (point - last).magnitude() * step;
		last = point;
	}
}

// The length of the polygon through 'steps' points of the spline, from
// points[1]. (The shipped code divided i / steps as integers, so every point
// but the last was the one at t = 0: the length of the chord.)
float ICRSplineSegment::get_spline_length()
{
	float result = 0.0f;
	Vector last = points[1];

	for (unsigned int i = 1; i <= steps; i++)
	{
		const Vector point = calculate_spline_vector(static_cast<float>(i) / steps);
		result += (point - last).magnitude();
		last = point;
	}
	return result;
}

// Walks from t in steps of 'step' while the spline comes closer to the
// point; the last t that came closer.
float ICRSplineSegment::get_t_from_point(const Vector& point, float t, float step)
{
	float result = t;
	float best = (calculate_spline_vector(t) - point).magnitude_squared();

	while (true)
	{
		const float next = result + step;
		const float distance = (calculate_spline_vector(next) - point).magnitude_squared();
		if (distance > best)
		{
			break;
		}
		result = next;
		best = distance;
	}
	return result;
}
