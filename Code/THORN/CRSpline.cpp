#include "CRSpline.h"

#include <stdlib.h>

#include <algorithm>

/*
 * CRSpline.cpp
 *
 * Catmull-Rom splines: the spline classes the motion path components of
 * SplinePath.cpp are built on. The evaluation functions are the ones "lifted
 * from Loose Cannon" (see Spline.cpp of the ROS editor DLL in the Conquest
 * tree), written with Vector arithmetic.
 *
 * What differs from the shipped DLL: a spline without control points is an
 * empty spline, and the tangent in front of a path is the one of its first
 * segment. The shipped code reads what is not there in both cases.
 */

//--------------------------------------------------------------------------//
// CRSpline
//--------------------------------------------------------------------------//

// calculateCRSpline:
// This function calculates the Catmull-Rom spline interpolant (in 3 dimensions) for the given control points, given
// the t interpolant. T ranges from 0.0 to 1.0 and describes where exactly the result point should be
// generated. If t = 0.0, the resultant point is at p1, if t = 1.0, it is at p2, if it is in between,
// then the point lies proportionally on the curve between p1 and p2
//
//					.	.R	.	p2	.
//			   . p1		                  .     .
//		   .										p3
//		p0
//
Vector CRSpline::calculateCRSpline(const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE t)
{
	const SINGLE t2 = t * t;
	const SINGLE t3 = t2 * t;

	// Compressed matrix multiply:

	return	((t3 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
			 (t2 * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
			 (t  * (-p0 + p2)) +
			 (p1 * 2)) * 0.5f;
}

// The (normalized) direction of the same curve at t.
Vector CRSpline::calculateCRSplineTangent(const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE t)
{
	const SINGLE t2 = t * t;

	// Compressed matrix multiply:

	Vector tangent =	0.5f *	(	(3 * t2 * (-p0 + (p1 * 3) - (p2 * 3) + p3)) +
									(2 * t * ((p0 * 2) - (p1 * 5) + (p2 * 4) - p3)) +
									(-p0 + p2)
								);

	tangent.normalize();

	return tangent;
}

// The same for orientations: spherical cubic interpolation between q1 and q2.
Quaternion CRSpline::calculateCRSplineOrientation(const Quaternion& q0, const Quaternion& q1, const Quaternion& q2, const Quaternion& q3, SINGLE t)
{
	return spline_squad(q0, q1, q2, q3, t);
}

CRSpline::CRSpline(const Vector* pts, U32 num)
{
	has_orientations = false;

	init(pts, num);
}

void CRSpline::init(const Vector* pts, U32 num)
{
	length = 0;
	num_points = 0;
	first = 0;
	last = 0;
	closed = false;
	samples = 16;
	sample_step = 1.0f / 16;

	if (num == 0)
	{
		return;
	}

	last = num;
	first = 1;

	// one phantom point in front, two behind
	num += 3;

	points.resize(num);
	lengths.resize(num);
	tables.resize(num);
	orientations.resize(num);

	for (U32 i = first; i <= last; i++)
	{
		points[i] = pts[i - 1];
	}

	// extend the curve past both ends for the phantom points
	points[0] = calculateCRSpline(points[1], points[1], points[2], points[2], 0.1f);
	points[0] = points[1] - (points[0] - points[1]);

	points[last + 1] = calculateCRSpline(points[last - 1], points[last - 1], points[last], points[last], 0.9f);
	points[last + 1] = points[last] + (points[last] - points[last + 1]);

	num_points = num;

	calc_length();
	normalize();
}

// Samples the arc length of one segment into its table; the table starts at 'start'.
void CRSpline::calc_segment(U32 segment, const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE start, SINGLE* seg_length)
{
	std::vector<SINGLE>& table = tables[segment];

	table.resize(samples + 1);

	*seg_length = 0;

	Vector prev = calculateCRSpline(p0, p1, p2, p3, 0);
	table[0] = start;

	for (U32 i = 0; i < samples; i++)
	{
		const Vector pos = calculateCRSpline(p0, p1, p2, p3, (i + 1) * sample_step);
		const Vector step = pos - prev;
		prev = pos;

		*seg_length += step.magnitude();
		table[i + 1] = *seg_length + start;
	}
}

void CRSpline::scale_segment(U32 segment, SINGLE scale)
{
	for (SINGLE& sample : tables[segment])
	{
		sample = 1.0f / scale * sample;
	}
}

SINGLE CRSpline::get_length(void) const
{
	return length;
}

U32 CRSpline::get_num_points(void) const
{
	return last;
}

void CRSpline::set_closed(bool _closed)
{
	closed = _closed;

	if (points.empty())
	{
		return;
	}

	if (_closed)
	{
		last = num_points - 2;

		points[last] = points[first];
		points[last + 1] = points[first + 1];
		points[0] = points[last - 1];
	}
	else
	{
		last = num_points - 3;

		points[0] = points[first];
		points[last + 1] = points[last];
	}

	calc_length();
	normalize();
}

bool CRSpline::is_closed(void) const
{
	return closed;
}

void CRSpline::normalize(void)
{
	for (U32 i = 0; i < num_points; i++)
	{
		lengths[i] /= length;
	}
}

SINGLE CRSpline::calc_length(void)
{
	length = 0;

	U32 segment = 1;

	for (U32 i = first; i < last; i++)
	{
		SINGLE seg_length = 0;

		calc_segment(segment, points[i - 1], points[i], points[i + 1], points[i + 2], length, &seg_length);
		segment++;

		length += seg_length;
		lengths[i + 1] = length;
	}

	for (U32 j = 1; j < segment; j++)
	{
		scale_segment(j, length);
	}

	lengths[1] = 0;
	lengths[0] = 0;
	lengths[last + 1] = 0;

	return length;
}

U32 CRSpline::find_point(SINGLE t) const
{
	U32 i;

	for (i = first; i < last; i++)
	{
		if (lengths[i] > t)
		{
			break;
		}
	}

	return i;
}

void CRSpline::get_tangent(SINGLE t, Vector* tangent) const
{
	if (points.empty())
	{
		return;
	}

	const U32 i = find_point(t);

	*tangent = calculateCRSplineTangent(points[i - 1], points[i], points[i + 1], points[i + 2], t);
}

void CRSpline::get_position(SINGLE t, Vector* position) const
{
	if (points.empty())
	{
		return;
	}

	if (0.0f == t)
	{
		*position = points[first];
		return;
	}

	if (1.0f <= t)
	{
		*position = points[last];
		return;
	}

	const U32 i = find_point(t);

	*position = calculateCRSpline(points[i - 1], points[i], points[i + 1], points[i + 2], t);
}

GENRESULT CRSpline::set_point(U32 index, const Vector* point)
{
	U32 i = index + 1;

	if (i < num_points)
	{
		if (closed)
		{
			if (i == last)
			{
				i = first;
			}

			points[i] = *point;

			points[last] = points[first];
			points[last + 1] = points[first + 1];
			points[0] = points[last - 1];
		}
		else
		{
			points[i] = *point;

			points[0] = points[1];
			points[last + 1] = points[last];
		}

		calc_length();
		normalize();

		return GR_OK;
	}

	return GR_INVALID_PARMS;
}

GENRESULT CRSpline::get_point(U32 index, Vector* point) const
{
	if (index + 1 < num_points)
	{
		*point = points[index + 1];

		return GR_OK;
	}

	return GR_INVALID_PARMS;
}

GENRESULT CRSpline::get_point_param(U32 index, SINGLE* t) const
{
	if (index + 1 < num_points)
	{
		*t = lengths[index + 1];

		return GR_OK;
	}

	return GR_INVALID_PARMS;
}

GENRESULT CRSpline::set_point_orientation(U32 index, const Quaternion* orientation)
{
	if (!has_orientations)
	{
		return GR_DATA_NOT_FOUND;
	}

	U32 i = index + 1;

	if (i < num_points)
	{
		if (closed)
		{
			if (i == last)
			{
				i = first;
			}

			orientations[i] = *orientation;

			orientations[last] = orientations[first];
			orientations[last + 1] = orientations[first + 1];
			orientations[0] = orientations[last - 1];
		}
		else
		{
			orientations[i] = *orientation;

			orientations[0] = orientations[1];
			orientations[last + 1] = orientations[last];
		}

		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT CRSpline::get_point_orientation(U32 index, Quaternion* orientation) const
{
	if (!has_orientations)
	{
		return GR_DATA_NOT_FOUND;
	}

	if (index + 1 < num_points)
	{
		*orientation = orientations[index + 1];

		return GR_OK;
	}

	return GR_INVALID_PARMS;
}

void CRSpline::get_orientation(SINGLE t, Quaternion* orientation) const
{
	if (has_orientations)
	{
		if (0.0f == t)
		{
			*orientation = orientations[first];
		}
		else if (1.0f <= t)
		{
			*orientation = orientations[last];
		}
		else
		{
			const U32 i = find_point(t);

			*orientation = calculateCRSplineOrientation(orientations[i - 1], orientations[i], orientations[i + 1], orientations[i + 2], t);
		}
	}
}

void CRSpline::enable_orientations(void)
{
	const U32 num = get_num_points();

	if (num)
	{
		has_orientations = true;

		Quaternion identity;
		identity.set_identity();

		for (U32 i = 0; i < num; i++)
		{
			set_point_orientation(i, &identity);
		}
	}
}

//--------------------------------------------------------------------------//
// CRArcLengthSpline
//--------------------------------------------------------------------------//

CRArcLengthSpline::CRArcLengthSpline(const Vector* pts, U32 num) : CRSpline(pts, num)
{
}

bool CRArcLengthSpline::has_segment(U32 segment) const
{
	return segment >= 1 && segment + 2 < points.size() && !tables[segment].empty();
}

// The segments count from 1, as their tables do: segment n runs from control
// point n to control point n + 1. In front of the path the tangent is that of
// the first segment (the shipped code looks for a segment 0 there).
void CRArcLengthSpline::get_tangent(SINGLE t, Vector* tangent) const
{
	tangent_at((std::max)(find_point(t) - first, (U32)1), t, tangent);
}

void CRArcLengthSpline::get_position(SINGLE t, Vector* position) const
{
	if (points.empty())
	{
		return;
	}

	if (0.0f >= t)
	{
		*position = points[first];
		return;
	}

	if (1.0f <= t)
	{
		*position = points[last];
		return;
	}

	position_at(find_point(t) - first, t, position);
}

void CRArcLengthSpline::get_orientation(SINGLE t, Quaternion* orientation) const
{
	if (has_orientations)
	{
		if (0.0f >= t)
		{
			*orientation = orientations[first];
		}
		else if (1.0f <= t)
		{
			*orientation = orientations[last];
		}
		else
		{
			orientation_at(find_point(t) - first, t, orientation);
		}
	}
}

// (A binary search that never looks at the first and the last sample: t in
// front of the table or behind it comes back with a fraction outside of 0..1.)
U32 CRArcLengthSpline::find_sample(U32 segment, SINGLE t, SINGLE& fraction) const
{
	const std::vector<SINGLE>& table = tables[segment];

	int i = 0;
	int pos = (int)table.size() / 2;
	int step = pos / 2;

	while (pos != i)
	{
		i = pos;

		if (table[pos] > t)
		{
			pos -= step;
		}
		else
		{
			pos += step;
		}

		step = abs(i - pos) / 2;
	}

	const SINGLE a = table[i];

	if (a < t)
	{
		fraction = (t - a) / (table[i + 1] - a);
	}
	else
	{
		i--;

		const SINGLE b = table[i];

		fraction = (t - b) / (a - b);
	}

	return i;
}

void CRArcLengthSpline::position_at(U32 segment, SINGLE t, Vector* position) const
{
	if (!has_segment(segment))
	{
		return;
	}

	SINGLE fraction;
	const U32 sample = find_sample(segment, t, fraction);

	const Vector& p0 = points[segment - 1];
	const Vector& p1 = points[segment];
	const Vector& p2 = points[segment + 1];
	const Vector& p3 = points[segment + 2];

	const Vector a = calculateCRSpline(p0, p1, p2, p3, sample * sample_step);
	const Vector b = calculateCRSpline(p0, p1, p2, p3, (sample + 1) * sample_step);

	*position = a + (b - a) * fraction;
}

void CRArcLengthSpline::tangent_at(U32 segment, SINGLE t, Vector* tangent) const
{
	if (!has_segment(segment))
	{
		return;
	}

	SINGLE fraction;
	const U32 sample = find_sample(segment, t, fraction);

	const Vector& p0 = points[segment - 1];
	const Vector& p1 = points[segment];
	const Vector& p2 = points[segment + 1];
	const Vector& p3 = points[segment + 2];

	const Vector a = calculateCRSplineTangent(p0, p1, p2, p3, sample * sample_step);
	const Vector b = calculateCRSplineTangent(p0, p1, p2, p3, (sample + 1) * sample_step);

	*tangent = a + (b - a) * fraction;
}

void CRArcLengthSpline::orientation_at(U32 segment, SINGLE t, Quaternion* orientation) const
{
	if (!has_orientations || !has_segment(segment))
	{
		return;
	}

	SINGLE fraction;
	const U32 sample = find_sample(segment, t, fraction);

	const Quaternion& q0 = orientations[segment - 1];
	const Quaternion& q1 = orientations[segment];
	const Quaternion& q2 = orientations[segment + 1];
	const Quaternion& q3 = orientations[segment + 2];

	const Quaternion a = calculateCRSplineOrientation(q0, q1, q2, q3, sample * sample_step);
	const Quaternion b = calculateCRSplineOrientation(q0, q1, q2, q3, (sample + 1) * sample_step);

	*orientation = slerp(a, b, fraction);
}
