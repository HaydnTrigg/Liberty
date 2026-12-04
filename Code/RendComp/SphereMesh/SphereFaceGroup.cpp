#include "SphereFaceGroup.h"

#include <math.h>

/*
 * SphereFaceGroup.cpp
 *
 * rendcomp.dll - the tessellation of one side of a SphereMesh.
 *
 * Ported from the shipped rendcomp.dll (0x6C2C640 - 0x6C2D330, dalibs
 * Src/RendComp/SphereMesh). The original does its arithmetic on the x87,
 * which the game runs in single precision (Direct3D sets it up that way), so
 * here everything is kept in float and in the order of the original: the
 * vertices come out bit for bit the same. That is also why the squares under
 * the square roots are not always added in the same order.
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// Signs of the corners of each cube face, in the order the patch is laid out:
// (u,v) = (0,0), (1,0), (0,1) and (1,1).
static const float g_patchCorners[6][4][3] =
{
	{ { -1.0f, -1.0f,  1.0f }, {  1.0f, -1.0f,  1.0f }, { -1.0f,  1.0f,  1.0f }, {  1.0f,  1.0f,  1.0f } },	// +Z
	{ {  1.0f, -1.0f,  1.0f }, {  1.0f, -1.0f, -1.0f }, {  1.0f,  1.0f,  1.0f }, {  1.0f,  1.0f, -1.0f } },	// +X
	{ {  1.0f, -1.0f, -1.0f }, { -1.0f, -1.0f, -1.0f }, {  1.0f,  1.0f, -1.0f }, { -1.0f,  1.0f, -1.0f } },	// -Z
	{ { -1.0f, -1.0f, -1.0f }, { -1.0f, -1.0f,  1.0f }, { -1.0f,  1.0f, -1.0f }, { -1.0f,  1.0f,  1.0f } },	// -X
	{ { -1.0f,  1.0f,  1.0f }, {  1.0f,  1.0f,  1.0f }, { -1.0f,  1.0f, -1.0f }, {  1.0f,  1.0f, -1.0f } },	// +Y
	{ { -1.0f, -1.0f, -1.0f }, {  1.0f, -1.0f, -1.0f }, { -1.0f, -1.0f,  1.0f }, {  1.0f, -1.0f,  1.0f } },	// -Y
};

// One over the length of (a, b, c). The squares are added in the order given,
// which decides the last bit of the result.
static inline float inverse_length(float a, float b, float c)
{
	return 1.0f / sqrtf(a * a + b * b + c * c);
}

// The two ends of the row of the patch at v: points on the left and the right
// edge of the cube face, not yet pushed out to the sphere.
static void get_row_ends(const Vector corners[4], float v, Vector& left, Vector& right)
{
	const float w = 1.0f - v;

	left.x = corners[0].x * w + corners[2].x * v;
	left.y = corners[0].y * w + corners[2].y * v;
	left.z = corners[0].z * w + corners[2].z * v;

	right.x = corners[1].x * w + corners[3].x * v;
	right.y = corners[1].y * w + corners[3].y * v;
	right.z = corners[1].z * w + corners[3].z * v;
}

// Steps a texture coordinate, keeping it on the patch.
static inline float step_coordinate(float coordinate, float step)
{
	coordinate += step;
	return (coordinate > 1.0f) ? 1.0f : coordinate;
}

//--------------------------------------------------------------------------//
// SphereFaceGroup
//--------------------------------------------------------------------------//

SphereFaceGroup::SphereFaceGroup() :
	material(NULL),
	start_vertex(0),
	num_vertices(0)
{
}

SphereFaceGroup::~SphereFaceGroup()
{
	if (material != NULL)
	{
		material->Release();
		material = NULL;
	}
}

void SphereFaceGroup::set_material(IMaterial* new_material)
{
	IMaterial* old_material = material;

	material = new_material;
	if (material != NULL)
	{
		material->AddRef();
	}

	if (old_material != NULL)
	{
		old_material->Release();
	}
}

/*
 * The vertex is the blend of the two row ends, pushed out to the unit sphere:
 * that is its normal, and the normal times the radius its position. The
 * texture coordinates are simply the position on the patch.
 */
void SphereFaceGroup::add_vertex(const Vector& left, const Vector& right, float u, float v, float radius, VertexBufferDesc* out_vertices)
{
	const U32 index = start_vertex + num_vertices;
	const float t = 1.0f - u;

	Vector normal(left.x * t + right.x * u, left.y * t + right.y * u, left.z * t + right.z * u);

	const float scale = inverse_length(normal.z, normal.y, normal.x);
	normal.x *= scale;
	normal.y *= scale;
	normal.z *= scale;

	Vector* points = static_cast<Vector*>(out_vertices->Ps.data);
	Vector* normals = static_cast<Vector*>(out_vertices->Ns.data);
	float* texture_coords = static_cast<float*>(out_vertices->MCs[0].data);

	points[index].set(normal.x * radius, normal.y * radius, normal.z * radius);
	normals[index] = normal;
	texture_coords[index * 2 + 0] = u;
	texture_coords[index * 2 + 1] = v;

	num_vertices++;
}

void SphereFaceGroup::tessellate(float radius, U32 cube_face, S32 level, U32 first_vertex, U32 max_vertices, VertexBufferDesc* out_vertices)
{
	unused(max_vertices);

	start_vertex = first_vertex;
	num_vertices = 0;

	// Unit vectors to the four corners of the face. A face number that is out
	// of range leaves them all on (1,1,1).
	const float corner = static_cast<float>(1.0 / sqrt(3.0));

	Vector corners[4];
	for (U32 i = 0; i < 4; ++i)
	{
		if (cube_face < 6)
		{
			const float* signs = g_patchCorners[cube_face][i];
			corners[i].set(corner * signs[0], corner * signs[1], corner * signs[2]);
		}
		else
		{
			corners[i].set(corner, corner, corner);
		}
	}

	// Six indices for every square of an even level, twelve for every square
	// of the level below an odd one: 6 * 2^level either way.
	indices.resize(static_cast<size_t>(6) << level);
	U16* index = indices.data();

	const S32 segments = 1 << (level / 2);		// squares along one edge
	const S32 points = segments + 1;
	const float step = 1.0f / static_cast<float>(segments);

	float v = 0.0f;

	if ((level % 2) != 0)
	{
		// Rows of 'points' vertices on the grid lines, with rows of 'segments'
		// vertices through the middles of the squares in between.
		const float half_step = step * 0.5f;
		const S32 rows = 2 * points - 1;

		for (S32 row = 0; row < rows; ++row)
		{
			Vector left, right;
			get_row_ends(corners, v, left, right);

			const float left_scale = inverse_length(left.x, left.z, left.y);
			left.x *= left_scale;
			left.y *= left_scale;
			left.z *= left_scale;

			const float right_scale = inverse_length(right.z, right.y, right.x);
			right.x *= right_scale;
			right.y *= right_scale;
			right.z *= right_scale;

			const bool middle_row = (row % 2) != 0;

			float u = middle_row ? half_step : 0.0f;
			for (S32 count = middle_row ? segments : points; count > 0; --count)
			{
				add_vertex(left, right, u, v, radius, out_vertices);
				u = step_coordinate(u, step);
			}

			v = step_coordinate(v, half_step);
		}

		// Four triangles around the middle vertex of every square.
		for (S32 row = 0; row < segments; ++row)
		{
			const S32 base = row * rows;

			for (S32 column = 0; column < segments; ++column)
			{
				const U16 top_left = static_cast<U16>(base + column);
				const U16 top_right = static_cast<U16>(base + column + 1);
				const U16 middle = static_cast<U16>(base + points + column);
				const U16 bottom_left = static_cast<U16>(base + rows + column);
				const U16 bottom_right = static_cast<U16>(base + rows + column + 1);

				*index++ = top_left;
				*index++ = top_right;
				*index++ = middle;

				*index++ = top_right;
				*index++ = bottom_right;
				*index++ = middle;

				*index++ = bottom_right;
				*index++ = bottom_left;
				*index++ = middle;

				*index++ = bottom_left;
				*index++ = top_left;
				*index++ = middle;
			}
		}
	}
	else
	{
		for (S32 row = 0; row < points; ++row)
		{
			Vector left, right;
			get_row_ends(corners, v, left, right);

			const float left_scale = inverse_length(left.z, left.y, left.x);
			left.x *= left_scale;
			left.y *= left_scale;
			left.z *= left_scale;

			const float right_scale = inverse_length(right.z, right.y, right.x);
			right.x *= right_scale;
			right.y *= right_scale;
			right.z *= right_scale;

			float u = 0.0f;
			for (S32 column = 0; column < points; ++column)
			{
				add_vertex(left, right, u, v, radius, out_vertices);
				u = step_coordinate(u, step);
			}

			v = step_coordinate(v, step);
		}

		// Two triangles a square, the diagonal alternating like a checkerboard.
		for (S32 row = 0; row < segments; ++row)
		{
			const S32 base = row * points;

			for (S32 column = 0; column < segments; ++column)
			{
				const U16 top_left = static_cast<U16>(base + column);
				const U16 top_right = static_cast<U16>(base + column + 1);
				const U16 bottom_left = static_cast<U16>(base + points + column);
				const U16 bottom_right = static_cast<U16>(base + points + column + 1);

				if (((row + column) % 2) != 0)
				{
					*index++ = top_left;
					*index++ = top_right;
					*index++ = bottom_left;

					*index++ = top_right;
					*index++ = bottom_right;
					*index++ = bottom_left;
				}
				else
				{
					*index++ = top_left;
					*index++ = bottom_right;
					*index++ = bottom_left;

					*index++ = top_left;
					*index++ = top_right;
					*index++ = bottom_right;
				}
			}
		}
	}
}
