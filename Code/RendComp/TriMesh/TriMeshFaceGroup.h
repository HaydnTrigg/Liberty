#pragma once

#ifndef TRIMESHFACEGROUP_H
#define TRIMESHFACEGROUP_H

#include <vector>

#include "RendComp.h"
#include "IMesh.h"

/*
 * TriMeshFaceGroup.h
 *
 * A face group of a TriMesh archetype: the faces of the mesh that are drawn
 * with one material, as an index list into a vertex buffer description.
 *
 * The description is normally the one of the archetype, shared by all of its
 * face groups (shared_vertex_desc). A group that is being edited through
 * IMesh, or that came out of a split, has a description of its own instead
 * (current_vertex_desc != shared_vertex_desc) until the archetype merges the
 * groups again.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/TriMesh/
 * TriMeshFaceGroup.h; an older version is in the Conquest tree).
 */

//--------------------------------------------------------------------------//
// Splitting
//--------------------------------------------------------------------------//

// Where a face is relative to a split plane. A face that spans the plane has
// PS_SPAN set together with the flag saying which of its corners are in front
// of the plane (the ones named before the underscore).
typedef U32 FaceStatus;

const FaceStatus PS_FRONT		= 0x001;
const FaceStatus PS_BACK		= 0x002;
const FaceStatus PS_SPAN		= 0x008;

const FaceStatus PS_SPAN0_12	= 0x010;
const FaceStatus PS_SPAN1_02	= 0x020;
const FaceStatus PS_SPAN2_01	= 0x040;

const FaceStatus PS_SPAN01_2	= 0x080;
const FaceStatus PS_SPAN02_1	= 0x100;
const FaceStatus PS_SPAN12_0	= 0x200;

//--------------------------------------------------------------------------//
// Face group constants
//--------------------------------------------------------------------------//

// The vertex elements a face group can carry besides the ones of its
// VertexBufferDesc (IM_E_EXTRA0S .. IM_E_EXTRA3S).
#define TM_NUM_EXTRA_ELEMENTS	4

// The pass a face group is drawn in (TriMeshFaceGroup::render_order).
// TriMeshArchetype::hook_up works it out from the flags of the group's
// material and keeps the face groups of a mesh sorted by it.
const U32 TM_RO_BASIC			= 0;	// IMF_UNKNOWN_08 materials, neither translucent nor batched
const U32 TM_RO_BLENDED			= 1;	// IMF_UNKNOWN_08 materials that are translucent or batched
const U32 TM_RO_TWO_SIDED		= 2;	// two-sided materials
const U32 TM_RO_OTHER			= 3;	// materials without IMF_UNKNOWN_08
const U32 TM_RO_NO_MATERIAL		= 4;	// no material; what a new face group starts with
const U32 TM_NUM_RENDER_ORDERS	= 5;

//--------------------------------------------------------------------------//
// TriMeshFaceGroup
//--------------------------------------------------------------------------//

struct TriMeshFaceGroup
{
	D3DPRIMITIVETYPE		primitive_type;

	U32						material_id;			// CRC of the lower case material name, 0 for none
	COMPTR<IMaterial>		material;
	void*					extended_context;		// application specific context

	// The vertices the faces use are min_vertex_index .. max_vertex_index of
	// the description; the face indices are relative to min_vertex_index.
	U32						min_vertex_index;
	U32						max_vertex_index;

	U16*					face_indices;
	U32						num_face_indices;

	U16*					edge_indices;			// 2 per edge, into current_vertex_desc->Ps.data
	float*					edge_angles;			// 1 per edge
	U32						num_edge_indices;

	VertexBufferDesc*		current_vertex_desc;	// may or may not be the same as shared_vertex_desc
	const VertexBufferDesc*	shared_vertex_desc;

	// The extra elements, allocated together once the first one is needed.
	U32*					extra_counts;			// TM_NUM_EXTRA_ELEMENTS index list lengths
	VertexBufferItemDesc*	extra_items;			// TM_NUM_EXTRA_ELEMENTS items

	U32						render_order;			// TM_RO_*

	TriMeshFaceGroup();
	TriMeshFaceGroup(const TriMeshFaceGroup& fg);
	~TriMeshFaceGroup();
	TriMeshFaceGroup& operator=(const TriMeshFaceGroup& fg);

	// Replace the face indices / the edges with copies of the given ones.
	void set_face_indices(U32 num_indices, const U16* indices);
	void set_edges(U32 num_indices, const U16* indices, const float* angles);

	// Works out min_vertex_index and max_vertex_index and makes the face
	// indices relative to min_vertex_index.
	void set_min_max_info(void);

	// Makes the face indices absolute again.
	void clear_min_max_info(void);

	// Takes over the primitive type, the material and the context of src.
	void copy_face_group_style(const TriMeshFaceGroup& src);

	// Takes over the faces of src whose status is 'selected' (there are 'count'
	// of them) and gives the group vertex data of its own for them. src is a
	// triangle list.
	void copy_selected_faces(const TriMeshFaceGroup& src, const FaceStatus* status_list, FaceStatus selected, int count);

	// Gives the group a description of its own, holding only what its faces use
	// of the shared one.
	void make_used_data_local(void);

	// Where face f_id of the group (a triangle list) is relative to the plane
	// dot(plane_normal, p) + plane_d = 0.
	FaceStatus get_face_side(int f_id, const Vector& plane_normal, float plane_d) const;

	// Cuts the faces that span the plane (there are 'count' of them) in two and
	// adds one half to fg_front and the other to fg_back.
	void distribute_split_faces(TriMeshFaceGroup& fg_front, TriMeshFaceGroup& fg_back, const FaceStatus* status_list, int count) const;

	// Whether the group holds every element of the mask.
	bool has_elements(IM_ELEMENT element_mask) const;

	// The item that holds a vertex element of the group (IM_E_POINTS,
	// IM_E_NORMALS, IM_E_UV0S, IM_E_UV1S, IM_E_COLOR0S or one of the extra
	// elements). NULL for anything else and for an extra element while the
	// group has none.
	VertexBufferItemDesc* get_element_item(IM_ELEMENT element_bit) const;

	void alloc_extra_elements(void);
	void free_extra_elements(void);

	// Makes a triangle strip a triangle list (without its degenerate triangles).
	void convert_strip_to_list(void);

	// The number of the extra element IM_E_EXTRA0S .. IM_E_EXTRA3S, -1 for any
	// other element.
	static int get_extra_element_num(IM_ELEMENT element_bit);

	// Writes the triangles of a strip as a list, leaving out the degenerate
	// ones. 'list' has to take 3 * (num_strip_indices - 2) indices. Returns the
	// number of indices written.
	static U32 strip_to_list(const U16* strip, U32 num_strip_indices, U16* list);
};

typedef std::vector<TriMeshFaceGroup*> FaceGroupList;

//--------------------------------------------------------------------------//
// Shared vertex data
//--------------------------------------------------------------------------//

/*
 * Builds in dest (an empty description) what the given face groups use of
 * src, the description all of them index, and makes their face and edge
 * indices fit it. Returns 0 when it did that, and -1, leaving dest alone, when
 * the face groups use everything src holds. (TriMeshArchetype.cpp)
 */
int CompactVertexBufferDesc(TriMeshFaceGroup** facegroups, int num_facegroups, const VertexBufferDesc* src, VertexBufferDesc* dest);

#endif // TRIMESHFACEGROUP_H
