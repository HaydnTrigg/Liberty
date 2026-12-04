#pragma once

#ifndef DEFORMABLEPARTARCHETYPE_H
#define DEFORMABLEPARTARCHETYPE_H

#include <math.h>
#include <vector>

#include "DeformableMesh.h"

/*
 * DeformablePartArchetype.h
 *
 * The skinned mesh of a deformable part as it is loaded from a .dfm: points
 * with bone weights, vertices that refer to points and texture coordinates,
 * and face groups.
 *
 * A mesh file has two directories:
 *
 *   Face_groups	"Count" and one "Group<n>" per face group, each with a
 *					"Material_name" and either "Tristrip_indices" or
 *					"Face_indices"
 *   Geometry		"Points", "Vertex_normals", "Point_indices" (the point of
 *					every vertex), "UV0", "UV0_indices" (the texture coordinate
 *					of every vertex), "Point_bone_count", "Bone_id_chain" and
 *					"Bone_weight_chain" (the bones of every point, one after the
 *					other), and for the eyes the "UV_bone_id" family
 */

struct BoneInstance;

//--------------------------------------------------------------------------//
// Geometry
//--------------------------------------------------------------------------//

// What a bone moves: the position and the normal of a vertex, and the start of
// a vertex in the vertex buffer.
struct DfmPoint
{
	Vector	position;
	Vector	normal;
};

struct DfmTexCoord
{
	float	u, v;
};

// A vertex in the vertex buffer of a part.
struct DfmVertex
{
	DfmPoint	point;
	DfmTexCoord	uv;
};

#define DFM_VERTEX_FORMAT	(D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_TEX1)

struct DfmBoneWeight
{
	S32		bone;
	float	weight;
};

// The bones of a point: 'count' entries of the weights of the mesh.
struct DfmPointBones
{
	S32		count;
	U32		first;
};

//--------------------------------------------------------------------------//
// UV bones
//--------------------------------------------------------------------------//

// A bone that moves texture coordinates (the eyes).
struct DfmUVBone
{
	S32		bone;
	S32		num_vertices;
	float	plane_distance;
	float	x_to_u_scale;
	float	y_to_v_scale;
	float	min_du;
	float	max_du;
	float	min_dv;
	float	max_dv;

	// How far the texture coordinates move when the bone looks along 'look'
	// (in the space of its parent). Returns false when they stay where they
	// are.
	bool get_uv_offset(const Vector& look, float* du, float* dv) const
	{
		float u = x_to_u_scale * look.x * plane_distance;
		float v = look.y * y_to_v_scale * plane_distance;

		bool result = (fabs(u) > 1e-4) || (fabs(v) > 1e-4);
		if (result)
		{
			if (u < min_du)
			{
				u = min_du;
			}
			else if (u > max_du)
			{
				u = max_du;
			}

			if (v < min_dv)
			{
				v = min_dv;
			}
			else if (v > max_dv)
			{
				v = max_dv;
			}

			*du = u;
			*dv = v;
		}
		return result;
	}
};

// What a face group that a UV bone drives hands to its material while it
// renders (MaterialContext::unknown20): the EyeMaterial moves the texture
// with it.
struct DfmUVBoneContext
{
	const DfmUVBone*	uv_bone;
	BoneInstance*		bone;
	U32					num_rendered;	// counted up by the material when it moved the texture
};

//--------------------------------------------------------------------------//
// Face groups
//--------------------------------------------------------------------------//

struct DfmFaceGroup
{
	D3DPRIMITIVETYPE	primitive_type;
	COMPTR<IMaterial>	material;
	U32					min_vertex;
	U32					max_vertex;
	std::vector<U16>	indices;		// relative to min_vertex
	S32					uv_bone;		// index of the UV bone that drives this group, -1: none

	DfmFaceGroup(void) : primitive_type(D3DPT_TRIANGLELIST), min_vertex(0), max_vertex(0), uv_bone(-1)
	{
	}

	U32 num_indices(void) const
	{
		return (U32)indices.size();
	}

	// 'uv' is what the material gets as the context of the group. Returns the
	// number of vertices.
	int render(MaterialContext* mc, U32 start_index, DfmUVBoneContext* uv);
};

//--------------------------------------------------------------------------//
// DeformablePartArchetype
//--------------------------------------------------------------------------//

struct DeformablePartArchetype : public DeformableMesh
{
	std::vector<U32>				point_indices;		// per vertex: its point
	std::vector<DfmFaceGroup>		face_groups;

	std::vector<DfmPoint>			points;
	std::vector<DfmBoneWeight>		weights;
	std::vector<DfmPointBones>		point_bones;		// per point: its chain in 'weights'
	std::vector<std::vector<U16>>	bone_points;		// per bone: the points it moves
	std::vector<U8>					point_changed;		// per point: has to be skinned again
	std::vector<std::vector<U32>>	point_vertices;		// per point: the vertices that use it

	std::vector<DfmTexCoord>		uvs;
	std::vector<U32>				uv_indices;			// per vertex: its texture coordinate
	std::vector<DfmUVBone>			uv_bones;

	U32								num_skinned_points;	// statistics of the last fill_vertices()
	U32								num_skinned_bones;
	U32								num_rendered;		// ... and of the last render()

	bool							dynamic;			// the bones are followed (not just the pose of the file)

	bool							sphere_valid;
	Vector							sphere_center;
	float							sphere_radius;

	DeformablePartArchetype(const char* name);

	// 'skeleton' tells how many bones there are. Returns false when 'file' is
	// not a skinned mesh (or one that does not fit the skeleton).
	bool load(SkeletonInstance* skeleton, IFileSystem* file);

	// *** DeformableMesh methods ***

	U32 get_num_indices(void) const override;
	U32 get_num_vertices(void) const override;
	bool fill_indices(DeformableIndexBuffer* ib) override;
	bool fill_vertices(SkeletonInstance* skeleton, DeformableVertexBuffer* vb, bool all) override;
	bool get_bounding_sphere(float* radius, Vector* center) override;
	void add_statistics(DeformableStatistics* stats) const override;
	bool render(ICamera* camera, DeformablePart* part) override;

private:

	bool load_face_groups(IFileSystem* file);
	bool load_geometry(IFileSystem* file);
	bool load_uv_bones(IFileSystem* file);
	void find_eye_groups(void);
	void build_point_vertices(void);

	// The vertices as the loader has them: every vertex is a point and a
	// texture coordinate.
	void get_vertex_buffer_desc(VertexBufferDesc* desc);
};

#endif // DEFORMABLEPARTARCHETYPE_H
