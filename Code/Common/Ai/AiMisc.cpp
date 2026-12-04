#include <float.h>
#include <math.h>

#include <x86math/3dMath.h>

#include "../FastInvSqrt.h"
#include "AiMisc.h"

/*
 * AiMisc.cpp
 *
 * The AI's intersection tests: ray / sphere, ray / oriented box, box / box,
 * ray / capsule, point / capsule. Most of them are Magic Software's (Dave
 * Eberly's Wild Magic, 2000: MgcIntrLin3Box3.cpp, MgcIntrBox3Box3.cpp,
 * MgcIntrLin3Cap.cpp, Vector3::GenerateOrthonormalBasis) on the game's
 * Vector, with a ray given as an origin and a direction.
 */

namespace
{
	// An oriented box: center, axes, half extents (Magic Software's Box3),
	// made from the extents of an object at a transform.
	struct Box3
	{
		Box3(const Transform& xform, const BoxExtents& extents) : center(xform.translation)
		{
			axis[0] = xform.get_i();
			axis[1] = xform.get_j();
			axis[2] = xform.get_k();
			extent[0] = fabsf(extents.x1 - extents.x0) * 0.5f;
			extent[1] = fabsf(extents.y1 - extents.y0) * 0.5f;
			extent[2] = fabsf(extents.z1 - extents.z0) * 0.5f;
			const Vector lo(extents.x0, extents.y0, extents.z0);
			center = xform.rotate_translate(lo + Vector(extent[0], extent[1], extent[2]));
		}

		Vector center;
		Vector axis[3];
		float extent[3];
	};

	// One slab of the box (MgcIntrLin3Box3.cpp): false when the segment
	// t0 .. t1 is clipped away entirely.
	bool clip(float denom, float numer, float& t0, float& t1)
	{
		if (denom > 0.0f)
		{
			if (numer > denom * t1)
			{
				return false;
			}
			if (numer > denom * t0)
			{
				t0 = numer / denom;
			}
			return true;
		}
		if (denom < 0.0f)
		{
			if (numer > denom * t0)
			{
				return false;
			}
			if (numer > denom * t1)
			{
				t1 = numer / denom;
			}
			return true;
		}
		return numer <= 0.0f;
	}

	// The line origin + t * dir (in the box's frame) against the box of half
	// extents 'extent': clips t0 .. t1; true when something is left and it
	// changed.
	bool find_intersection(const Vector& origin, const Vector& dir, const float* extent, float& t0, float& t1)
	{
		const float save_t0 = t0;
		const float save_t1 = t1;

		const bool not_entirely_clipped =
			clip(+dir.x, -origin.x - extent[0], t0, t1) &&
			clip(-dir.x, +origin.x - extent[0], t0, t1) &&
			clip(+dir.y, -origin.y - extent[1], t0, t1) &&
			clip(-dir.y, +origin.y - extent[1], t0, t1) &&
			clip(+dir.z, -origin.z - extent[2], t0, t1) &&
			clip(-dir.z, +origin.z - extent[2], t0, t1);

		return not_entirely_clipped && (t0 != save_t0 || t1 != save_t1);
	}

	// Where the ray enters and leaves the box (quantity 2) or leaves it (1:
	// the origin is inside).
	bool find_intersection(const Vector& origin, const Vector& dir, const Box3& box, int& quantity, Vector* points)
	{
		// The ray in the box's frame.
		const Vector diff = origin - box.center;
		const Vector box_origin(dot_product(diff, box.axis[0]), dot_product(diff, box.axis[1]),
			dot_product(diff, box.axis[2]));
		const Vector box_dir(dot_product(dir, box.axis[0]), dot_product(dir, box.axis[1]), dot_product(dir, box.axis[2]));

		float t0 = 0.0f;
		float t1 = FLT_MAX;
		const bool intersects = find_intersection(box_origin, box_dir, box.extent, t0, t1);

		if (intersects)
		{
			if (t0 > 0.0f)
			{
				quantity = 2;
				points[0] = t0 * dir + origin;
				points[1] = t1 * dir + origin;
			}
			else
			{
				quantity = 1;
				points[0] = t1 * dir + origin;
			}
		}
		else
		{
			quantity = 0;
		}
		return intersects;
	}

	// The separating axis test of two oriented boxes (MgcIntrBox3Box3.cpp):
	// the axes of both and the nine cross products. 1 when they overlap.
	int test_intersection(const Box3& box0, const Box3& box1)
	{
		const Vector* a = box0.axis;
		const Vector* b = box1.axis;
		const float* ea = box0.extent;
		const float* eb = box1.extent;

		// The difference of the box centers, D = C1 - C0.
		const Vector d = box1.center - box0.center;

		float c[3][3];				// the matrix C = A^T B, c_ij = Dot(A_i, B_j)
		float abs_c[3][3];			// |c_ij|
		float ad[3];				// Dot(A_i, D)
		float r0, r1, r;			// the interval radii and the distance between the centers

		// The axes A0, A1, A2.
		for (int i = 0; i < 3; i++)
		{
			c[i][0] = dot_product(a[i], b[0]);
			c[i][1] = dot_product(a[i], b[1]);
			c[i][2] = dot_product(a[i], b[2]);
			ad[i] = dot_product(a[i], d);
			abs_c[i][0] = fabsf(c[i][0]);
			abs_c[i][1] = fabsf(c[i][1]);
			abs_c[i][2] = fabsf(c[i][2]);
			r = fabsf(ad[i]);
			r1 = eb[0] * abs_c[i][0] + eb[1] * abs_c[i][1] + eb[2] * abs_c[i][2];
			if (r > ea[i] + r1)
			{
				return 0;
			}
		}

		// The axes B0, B1, B2.
		for (int j = 0; j < 3; j++)
		{
			r = fabsf(dot_product(b[j], d));
			r0 = ea[0] * abs_c[0][j] + ea[1] * abs_c[1][j] + ea[2] * abs_c[2][j];
			if (r > r0 + eb[j])
			{
				return 0;
			}
		}

		// A0 x B0.
		r = fabsf(ad[2] * c[1][0] - ad[1] * c[2][0]);
		r0 = ea[1] * abs_c[2][0] + ea[2] * abs_c[1][0];
		r1 = eb[1] * abs_c[0][2] + eb[2] * abs_c[0][1];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A0 x B1.
		r = fabsf(ad[2] * c[1][1] - ad[1] * c[2][1]);
		r0 = ea[1] * abs_c[2][1] + ea[2] * abs_c[1][1];
		r1 = eb[0] * abs_c[0][2] + eb[2] * abs_c[0][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A0 x B2.
		r = fabsf(ad[2] * c[1][2] - ad[1] * c[2][2]);
		r0 = ea[1] * abs_c[2][2] + ea[2] * abs_c[1][2];
		r1 = eb[0] * abs_c[0][1] + eb[1] * abs_c[0][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A1 x B0.
		r = fabsf(ad[0] * c[2][0] - ad[2] * c[0][0]);
		r0 = ea[0] * abs_c[2][0] + ea[2] * abs_c[0][0];
		r1 = eb[1] * abs_c[1][2] + eb[2] * abs_c[1][1];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A1 x B1.
		r = fabsf(ad[0] * c[2][1] - ad[2] * c[0][1]);
		r0 = ea[0] * abs_c[2][1] + ea[2] * abs_c[0][1];
		r1 = eb[0] * abs_c[1][2] + eb[2] * abs_c[1][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A1 x B2.
		r = fabsf(ad[0] * c[2][2] - ad[2] * c[0][2]);
		r0 = ea[0] * abs_c[2][2] + ea[2] * abs_c[0][2];
		r1 = eb[0] * abs_c[1][1] + eb[1] * abs_c[1][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A2 x B0.
		r = fabsf(ad[1] * c[0][0] - ad[0] * c[1][0]);
		r0 = ea[0] * abs_c[1][0] + ea[1] * abs_c[0][0];
		r1 = eb[1] * abs_c[2][2] + eb[2] * abs_c[2][1];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A2 x B1.
		r = fabsf(ad[1] * c[0][1] - ad[0] * c[1][1]);
		r0 = ea[0] * abs_c[1][1] + ea[1] * abs_c[0][1];
		r1 = eb[0] * abs_c[2][2] + eb[2] * abs_c[2][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		// A2 x B2.
		r = fabsf(ad[1] * c[0][2] - ad[0] * c[1][2]);
		r0 = ea[0] * abs_c[1][2] + ea[1] * abs_c[0][2];
		r1 = eb[0] * abs_c[2][1] + eb[1] * abs_c[2][0];
		if (r > r0 + r1)
		{
			return 0;
		}

		return 1;
	}

	// u and v perpendicular to w and to each other (Magic Software's
	// Vector3::GenerateOrthonormalBasis); w is made unit length first unless
	// it is.
	void generate_orthonormal_basis(Vector& u, Vector& v, Vector& w, bool unit_length_w)
	{
		if (!unit_length_w)
		{
			w.normalize();
		}

		if (fabsf(w.x) >= fabsf(w.y))
		{
			// w.x or w.z is the largest magnitude component, swap them.
			const float inv_length = fast_inv_sqrt(w.x * w.x + w.z * w.z);
			u.x = -w.z * inv_length;
			u.y = 0.0f;
			u.z = +w.x * inv_length;
		}
		else
		{
			// w.y or w.z is the largest magnitude component, swap them.
			const float inv_length = fast_inv_sqrt(w.y * w.y + w.z * w.z);
			u.x = 0.0f;
			u.y = +w.z * inv_length;
			u.z = -w.y * inv_length;
		}

		v = cross_product(w, u);
	}

	// The parameters t of the line origin + t * dir where it meets the capsule
	// (MgcIntrLin3Cap.cpp's Find): 0, 1 or 2 of them. (Unlike Magic Software's,
	// the parallel test compares the component of a direction that is not
	// unit length.)
	int find(const Vector& origin, const Vector& dir, const Capsule& capsule, float* t)
	{
		// Set up the quadratic Q(t) = a * t^2 + 2 * b * t + c.
		Vector u, v;
		Vector w = capsule.axis.delta;
		const float w_length2 = w.magnitude_squared();
		const float w_length = w_length2 * fast_inv_sqrt(w_length2);
		w.normalize();
		generate_orthonormal_basis(u, v, w, true);
		const Vector d(dot_product(u, dir), dot_product(v, dir), dot_product(w, dir));
		const float d_length2 = d.magnitude_squared();
		const float inv_d_length = 1.0f / (d_length2 * fast_inv_sqrt(d_length2));
		const Vector diff = origin - capsule.axis.start;
		const Vector p(dot_product(u, diff), dot_product(v, diff), dot_product(w, diff));
		const float radius_sqr = capsule.radius * capsule.radius;

		float root, tt, tmp;

		// Is the line parallel to the capsule's axis?
		if (fabsf(d.z) >= 0.999999999999)
		{
			// Whether it meets the hemispheres.
			tmp = radius_sqr - p.x * p.x - p.y * p.y;
			if (tmp >= 0.0f)
			{
				root = sqrtf(tmp);
				t[0] = -(p.z + root) * inv_d_length;
				t[1] = (w_length - p.z + root) * inv_d_length;
				return 2;
			}
			// Outside the cylinder.
			return 0;
		}

		// The infinite cylinder.
		const float a = d.x * d.x + d.y * d.y;
		float b = p.x * d.x + p.y * d.y;
		float c = p.x * p.x + p.y * p.y - radius_sqr;
		float discr = b * b - a * c;
		if (discr < 0.0f)
		{
			return 0;
		}

		int quantity = 0;

		if (discr > 0.0f)
		{
			// Two places.
			root = sqrtf(discr);
			const float inv = 1.0f / a;
			tt = (-b - root) * inv;
			tmp = p.z + tt * d.z;
			if (0.0f <= tmp && tmp <= w_length)
			{
				t[quantity++] = tt * inv_d_length;
			}

			tt = (-b + root) * inv;
			tmp = p.z + tt * d.z;
			if (0.0f <= tmp && tmp <= w_length)
			{
				t[quantity++] = tt * inv_d_length;
			}

			if (quantity == 2)
			{
				return 2;
			}
		}
		else
		{
			// Tangent.
			tt = -b / a;
			tmp = p.z + tt * d.z;
			if (0.0f <= tmp && tmp <= w_length)
			{
				t[0] = tt * inv_d_length;
				return 1;
			}
		}

		// The bottom hemisphere (a = 1).
		b += p.z * d.z;
		c += p.z * p.z;
		discr = b * b - c;
		if (discr > 0.0f)
		{
			root = sqrtf(discr);
			tt = -b - root;
			tmp = p.z + tt * d.z;
			if (tmp <= 0.0f)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}

			tt = -b + root;
			tmp = p.z + tt * d.z;
			if (tmp <= 0.0f)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}
		}
		else if (discr == 0.0f)
		{
			tt = -b;
			tmp = p.z + tt * d.z;
			if (tmp <= 0.0f)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}
		}

		// The top hemisphere (a = 1).
		b -= d.z * w_length;
		c += w_length * (w_length - 2.0f * p.z);
		discr = b * b - c;
		if (discr > 0.0f)
		{
			root = sqrtf(discr);
			tt = -b - root;
			tmp = p.z + tt * d.z;
			if (tmp >= w_length)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}

			tt = -b + root;
			tmp = p.z + tt * d.z;
			if (tmp >= w_length)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}
		}
		else if (discr == 0.0f)
		{
			tt = -b;
			tmp = p.z + tt * d.z;
			if (tmp >= w_length)
			{
				t[quantity++] = tt * inv_d_length;
				if (quantity == 2)
				{
					return 2;
				}
			}
		}

		return quantity;
	}
}

// The ray's direction is unit length; *t is the first hit in front of the
// origin, the exit when the origin is inside.
int intersect_sphere(const Vector& origin, const Vector& dir, const Vector& center, const float& radius, float* t)
{
	const Vector diff = center - origin;
	const float b = dot_product(diff, dir);
	const float disc = b * b - diff.magnitude_squared() + radius * radius;
	if (disc >= 0.0f)
	{
		const float root = sqrtf(disc);
		const float t0 = b - root;
		const float t1 = b + root;
		if (t0 < 0.0f)
		{
			if (t1 >= 0.0f)
			{
				if (t)
				{
					*t = t1;
				}
				return 1;
			}
		}
		else if (t1 < 0.0f)
		{
			if (t)
			{
				*t = t0;
			}
			return 1;
		}
		else
		{
			if (t)
			{
				*t = t0 < t1 ? t0 : t1;
			}
			return 1;
		}
	}
	return 0;
}

// The separating axis test of MgcIntrLin3Box3.cpp's ray / box
// TestIntersection first, then the points.
int intersect_box(const Vector& origin, const Vector& dir, const Transform& xform, const BoxExtents& extents, Vector& hit,
	bool* inside)
{
	const Box3 box(xform, extents);

	if (inside)
	{
		*inside = false;
	}

	const Vector diff = origin - box.center;
	float dir_dot_axis[3];
	float abs_dir_dot_axis[3];
	for (int i = 0; i < 3; i++)
	{
		dir_dot_axis[i] = dot_product(dir, box.axis[i]);
		abs_dir_dot_axis[i] = fabsf(dir_dot_axis[i]);
		const float diff_dot_axis = dot_product(diff, box.axis[i]);
		if (fabsf(diff_dot_axis) > box.extent[i] && diff_dot_axis * dir_dot_axis[i] >= 0.0f)
		{
			return 0;
		}
	}

	const Vector dir_x_diff = cross_product(dir, diff);

	if (fabsf(dot_product(dir_x_diff, box.axis[0])) > box.extent[1] * abs_dir_dot_axis[2] + box.extent[2] * abs_dir_dot_axis[1])
	{
		return 0;
	}
	if (fabsf(dot_product(dir_x_diff, box.axis[1])) > box.extent[0] * abs_dir_dot_axis[2] + box.extent[2] * abs_dir_dot_axis[0])
	{
		return 0;
	}
	if (fabsf(dot_product(dir_x_diff, box.axis[2])) > box.extent[1] * abs_dir_dot_axis[0] + box.extent[0] * abs_dir_dot_axis[1])
	{
		return 0;
	}

	int quantity = 0;
	Vector points[2];
	find_intersection(origin, dir, box, quantity, points);
	if (quantity == 1)
	{
		if (inside)
		{
			*inside = true;
		}
		hit = points[0];
		return 1;
	}

	// The nearer of the two.
	const Vector d0 = points[0] - origin;
	const Vector d1 = points[1] - origin;
	hit = d0.magnitude_squared() < d1.magnitude_squared() ? points[0] : points[1];
	return 1;
}

int boxes_collide(const Transform& a, const BoxExtents& box_a, const Transform& b, const BoxExtents& box_b)
{
	const Box3 box0(a, box_a);
	const Box3 box1(b, box_b);
	return test_intersection(box0, box1);
}

// The first point at which the ray meets the capsule in front of the
// origin. (As shipped: without one, 'hit' is given a point that was never
// set; the callers do not read it then.)
int intersect_capsule(const Vector& origin, const Vector& dir, const Capsule& capsule, Vector& hit)
{
	float t[2];
	const int count = find(origin, dir, capsule, t);
	int quantity = 0;
	Vector points[2];
	for (int i = 0; i < count; i++)
	{
		if (t[i] >= 0.0f)
		{
			points[quantity++] = t[i] * dir + origin;
		}
	}
	hit = points[0];
	return quantity > 0;
}

// The squared distance from the axis segment (Magic Software's
// SqrDistance(Vector3, Segment3)) against the squared radius.
int in_capsule(const Vector& point, const Capsule& capsule)
{
	Vector diff = point - capsule.axis.start;
	float t = dot_product(diff, capsule.axis.delta);
	if (t > 0.0f)
	{
		const float sqr_length = capsule.axis.delta.magnitude_squared();
		if (t >= sqr_length)
		{
			diff -= capsule.axis.delta;
		}
		else
		{
			t /= sqr_length;
			diff -= t * capsule.axis.delta;
		}
	}
	return diff.magnitude_squared() <= capsule.radius * capsule.radius;
}
