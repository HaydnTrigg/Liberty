#pragma once

#ifndef CRSPLINE_H
#define CRSPLINE_H

#include <x86math/3dMath.h>

#include <vector>

/*
 * CRSpline.h
 *
 * Catmull-Rom splines through a list of control points: what the motion path
 * components (SplinePath.h) are built on. Private to thorn.dll.
 *
 * The control points are kept with one phantom point in front and two behind
 * (index 0 and last + 1, last + 2), so that every segment has its four
 * neighbours; a closed spline wraps them around instead. For every segment
 * the arc length is sampled into a table; the tables and the accumulated
 * lengths are normalized to 0..1 over the whole spline.
 */

//
// A Catmull-Rom spline through num control points, optionally with an
// orientation per point. The parameter of this spline is not proportional to
// the distance travelled; see CRArcLengthSpline.
//
class CRSpline
{
public:

	CRSpline(const Vector* pts, U32 num);
	virtual ~CRSpline(void) = default;

	// Catmull-Rom spline, given four control points, and a t value (from 0.0 to 1.0):
	static Vector		calculateCRSpline(const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE t);
	static Vector		calculateCRSplineTangent(const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE t);
	static Quaternion	calculateCRSplineOrientation(const Quaternion& q0, const Quaternion& q1, const Quaternion& q2, const Quaternion& q3, SINGLE t);

	SINGLE			get_length(void) const;
	U32				get_num_points(void) const;
	void			set_closed(bool _closed);
	bool			is_closed(void) const;

	virtual void	get_tangent(SINGLE t, Vector* tangent) const;
	virtual void	get_position(SINGLE t, Vector* position) const;
	virtual void	get_orientation(SINGLE t, Quaternion* orientation) const;

	GENRESULT		set_point(U32 index, const Vector* point);
	GENRESULT		get_point(U32 index, Vector* point) const;
	GENRESULT		get_point_param(U32 index, SINGLE* t) const;
	GENRESULT		set_point_orientation(U32 index, const Quaternion* orientation);
	GENRESULT		get_point_orientation(U32 index, Quaternion* orientation) const;

	// Gives the spline an identity orientation per point.
	void			enable_orientations(void);

protected:

	void			init(const Vector* pts, U32 num);
	void			calc_segment(U32 segment, const Vector& p0, const Vector& p1, const Vector& p2, const Vector& p3, SINGLE start, SINGLE* seg_length);
	void			scale_segment(U32 segment, SINGLE scale);
	void			normalize(void);
	SINGLE			calc_length(void);

	// The first control point behind t; the last one if there is none.
	U32				find_point(SINGLE t) const;

	SINGLE								length;				// arc length of the whole spline
	U32									samples;			// arc length samples per segment
	SINGLE								sample_step;		// 1 / samples
	U32									num_points;			// control points including the phantom ones
	std::vector<Vector>					points;
	std::vector<Quaternion>				orientations;
	std::vector<SINGLE>					lengths;			// normalized length up to each control point
	std::vector<std::vector<SINGLE>>	tables;				// normalized length up to each sample, per segment
	U32									first;				// index of the first real control point (1)
	U32									last;				// index of the last one
	bool								closed;
	bool								has_orientations;
};

//
// The same spline, but evaluated at constant speed: t is looked up in the arc
// length table of the segment first.
//
class CRArcLengthSpline : public CRSpline
{
public:

	CRArcLengthSpline(const Vector* pts, U32 num);

	void	get_tangent(SINGLE t, Vector* tangent) const override;
	void	get_position(SINGLE t, Vector* position) const override;
	void	get_orientation(SINGLE t, Quaternion* orientation) const override;

protected:

	// Whether a segment has its four control points and its table.
	bool	has_segment(U32 segment) const;

	// Looks t up in the arc length table of a segment. Returns the sample in
	// front of t; fraction is how far t is from that sample to the next one.
	U32		find_sample(U32 segment, SINGLE t, SINGLE& fraction) const;

	void	position_at(U32 segment, SINGLE t, Vector* position) const;
	void	tangent_at(U32 segment, SINGLE t, Vector* tangent) const;
	void	orientation_at(U32 segment, SINGLE t, Quaternion* orientation) const;
};

#endif // CRSPLINE_H
