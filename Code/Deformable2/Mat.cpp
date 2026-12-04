#include "Deformable2.h"
#include "Mat.h"

#include <math.h>

/*
 * Mat.cpp
 *
 * deformable2.dll - general matrices for the IK solver.
 *
 * The singular value decomposition is the one of Numerical Recipes in C
 * (svdcmp), on zero-based indices.
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

static inline double Sqr(float a)
{
	return (a == 0.0f) ? 0.0 : a * a;
}

// The magnitude of a with the sign of b.
static inline float Sign(float a, float b)
{
	return (b >= 0.0f) ? fabs(a) : -fabs(a);
}

static inline float Max(float a, float b)
{
	return (a > b) ? a : b;
}

static inline int Min(int a, int b)
{
	return (a < b) ? a : b;
}

// "a is nothing next to b". The sum has to go through a float in memory, or
// the test is made with the precision of the FPU and never comes true.
static bool vanishes(float a, float b)
{
	volatile float sum = a + b;

	return sum == b;
}

//--------------------------------------------------------------------------//
// Mat
//--------------------------------------------------------------------------//

void Mat::get_transpose(Mat& result) const
{
	result.m = n;
	result.n = m;
	for (int i = 0; i < m; i++)
	{
		for (int j = 0; j < n; j++)
		{
			result.d[j][i] = d[i][j];
		}
	}
}

// sqrt(a * a + b * b) without destructive underflow or overflow.
float Mat::pythag(float a, float b) const
{
	float absa = fabs(a);
	float absb = fabs(b);
	if (absa > absb) return absa * sqrt(1.0 + Sqr(absb / absa));
	else return (absb == 0.0 ? 0.0 : absb * sqrt(1.0 + Sqr(absa / absb)));
}

bool Mat::svdcmp(Mat& U, Vec& W, Mat& V) const
{
	int i, flag, its, j, jj, k, l, nm;
	float anorm, c, f, g, h, s, scale, x, y, z;

	float rv1[MAT_DIM];

	// Householder reduction to bidiagonal form.
	g = scale = anorm = 0.0;
	for (i = 0; i < n; i++)
	{
		l = i + 1;
		rv1[i] = scale * g;
		g = s = scale = 0.0;
		if (i < m)
		{
			for (k = i; k < m; k++) scale += fabs(U.d[k][i]);
			if (scale)
			{
				for (k = i; k < m; k++)
				{
					U.d[k][i] /= scale;
					s += U.d[k][i] * U.d[k][i];
				}
				f = U.d[i][i];
				g = -Sign(sqrt(s), f);
				h = f * g - s;
				U.d[i][i] = f - g;
				for (j = l; j < n; j++)
				{
					for (s = 0.0, k = i; k < m; k++) s += U.d[k][i] * U.d[k][j];
					f = s / h;
					for (k = i; k < m; k++) U.d[k][j] += f * U.d[k][i];
				}
				for (k = i; k < m; k++) U.d[k][i] *= scale;
			}
		}
		W.d[i] = scale * g;
		g = s = scale = 0.0;
		if (i < m && i != n)
		{
			for (k = l; k < n; k++) scale += fabs(U.d[i][k]);
			if (scale)
			{
				for (k = l; k < n; k++)
				{
					U.d[i][k] /= scale;
					s += U.d[i][k] * U.d[i][k];
				}
				f = U.d[i][l];
				g = -Sign(sqrt(s), f);
				h = f * g - s;
				U.d[i][l] = f - g;
				for (k = l; k < n; k++) rv1[k] = U.d[i][k] / h;
				for (j = l; j < m; j++)
				{
					for (s = 0.0, k = l; k < n; k++) s += U.d[j][k] * U.d[i][k];
					for (k = l; k < n; k++) U.d[j][k] += s * rv1[k];
				}
				for (k = l; k < n; k++) U.d[i][k] *= scale;
			}
		}
		anorm = Max(anorm, (fabs(W.d[i]) + fabs(rv1[i])));
	}

	// Accumulation of right-hand transformations.
	for (i = n - 1; i >= 0; i--)
	{
		if (i < n)
		{
			if (g)
			{
				// Double division to avoid possible underflow.
				for (j = l; j < n; j++)
					V.d[j][i] = (U.d[i][j] / U.d[i][l]) / g;
				for (j = l; j < n; j++)
				{
					for (s = 0.0, k = l; k < n; k++) s += U.d[i][k] * V.d[k][j];
					for (k = l; k < n; k++) V.d[k][j] += s * V.d[k][i];
				}
			}
			for (j = l; j < n; j++) V.d[i][j] = V.d[j][i] = 0.0;
		}
		V.d[i][i] = 1.0;
		g = rv1[i];
		l = i;
	}

	// Accumulation of left-hand transformations.
	for (i = Min(m, n) - 1; i >= 0; i--)
	{
		l = i + 1;
		g = W.d[i];
		for (j = l; j < n; j++) U.d[i][j] = 0.0;
		if (g)
		{
			g = 1.0 / g;
			for (j = l; j < n; j++)
			{
				for (s = 0.0, k = l; k < m; k++) s += U.d[k][i] * U.d[k][j];
				f = (s / U.d[i][i]) * g;
				for (k = i; k < m; k++) U.d[k][j] += f * U.d[k][i];
			}
			for (j = i; j < m; j++) U.d[j][i] *= g;
		}
		else for (j = i; j < m; j++) U.d[j][i] = 0.0;
		++U.d[i][i];
	}

	// Diagonalization of the bidiagonal form: loop over singular values, and
	// over allowed iterations.
	for (k = n - 1; k >= 0; k--)
	{
		for (its = 1; its <= 30; its++)
		{
			// Test for splitting. Note that rv1[0] is always zero.
			flag = 1;
			for (l = k; l >= 0; l--)
			{
				nm = l - 1;
				if (vanishes(fabs(rv1[l]), anorm))
				{
					flag = 0;
					break;
				}
				if (vanishes(fabs(W.d[nm]), anorm)) break;
			}
			if (flag)
			{
				// Cancellation of rv1[l], if l > 0.
				c = 0.0;
				s = 1.0;
				for (i = l; i <= k; i++)
				{
					f = s * rv1[i];
					rv1[i] = c * rv1[i];
					if (vanishes(fabs(f), anorm)) break;
					g = W.d[i];
					h = pythag(f, g);
					W.d[i] = h;
					h = 1.0 / h;
					c = g * h;
					s = -f * h;
					for (j = 0; j < m; j++)
					{
						y = U.d[j][nm];
						z = U.d[j][i];
						U.d[j][nm] = y * c + z * s;
						U.d[j][i] = z * c - y * s;
					}
				}
			}
			z = W.d[k];
			if (l == k)
			{
				// Convergence. Singular value is made nonnegative.
				if (z < 0.0)
				{
					W.d[k] = -z;
					for (j = 0; j < n; j++) V.d[j][k] = -V.d[j][k];
				}
				break;
			}
			if (its == 30) return false;

			// Shift from bottom 2-by-2 minor.
			x = W.d[l];
			nm = k - 1;
			y = W.d[nm];
			g = rv1[nm];
			h = rv1[k];
			f = ((y - z) * (y + z) + (g - h) * (g + h)) / (2.0 * h * y);
			g = pythag(f, 1.0);
			f = ((x - z) * (x + z) + h * ((y / (f + Sign(g, f))) - h)) / x;

			// Next QR transformation.
			c = s = 1.0;
			for (j = l; j <= nm; j++)
			{
				i = j + 1;
				g = rv1[i];
				y = W.d[i];
				h = s * g;
				g = c * g;
				z = pythag(f, h);
				rv1[j] = z;
				c = f / z;
				s = h / z;
				f = x * c + g * s;
				g = g * c - x * s;
				h = y * s;
				y *= c;
				for (jj = 0; jj < n; jj++)
				{
					x = V.d[jj][j];
					z = V.d[jj][i];
					V.d[jj][j] = x * c + z * s;
					V.d[jj][i] = z * c - x * s;
				}
				z = pythag(f, h);
				W.d[j] = z;
				// Rotation can be arbitrary if z = 0.
				if (z)
				{
					z = 1.0 / z;
					c = f * z;
					s = h * z;
				}
				f = c * g + s * y;
				x = c * y - s * g;
				for (jj = 0; jj < m; jj++)
				{
					y = U.d[jj][j];
					z = U.d[jj][i];
					U.d[jj][j] = y * c + z * s;
					U.d[jj][i] = z * c - y * s;
				}
			}
			rv1[l] = 0.0;
			rv1[k] = f;
			W.d[k] = x;
		}
	}

	return true;
}

void Mat::mul_by_diag(const Mat& m, const Vec& v, Mat& result)
{
	result.m = m.m;
	result.n = m.n;
	for (int i = 0; i < m.m; i++)
	{
		for (int j = 0; j < m.n; j++)
		{
			result.d[i][j] = m.d[i][j] * v.d[j];
		}
	}
}

void Mat::mul_by_transpose(const Mat& m1, const Mat& m2, Mat& result)
{
	result.m = m1.m;
	result.n = m2.m;
	for (int i = 0; i < m1.m; i++)
	{
		for (int j = 0; j < m2.n; j++)
		{
			result.d[i][j] = 0;
			for (int k = 0; k < m1.n; k++)
			{
				result.d[i][j] += m1.d[i][k] * m2.d[j][k];
			}
		}
	}
}

void Mat::get_pseudo_inverse(Mat& result) const
{
	result.m = n;
	result.n = m;

	Vec w(n);
	w.zero();

	Mat v(n, n);
	Mat u(*this);

// decompose.
	if (!svdcmp(u, w, v))
	{
		GENERAL_WARNING("svdcmp: didnt approach a finite soln.");
	}

// Deal with singular values.
	for (int i = 0; i < w.len; i++)
	{
		if (w.d[i] < 1e-6)
		{
			w.d[i] = 0;
		}
		else
		{
			w.d[i] = 1.0 / w.d[i];
		}
	}

// Scale columns of V by W values.
	Mat vw(v.m, v.n);
	mul_by_diag(v, w, vw);

// pseudo-inverse = VWUt.
	mul_by_transpose(vw, u, result);
}

void Mat::mul(const Mat& m1, const Mat& m2, Mat& result)
{
	result.m = m1.m;
	result.n = m2.n;
	for (int i = 0; i < m1.m; i++)
	{
		for (int j = 0; j < m2.n; j++)
		{
			result.d[i][j] = 0;
			for (int k = 0; k < m1.n; k++)
			{
				result.d[i][j] += m1.d[i][k] * m2.d[k][j];
			}
		}
	}
}

void Mat::mul(const Vec& v, Vec& result) const
{
	result.len = m;
	for (int i = 0; i < m; i++)
	{
		result.d[i] = 0;
		for (int j = 0; j < n; j++)
		{
			result.d[i] += d[i][j] * v[j];
		}
	}
}
