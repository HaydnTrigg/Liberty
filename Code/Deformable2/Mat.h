#pragma once

#ifndef MAT_H
#define MAT_H

#include <string.h>

/*
 * Mat.h
 *
 * General matrices and vectors of up to MAT_DIM dimensions, for the IK solver
 * (deformIK.cpp).
 *
 * Ported from the shipped deformable2.dll, where it descends from Conquest's
 * defcomp/mat.h: the templates became plain classes, results are returned
 * through a reference, and svdcmp() reports when it did not converge.
 *
 * Neither class initializes its elements.
 */

#define MAT_DIM		12

class Vec
{
public:

	float	d[MAT_DIM];
	int		len;

	Vec(void)
	{
	}

	Vec(int _len) : len(_len)
	{
	}

	void zero(void)
	{
		memset(d, 0, sizeof(float) * len);
	}

	inline const float operator [] (int idx) const
	{
		return d[idx];
	}
};

//
// MAT_DIM specifies max dimensions.
//
class Mat
{
public:

	float	d[MAT_DIM][MAT_DIM];

// m, n specify actual dimensions of this instance.
	int		m, n;

	Mat(void)
	{
	}

	Mat(int _m, int _n) : m(_m), n(_n)
	{
	}

	void get_transpose(Mat& result) const;

// Singular value decomposition of this matrix: U * diag(W) * Vt. U is in/out:
// it has to hold a copy of the matrix on entry. Returns false when a
// singular value did not converge in 30 iterations.
	bool svdcmp(Mat& U, Vec& W, Mat& V) const;

//
// Use get_pseudo_inverse() for non-square matrices or matrices expected to
// be singular or nearly so (e.g., the Jacobian of a highly-redundant serial chain).
//
// Uses singular value decomposition to get numerically stable pseudo-inverse.
// Not necessarily cheap.
//
	void get_pseudo_inverse(Mat& result) const;

// multiply by diagonal matrix whose elements are contained in v.
	static void mul_by_diag(const Mat& m, const Vec& v, Mat& result);

// result = m1 * m2T
	static void mul_by_transpose(const Mat& m1, const Mat& m2, Mat& result);

	static void mul(const Mat& m1, const Mat& m2, Mat& result);

	void mul(const Vec& v, Vec& result) const;

private:

	float pythag(float a, float b) const;
};

#endif // MAT_H
