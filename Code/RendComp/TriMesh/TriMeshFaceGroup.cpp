#include "TriMeshFaceGroup.h"
#include "VertexBufferDescUtil.h"

#include <string.h>

/*
 * TriMeshFaceGroup.cpp
 *
 * rendcomp.dll - the face groups of a TriMesh archetype.
 *
 * Ported from the shipped rendcomp.dll, 0x6C276A0 - 0x6C292AF (dalibs
 * Src/RendComp/TriMesh/TriMeshFaceGroup.cpp; an older version is in the
 * Conquest tree).
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// Which side of the plane dot(normal, p) + plane_d = 0 a point is on. The
// products are summed in the order the shipped code sums them.
static inline FaceStatus GetPointSide(const Vector& p, const Vector& normal, float plane_d)
{
	return (p.z * normal.z + p.y * normal.y + normal.x * p.x > -plane_d) ? PS_FRONT : PS_BACK;
}

// Where the element of a vertex is in the data of an item.
static inline const void* GetItemElement(const VertexBufferItemDesc& item, U32 vertex)
{
	return static_cast<const U8*>(item.data) + item.stride * item.indices[vertex];
}

//--------------------------------------------------------------------------//
// TriMeshFaceGroup
//--------------------------------------------------------------------------//

TriMeshFaceGroup::TriMeshFaceGroup() :
	primitive_type(D3DPT_TRIANGLELIST),
	material_id(0),
	extended_context(NULL),
	min_vertex_index(0),
	max_vertex_index(0),
	face_indices(NULL),
	num_face_indices(0),
	edge_indices(NULL),
	edge_angles(NULL),
	num_edge_indices(0),
	current_vertex_desc(NULL),
	shared_vertex_desc(NULL),
	extra_counts(NULL),
	extra_items(NULL),
	render_order(TM_RO_NO_MATERIAL)
{
}

TriMeshFaceGroup::TriMeshFaceGroup(const TriMeshFaceGroup& fg) :
	TriMeshFaceGroup()
{
	operator=(fg);
}

TriMeshFaceGroup::~TriMeshFaceGroup()
{
	set_edges(0, NULL, NULL);

	if (current_vertex_desc != shared_vertex_desc)
	{
		FreeVertexBufferDesc(*current_vertex_desc);
		delete current_vertex_desc;
	}

	current_vertex_desc = NULL;
	shared_vertex_desc = NULL;

	free_extra_elements();

	delete[] face_indices;
}

/*
 * A copy shares the shared description with the original and gets a copy of
 * a description the original has for itself. A description of its own the
 * group had before is not freed (the copy constructor is the only user).
 */
TriMeshFaceGroup& TriMeshFaceGroup::operator=(const TriMeshFaceGroup& fg)
{
	set_face_indices(fg.num_face_indices, fg.face_indices);
	set_edges(fg.num_edge_indices, fg.edge_indices, fg.edge_angles);

	primitive_type = fg.primitive_type;

	min_vertex_index = fg.min_vertex_index;
	max_vertex_index = fg.max_vertex_index;

	material_id = fg.material_id;
	material = fg.material;
	extended_context = fg.extended_context;

	shared_vertex_desc = fg.shared_vertex_desc;

	render_order = fg.render_order;

	if (fg.current_vertex_desc != fg.shared_vertex_desc)
	{
		current_vertex_desc = new VertexBufferDesc;
		memset(current_vertex_desc, 0, sizeof(VertexBufferDesc));

		CopyVertexBufferDesc(*fg.current_vertex_desc, *current_vertex_desc);
	}
	else
	{
		current_vertex_desc = fg.current_vertex_desc;
	}

	if (fg.extra_items)
	{
		if (extra_items)
		{
			for (int i = 0; i < TM_NUM_EXTRA_ELEMENTS; i++)
			{
				FreeVertexBufferItemDesc(extra_items[i]);
			}
		}
		else
		{
			alloc_extra_elements();
		}

		for (int i = 0; i < TM_NUM_EXTRA_ELEMENTS; i++)
		{
			extra_counts[i] = fg.extra_counts[i];
			CopyVertexBufferItemDesc(fg.extra_items[i], extra_items[i], fg.extra_counts[i]);
		}
	}
	else if (extra_items)
	{
		free_extra_elements();
	}

	return *this;
}

void TriMeshFaceGroup::set_face_indices(U32 num_indices, const U16* indices)
{
	delete[] face_indices;
	face_indices = NULL;

	if (num_indices)
	{
		face_indices = new U16[num_indices];
		memcpy(face_indices, indices, num_indices * sizeof(U16));
	}

	min_vertex_index = 0;
	max_vertex_index = 0;

	num_face_indices = num_indices;
}

void TriMeshFaceGroup::set_edges(U32 num_indices, const U16* indices, const float* angles)
{
	delete[] edge_indices;
	edge_indices = NULL;

	delete[] edge_angles;
	edge_angles = NULL;

	num_edge_indices = 0;

	if (num_indices)
	{
		edge_indices = new U16[num_indices];
		memcpy(edge_indices, indices, num_indices * sizeof(U16));

		if (angles)
		{
			edge_angles = new float[num_indices / 2];
			memcpy(edge_angles, angles, (num_indices / 2) * sizeof(float));
		}

		num_edge_indices = num_indices;
	}
}

void TriMeshFaceGroup::set_min_max_info(void)
{
	clear_min_max_info();

	U16* indices = face_indices;
	const U32 num_indices = num_face_indices;

	// (the shipped code reads the first and the last index of a group without
	// faces all the same)
	if (num_indices == 0)
	{
		return;
	}

	// this initialization is just to make less of the if's below be true
	const U16 first = indices[0];
	const U16 last = indices[num_indices - 1];
	min_vertex_index = (first < last) ? first : last;
	max_vertex_index = (first < last) ? last : first;

	for (U32 fi = 0; fi < num_indices; fi++)
	{
		if (indices[fi] < min_vertex_index)
		{
			min_vertex_index = indices[fi];
		}
		else if (indices[fi] > max_vertex_index)
		{
			max_vertex_index = indices[fi];
		}
	}

	for (U32 fi = 0; fi < num_indices; fi++)
	{
		indices[fi] -= static_cast<U16>(min_vertex_index);
	}
}

void TriMeshFaceGroup::clear_min_max_info(void)
{
	if (min_vertex_index)
	{
		for (U32 fi = 0; fi < num_face_indices; fi++)
		{
			face_indices[fi] += static_cast<U16>(min_vertex_index);
		}

		min_vertex_index = 0;
	}
}

void TriMeshFaceGroup::copy_face_group_style(const TriMeshFaceGroup& src)
{
	primitive_type = src.primitive_type;

	material_id = src.material_id;
	material = src.material;
	extended_context = src.extended_context;
}

void TriMeshFaceGroup::make_used_data_local(void)
{
	if (current_vertex_desc != shared_vertex_desc)
	{
		return;		// the group has a description of its own already
	}

	current_vertex_desc = new VertexBufferDesc;
	memset(current_vertex_desc, 0, sizeof(VertexBufferDesc));

	TriMeshFaceGroup* fg = this;

	// When the group uses everything the shared description holds there is
	// nothing to leave out and the group should get a plain copy of it. The
	// shipped code tests for a result of 1 here, which CompactVertexBufferDesc
	// never returns, so that copy is never made and such a group is left with
	// an empty description. Kept as it is.
	if (CompactVertexBufferDesc(&fg, 1, shared_vertex_desc, current_vertex_desc) == 1)
	{
		CopyVertexBufferDesc(*shared_vertex_desc, *current_vertex_desc);
	}
}

void TriMeshFaceGroup::copy_selected_faces(const TriMeshFaceGroup& src, const FaceStatus* status_list, FaceStatus selected, int count)
{
	num_face_indices = 3 * count;
	face_indices = new U16[num_face_indices];

	U32 f_id = 0;
	for (U32 src_f_id = 0; src_f_id < src.num_face_indices / 3; src_f_id++)
	{
		if (status_list[src_f_id] == selected)
		{
			face_indices[3 * f_id] = src.face_indices[3 * src_f_id];
			face_indices[3 * f_id + 1] = src.face_indices[3 * src_f_id + 1];
			face_indices[3 * f_id + 2] = src.face_indices[3 * src_f_id + 2];

			f_id++;
		}
	}

	make_used_data_local();
}

// The face indices are used as they are, without min_vertex_index, here as in
// the shipped code.
FaceStatus TriMeshFaceGroup::get_face_side(int f_id, const Vector& plane_normal, float plane_d) const
{
	const VertexBufferItemDesc& points = current_vertex_desc->Ps;
	const U16* f_indices = face_indices + 3 * f_id;

	const Vector& v0 = *static_cast<const Vector*>(GetItemElement(points, f_indices[0]));
	const Vector& v1 = *static_cast<const Vector*>(GetItemElement(points, f_indices[1]));
	const Vector& v2 = *static_cast<const Vector*>(GetItemElement(points, f_indices[2]));

	const FaceStatus vs0 = GetPointSide(v0, plane_normal, plane_d);
	const FaceStatus vs1 = GetPointSide(v1, plane_normal, plane_d);
	const FaceStatus vs2 = GetPointSide(v2, plane_normal, plane_d);

	if (vs0 == PS_FRONT)
	{
		if (vs1 == PS_FRONT)
		{
			return (vs2 == PS_FRONT) ? PS_FRONT : (PS_SPAN | PS_SPAN01_2);
		}
		else
		{
			return (vs2 == PS_FRONT) ? (PS_SPAN | PS_SPAN02_1) : (PS_SPAN | PS_SPAN0_12);
		}
	}
	else
	{
		if (vs1 == PS_BACK)
		{
			return (vs2 == PS_BACK) ? PS_BACK : (PS_SPAN | PS_SPAN2_01);
		}
		else
		{
			return (vs2 == PS_BACK) ? (PS_SPAN | PS_SPAN1_02) : (PS_SPAN | PS_SPAN12_0);
		}
	}
}

//--------------------------------------------------------------------------//
// Splitting faces
//--------------------------------------------------------------------------//

#define SPLIT_MIDDLE	(-1)	// the new vertex in the middle of the cut edge

namespace
{

// The vertex elements distribute_split_faces carries over, from the vertex
// format of the group being split.
struct SplitElements
{
	bool normals;
	bool mc0s;
	bool mc1s;
	bool c0s;
};

// A corner of one of the two halves of a face: where each of its elements is.
struct SplitVertex
{
	const void* point;
	const void* normal;
	const void* mc0;
	const void* mc1;
	const void* c0;
};

// How a face that spans the plane is cut in two: from the middle of the edge
// that crosses the plane to the corner opposite it. The halves are given by
// the corners of the face they are made of (SPLIT_MIDDLE for the new vertex),
// in drawing order.
struct SplitPattern
{
	int			edge[2];		// the edge that is cut
	int			half_1[3];		// the half holding the first corner of the edge
	int			half_2[3];		// the half holding its second corner
	FaceStatus	half_1_front;	// the status for which half_1 is the front half
};

} // namespace

static const SplitPattern split_patterns[3] =
{
	{ { 0, 1 }, { 0, SPLIT_MIDDLE, 2 }, { SPLIT_MIDDLE, 1, 2 }, PS_SPAN0_12 },	// PS_SPAN0_12 and PS_SPAN12_0
	{ { 1, 2 }, { 0, 1, SPLIT_MIDDLE }, { SPLIT_MIDDLE, 2, 0 }, PS_SPAN1_02 },	// PS_SPAN1_02 and PS_SPAN02_1
	{ { 2, 0 }, { 1, 2, SPLIT_MIDDLE }, { SPLIT_MIDDLE, 0, 1 }, PS_SPAN2_01 },	// PS_SPAN2_01 and PS_SPAN01_2
};

// Makes room for add_cnt more face indices.
static void GrowFaceIndices(TriMeshFaceGroup& fg, const U32 add_cnt)
{
	U16* new_indices = new U16[fg.num_face_indices + add_cnt];
	if (fg.num_face_indices)
	{
		memcpy(new_indices, fg.face_indices, fg.num_face_indices * sizeof(U16));
	}
	delete[] fg.face_indices;
	fg.face_indices = new_indices;
}

// Gives a face group that is still on its shared description an empty one of
// its own, laid out like src.
static void MakeSplitDescUnique(TriMeshFaceGroup& fg, const VertexBufferDesc& src)
{
	if (fg.shared_vertex_desc != fg.current_vertex_desc)
	{
		return;
	}

	fg.current_vertex_desc = new VertexBufferDesc;
	memset(fg.current_vertex_desc, 0, sizeof(VertexBufferDesc));

	fg.current_vertex_desc->flags = src.flags;
	fg.current_vertex_desc->vertex_format = src.vertex_format;

	fg.current_vertex_desc->Ps.size = src.Ps.size;
	fg.current_vertex_desc->Ps.stride = src.Ps.stride;
	fg.current_vertex_desc->Ns.size = src.Ns.size;
	fg.current_vertex_desc->Ns.stride = src.Ns.stride;
	fg.current_vertex_desc->MCs[0].size = src.MCs[0].size;
	fg.current_vertex_desc->MCs[0].stride = src.MCs[0].stride;
	fg.current_vertex_desc->MCs[1].size = src.MCs[1].size;
	fg.current_vertex_desc->MCs[1].stride = src.MCs[1].stride;
	fg.current_vertex_desc->C0s.size = src.C0s.size;
	fg.current_vertex_desc->C0s.stride = src.C0s.stride;
}

// Makes room in an item for the vertices distribute_split_faces adds: the
// index list goes from old_cnt to new_cnt entries, the data gets as many
// elements more. This is not a general function.
static void GrowVertexBufferItemDesc(VertexBufferItemDesc& vbi, const U32 old_cnt, const U32 new_cnt)
{
	const U32 add_cnt = new_cnt - old_cnt;

	void* new_data = AllocVertexBufferItemData((vbi.count + add_cnt) * vbi.stride);
	if (vbi.count * vbi.stride)
	{
		memcpy(new_data, vbi.data, vbi.count * vbi.stride);
	}
	FreeVertexBufferItemData(vbi.data);
	vbi.data = new_data;

	U32* new_idx = new U32[new_cnt];
	if (old_cnt)
	{
		memcpy(new_idx, vbi.indices, old_cnt * sizeof(U32));
	}
	delete[] vbi.indices;
	vbi.indices = new_idx;
}

// Makes room in every item the split carries over for add_cnt more vertices.
static void GrowSplitDesc(VertexBufferDesc& vbd, const SplitElements& elements, const U32 add_cnt)
{
	GrowVertexBufferItemDesc(vbd.Ps, vbd.num_vertices, vbd.num_vertices + add_cnt);

	if (elements.normals)
	{
		GrowVertexBufferItemDesc(vbd.Ns, vbd.num_vertices, vbd.num_vertices + add_cnt);
	}

	if (elements.mc0s)
	{
		GrowVertexBufferItemDesc(vbd.MCs[0], vbd.num_vertices, vbd.num_vertices + add_cnt);
	}

	if (elements.mc1s)
	{
		GrowVertexBufferItemDesc(vbd.MCs[1], vbd.num_vertices, vbd.num_vertices + add_cnt);
	}

	if (elements.c0s)
	{
		GrowVertexBufferItemDesc(vbd.C0s, vbd.num_vertices, vbd.num_vertices + add_cnt);
	}
}

// Appends an element to the data of an item and makes it the element of
// vertex 'index'.
static inline void AddToVertexBufferItemDesc(VertexBufferItemDesc& vbi, const void* data, const U32 index)
{
	memcpy(static_cast<U8*>(vbi.data) + vbi.count * vbi.stride, data, vbi.size);
	vbi.indices[index] = vbi.count;
	vbi.count++;
}

// Appends a vertex to the description of a face group and a face index for it.
static void AddSplitVertex(TriMeshFaceGroup& fg, const SplitVertex& vertex, const SplitElements& elements)
{
	VertexBufferDesc& vbd = *fg.current_vertex_desc;

	AddToVertexBufferItemDesc(vbd.Ps, vertex.point, vbd.num_vertices);

	if (elements.normals)
	{
		AddToVertexBufferItemDesc(vbd.Ns, vertex.normal, vbd.num_vertices);
	}

	if (elements.mc0s)
	{
		AddToVertexBufferItemDesc(vbd.MCs[0], vertex.mc0, vbd.num_vertices);
	}

	if (elements.mc1s)
	{
		AddToVertexBufferItemDesc(vbd.MCs[1], vertex.mc1, vbd.num_vertices);
	}

	if (elements.c0s)
	{
		AddToVertexBufferItemDesc(vbd.C0s, vertex.c0, vbd.num_vertices);
	}

	fg.face_indices[fg.num_face_indices] = static_cast<U16>(vbd.num_vertices);
	fg.num_face_indices++;
	vbd.num_vertices++;
}

/*
 * The texture coordinate half way between two others. Only the first
 * coordinate is: the shipped code indexes the coordinate pair where it means
 * the coordinate, so its second one is the mean of the first coordinates of
 * the two pairs that follow a and b in the data (floats 2, not 1).
 */
static inline void GetSplitTexCoord(float split[2], const void* a, const void* b)
{
	const float* uv_a = static_cast<const float*>(a);
	const float* uv_b = static_cast<const float*>(b);

	split[0] = .5f * (uv_a[0] + uv_b[0]);
	split[1] = .5f * (uv_a[2] + uv_b[2]);
}

/*
 * Each face that spans the plane becomes two triangles: it is cut from the
 * middle of the edge between the corner that is alone on its side of the plane
 * and the corner after it to the third corner, and the half with the lone
 * corner goes to that corner's side. Nothing is cut where the plane really
 * crosses the face (the halves are jagged), and the vertices of the halves
 * are not shared with anything.
 */
void TriMeshFaceGroup::distribute_split_faces(TriMeshFaceGroup& fg_front, TriMeshFaceGroup& fg_back, const FaceStatus* status_list, int count) const
{
	if (count < 1)
	{
		return;
	}

	const U32 add_cnt = 3 * count;

	GrowFaceIndices(fg_front, add_cnt);
	GrowFaceIndices(fg_back, add_cnt);

	// make dest vertex buffers unique
	MakeSplitDescUnique(fg_front, *current_vertex_desc);
	MakeSplitDescUnique(fg_back, *current_vertex_desc);

	const VertexBufferDesc& src = *current_vertex_desc;
	const U32 tex_count = src.vertex_format & D3DFVF_TEXCOUNT_MASK;

	SplitElements elements;
	elements.normals = (src.vertex_format & D3DFVF_NORMAL) != 0;
	elements.mc0s = tex_count >= D3DFVF_TEX1;
	elements.mc1s = tex_count >= D3DFVF_TEX2;
	elements.c0s = (src.vertex_format & D3DFVF_DIFFUSE) != 0;

	GrowSplitDesc(*fg_front.current_vertex_desc, elements, add_cnt);
	GrowSplitDesc(*fg_back.current_vertex_desc, elements, add_cnt);

	for (U32 f_id = 0; f_id < num_face_indices / 3; f_id++)
	{
		const FaceStatus status = status_list[f_id];

		if (!(status & PS_SPAN))
		{
			continue;
		}

		const U16* f_indices = face_indices + 3 * f_id;

		const SplitPattern* pattern;
		if (status & (PS_SPAN0_12 | PS_SPAN12_0))
		{
			pattern = &split_patterns[0];
		}
		else if (status & (PS_SPAN1_02 | PS_SPAN02_1))
		{
			pattern = &split_patterns[1];
		}
		else
		{
			pattern = &split_patterns[2];
		}

		// the corners of the face
		SplitVertex corners[3];
		for (int i = 0; i < 3; i++)
		{
			corners[i].point = GetItemElement(src.Ps, f_indices[i]);
			corners[i].normal = elements.normals ? GetItemElement(src.Ns, f_indices[i]) : NULL;
			corners[i].mc0 = elements.mc0s ? GetItemElement(src.MCs[0], f_indices[i]) : NULL;
			corners[i].mc1 = elements.mc1s ? GetItemElement(src.MCs[1], f_indices[i]) : NULL;
			corners[i].c0 = elements.c0s ? GetItemElement(src.C0s, f_indices[i]) : NULL;
		}

		// the new vertex in the middle of the cut edge
		const SplitVertex& a = corners[pattern->edge[0]];
		const SplitVertex& b = corners[pattern->edge[1]];

		Vector split_p = .5f * (*static_cast<const Vector*>(a.point) + *static_cast<const Vector*>(b.point));
		float split_mc0[2];
		float split_mc1[2];
		U32 split_c0;

		SplitVertex middle;
		middle.point = &split_p;

		// (the shipped code hands out the new point as the new normal as well)
		middle.normal = &split_p;

		middle.mc0 = split_mc0;
		if (elements.mc0s)
		{
			GetSplitTexCoord(split_mc0, a.mc0, b.mc0);
		}

		middle.mc1 = split_mc1;
		if (elements.mc1s)
		{
			GetSplitTexCoord(split_mc1, a.mc1, b.mc1);
		}

		middle.c0 = &split_c0;
		if (elements.c0s)
		{
			// (the packed colors are averaged as plain integers)
			split_c0 = (*static_cast<const U32*>(a.c0) + *static_cast<const U32*>(b.c0)) / 2;
		}

		const bool half_1_is_front = (status & pattern->half_1_front) != 0;
		const int* front_half = half_1_is_front ? pattern->half_1 : pattern->half_2;
		const int* back_half = half_1_is_front ? pattern->half_2 : pattern->half_1;

		for (int i = 0; i < 3; i++)
		{
			const int front_corner = front_half[i];
			const int back_corner = back_half[i];

			AddSplitVertex(fg_front, (front_corner == SPLIT_MIDDLE) ? middle : corners[front_corner], elements);
			AddSplitVertex(fg_back, (back_corner == SPLIT_MIDDLE) ? middle : corners[back_corner], elements);
		}
	}
}

//--------------------------------------------------------------------------//
// Elements
//--------------------------------------------------------------------------//

bool TriMeshFaceGroup::has_elements(IM_ELEMENT element_mask) const
{
	if ((element_mask & IM_E_EDGES) && (edge_indices == NULL))
		return false;

	if ((element_mask & IM_E_EDGE_ANGLES) && (edge_angles == NULL))
		return false;

	if ((element_mask & IM_E_EXTRA0S) && (extra_items == NULL || extra_items[0].indices == NULL))
		return false;

	if ((element_mask & IM_E_EXTRA1S) && (extra_items == NULL || extra_items[1].indices == NULL))
		return false;

	if ((element_mask & IM_E_EXTRA2S) && (extra_items == NULL || extra_items[2].indices == NULL))
		return false;

	if ((element_mask & IM_E_EXTRA3S) && (extra_items == NULL || extra_items[3].indices == NULL))
		return false;

	return HasElements(*current_vertex_desc, element_mask);
}

VertexBufferItemDesc* TriMeshFaceGroup::get_element_item(IM_ELEMENT element_bit) const
{
	switch (element_bit)
	{
	case IM_E_POINTS:	return &current_vertex_desc->Ps;
	case IM_E_NORMALS:	return &current_vertex_desc->Ns;
	case IM_E_UV0S:		return &current_vertex_desc->MCs[0];
	case IM_E_UV1S:		return &current_vertex_desc->MCs[1];
	case IM_E_COLOR0S:	return &current_vertex_desc->C0s;
	}

	const int extra = get_extra_element_num(element_bit);
	if (extra >= 0 && extra_items != NULL)
	{
		return &extra_items[extra];
	}

	return NULL;
}

int TriMeshFaceGroup::get_extra_element_num(IM_ELEMENT element_bit)
{
	switch (element_bit)
	{
	case IM_E_EXTRA0S:	return 0;
	case IM_E_EXTRA1S:	return 1;
	case IM_E_EXTRA2S:	return 2;
	case IM_E_EXTRA3S:	return 3;
	}

	return -1;
}

void TriMeshFaceGroup::alloc_extra_elements(void)
{
	if (extra_items == NULL)
	{
		extra_counts = new U32[TM_NUM_EXTRA_ELEMENTS];
		memset(extra_counts, 0, sizeof(U32) * TM_NUM_EXTRA_ELEMENTS);

		extra_items = new VertexBufferItemDesc[TM_NUM_EXTRA_ELEMENTS];
		memset(extra_items, 0, sizeof(VertexBufferItemDesc) * TM_NUM_EXTRA_ELEMENTS);
	}
}

void TriMeshFaceGroup::free_extra_elements(void)
{
	if (extra_items)
	{
		delete[] extra_counts;
		extra_counts = NULL;

		for (int i = 0; i < TM_NUM_EXTRA_ELEMENTS; i++)
		{
			FreeVertexBufferItemDesc(extra_items[i]);
		}

		delete[] extra_items;
		extra_items = NULL;
	}
}

//--------------------------------------------------------------------------//
// Triangle strips
//--------------------------------------------------------------------------//

U32 TriMeshFaceGroup::strip_to_list(const U16* strip, U32 num_strip_indices, U16* list)
{
	// (the shipped code lets the triangle count wrap for a strip of less than
	// two indices)
	const U32 num_triangles = (num_strip_indices > 2) ? num_strip_indices - 2 : 0;
	U32 num_list_indices = 0;

	for (U32 t = 0; t < num_triangles; t++)
	{
		const U16 i0 = strip[t];
		const U16 i1 = strip[t + 1];
		const U16 i2 = strip[t + 2];

		if (i0 != i1 && i1 != i2 && i2 != i0)
		{
			// every other triangle of a strip winds the other way
			list[num_list_indices] = i0;
			if (t & 1)
			{
				list[num_list_indices + 1] = i2;
				list[num_list_indices + 2] = i1;
			}
			else
			{
				list[num_list_indices + 1] = i1;
				list[num_list_indices + 2] = i2;
			}
			num_list_indices += 3;
		}
	}

	return num_list_indices;
}

void TriMeshFaceGroup::convert_strip_to_list(void)
{
	if (primitive_type != D3DPT_TRIANGLESTRIP)
	{
		return;
	}

	const U32 max_list_indices = (num_face_indices > 2) ? (num_face_indices - 2) * 3 : 0;
	U16* list = new U16[max_list_indices];

	const U32 num_list_indices = strip_to_list(face_indices, num_face_indices, list);

	num_face_indices = num_list_indices;

	delete[] face_indices;
	face_indices = new U16[num_list_indices];
	memcpy(face_indices, list, num_list_indices * sizeof(U16));

	delete[] list;

	primitive_type = D3DPT_TRIANGLELIST;
}
