#include "TriMeshArchetype.h"
#include "TriMeshInstance.h"
#include "VertexBufferDescUtil.h"

#include <math.h>
#include <string.h>

/*
 * TriMeshArchetype.cpp
 *
 * rendcomp.dll - the archetype of the TriMesh render component.
 *
 * Ported from the shipped rendcomp.dll, 0x6C22410 - 0x6C2769F (dalibs
 * Src/RendComp/TriMesh/TriMeshArchetype.cpp; an older version is in the
 * Conquest tree). The shipped code repeats the same block for every vertex
 * element; here the elements go through TriMeshFaceGroup::get_element_item
 * and a few local helpers instead.
 */

#define MESH_DIRECTORY			"Mesh"
#define GEOMETRY_DIRECTORY		"Geometry"
#define FACE_GROUPS_DIRECTORY	"Face_groups"

// The vertex elements lock_facegroup_indices builds an index list for, in the
// order it goes through them.
static const IM_ELEMENT indexed_elements[] =
{
	IM_E_POINTS,
	IM_E_NORMALS,
	IM_E_UV0S,
	IM_E_UV1S,
	IM_E_COLOR0S,
	IM_E_EXTRA0S,
	IM_E_EXTRA1S,
	IM_E_EXTRA2S,
	IM_E_EXTRA3S
};

//--------------------------------------------------------------------------//
// File readers
//--------------------------------------------------------------------------//

// Opens a file of the current directory for reading.
static HANDLE OpenChildFile(IFileSystem* IFS, const char* key)
{
	DAFILEDESC desc(key);
	return IFS->OpenChild(&desc);
}

// Reads a file that holds one value. out_type is left alone when the file is
// not there or is too short.
template <class Type>
static bool read_type(IFileSystem* IFS, const char* key, Type* out_type)
{
	HANDLE h = OpenChildFile(IFS, key);
	if (h == INVALID_HANDLE_VALUE)
	{
		return false;
	}

	Type value;
	DWORD bytes_read;
	const bool ok = IFS->ReadFile(h, &value, sizeof(Type), &bytes_read, NULL) && (bytes_read == sizeof(Type));
	if (ok)
	{
		*out_type = value;
	}

	IFS->CloseHandle(h);
	return ok;
}

// Reads a file that holds a string, at most max_string_len - 1 characters of it.
static bool read_string(IFileSystem* IFS, const char* key, U32 max_string_len, char* out_string)
{
	HANDLE h = OpenChildFile(IFS, key);
	if (h == INVALID_HANDLE_VALUE)
	{
		return false;
	}

	const U32 file_size = IFS->GetFileSize(h);
	const U32 bytes_to_read = __min(file_size, max_string_len - 1);

	DWORD bytes_read;
	const bool ok = IFS->ReadFile(h, out_string, bytes_to_read, &bytes_read, NULL) && (bytes_read == bytes_to_read);
	if (ok)
	{
		out_string[bytes_read] = 0;
	}

	IFS->CloseHandle(h);
	return ok;
}

/*
 * Reads a whole file as a new array of Type. Both outputs are left alone when
 * the file is not there or cannot be read.
 *
 * The file is read to its end whether or not it ends on an element boundary,
 * as the shipped reader does (into an array of whole elements only, which
 * such a file overruns); here the array has room for a cut off last element.
 */
template <class Type>
static bool ReadAllocVector(IFileSystem* IFS, const char* key, U32& num_elements, Type*& out_chunk)
{
	HANDLE h = OpenChildFile(IFS, key);
	if (h == INVALID_HANDLE_VALUE)
	{
		return false;
	}

	const DWORD file_size = IFS->GetFileSize(h);

	Type* chunk = new Type[(file_size + sizeof(Type) - 1) / sizeof(Type)];

	DWORD bytes_read;
	const bool ok = IFS->ReadFile(h, chunk, file_size, &bytes_read, NULL) != FALSE;
	if (ok)
	{
		num_elements = file_size / sizeof(Type);
		out_chunk = chunk;
	}
	else
	{
		delete[] chunk;
	}

	IFS->CloseHandle(h);
	return ok;
}

// Reads a whole file as the data of a vertex buffer item whose elements are
// element_size bytes.
static bool ReadAllocItemData(IFileSystem* IFS, const char* key, U32 element_size, U32& num_elements, void*& out_data)
{
	U32 num_bytes;
	U8* bytes;

	if (!ReadAllocVector(IFS, key, num_bytes, bytes))
	{
		return false;
	}

	num_elements = num_bytes / element_size;
	out_data = bytes;
	return true;
}

/*
 * Reads a vertex element the mesh may have: its data and, when there is any,
 * its index list - one index for each vertex of the mesh, which is where the
 * vertex count comes from. Returns whether the mesh has the element.
 */
static bool LoadItem(IFileSystem* IFS, const char* data_key, const char* indices_key, U32 element_size, VertexBufferItemDesc& item, U32& num_vertices)
{
	void* data = NULL;
	ReadAllocItemData(IFS, data_key, element_size, item.count, data);

	if (item.count == 0)
	{
		FreeVertexBufferItemData(data);		// (a file without one whole element)
		return false;
	}

	item.data = data;
	item.stride = element_size;
	item.size = element_size;

	ReadAllocVector(IFS, indices_key, num_vertices, item.indices);
	return true;
}

//--------------------------------------------------------------------------//
// Vertex buffer item helpers
//--------------------------------------------------------------------------//

/*
 * Replaces the data of an item with 'count' elements of 'size' bytes that are
 * 'stride' bytes apart in 'data'. They are stored packed, yet the item is
 * given the stride they came with, as in the shipped code.
 */
static void SetItemData(VertexBufferItemDesc& item, const void* data, U32 stride, U32 size, U32 count)
{
	if (count * size > item.count * item.size)
	{
		FreeVertexBufferItemData(item.data);
		item.data = AllocVertexBufferItemData(count * size);
	}

	if (stride == size)
	{
		memcpy(item.data, data, count * stride);
	}
	else
	{
		for (U32 i = 0; i < count; i++)
		{
			memcpy(static_cast<U8*>(item.data) + i * size, static_cast<const U8*>(data) + i * stride, size);
		}
	}

	item.stride = stride;
	item.count = count;
	item.size = size;
}

// Sets an item of merged vertex data up for 'count' elements laid out like
// the ones of 'like', with an index list of index_cnt entries.
static void AllocMergedItem(VertexBufferItemDesc& merged, const VertexBufferItemDesc& like, U32 count, U32 index_cnt)
{
	merged.count = count;
	merged.size = like.size;
	merged.stride = like.stride;
	merged.indices = new U32[index_cnt];
	merged.data = AllocVertexBufferItemData(count * like.stride);
}

// Adds the item of one face group to merged vertex data: its index list (one
// index per vertex of the group) goes to index_offset, its elements go to
// data_offset. element_size bytes are copied of each element.
static void AppendMergedItem(VertexBufferItemDesc& merged, const VertexBufferItemDesc& item, U32 num_vertices, U32 index_offset, U32 data_offset, U32 element_size)
{
	for (U32 i = 0; i < num_vertices; i++)
	{
		merged.indices[i + index_offset] = item.indices[i] + data_offset;
	}

	for (U32 i = 0; i < item.count; i++)
	{
		memcpy(static_cast<U8*>(merged.data) + (i + data_offset) * merged.stride, static_cast<const U8*>(item.data) + i * item.stride, element_size);
	}
}

//--------------------------------------------------------------------------//
// Compacting vertex data
//--------------------------------------------------------------------------//

// The marks of a remap table before MakeMap numbers what is in use.
#define REMAP_UNUSED	(-1)
#define REMAP_USED		(-2)

static int* AllocRemapTable(U32 count)
{
	int* table = new int[count];
	memset(table, 0xff, count * sizeof(int));		// REMAP_UNUSED
	return table;
}

// Marks the element a vertex uses, counting the elements in use. Nothing
// happens for an element the vertex format does not have (no table).
static inline void MarkUsed(int* remap, const VertexBufferItemDesc& item, U32 vertex, U32& used_cnt)
{
	if (remap && remap[item.indices[vertex]] == REMAP_UNUSED)
	{
		remap[item.indices[vertex]] = REMAP_USED;
		used_cnt++;
	}
}

// Numbers the entries of the list that hold 'key' in the order they come and
// returns how many there are.
static int MakeMap(int* list, const int count, const int key)
{
	if (list == NULL)
	{
		return 0;	// (the shipped code walks 'count' entries of no list here)
	}

	int new_id = 0;
	for (int i = 0; i < count; i++)
	{
		if (list[i] == key)
		{
			list[i] = new_id;
			new_id++;
		}
	}

	return new_id;
}

/*
 * Builds the compacted copy of an item. remap_indices says where each vertex
 * of the source goes and remap_data where each of its elements goes, with
 * negative entries for the ones that are left out.
 */
static void Remap(const VertexBufferItemDesc& src_idesc, const int src_idx_cnt,
				  VertexBufferItemDesc& dest_idesc, const int dest_idx_cnt, const int dest_data_cnt,
				  const int* remap_indices, const int* remap_data)
{
	dest_idesc.size = src_idesc.size;
	dest_idesc.stride = src_idesc.size;		// NOT stride!
	dest_idesc.indices = new U32[dest_idx_cnt];
	dest_idesc.count = dest_data_cnt;
	dest_idesc.data = AllocVertexBufferItemData(dest_idesc.count * dest_idesc.stride);

	// indices
	for (int id = 0; id < src_idx_cnt; id++)
	{
		if (remap_indices[id] >= 0)
		{
			dest_idesc.indices[remap_indices[id]] = remap_data[src_idesc.indices[id]];
		}
	}

	// data
	for (U32 id = 0; id < src_idesc.count; id++)
	{
		if (remap_data[id] >= 0)
		{
			memcpy(static_cast<U8*>(dest_idesc.data) + remap_data[id] * dest_idesc.stride,
				   static_cast<const U8*>(src_idesc.data) + id * src_idesc.stride, src_idesc.size);
		}
	}
}

int CompactVertexBufferDesc(TriMeshFaceGroup** facegroups, int num_facegroups, const VertexBufferDesc* src, VertexBufferDesc* dest)
{
	const VertexBufferItemDesc& points = src->Ps;
	const VertexBufferItemDesc& normals = src->Ns;
	const VertexBufferItemDesc& mc0s = src->MCs[0];
	const VertexBufferItemDesc& mc1s = src->MCs[1];
	const VertexBufferItemDesc& c0s = src->C0s;

	const U32 tex_count = src->vertex_format & D3DFVF_TEXCOUNT_MASK;

	int* remap_indices = AllocRemapTable(src->num_vertices);
	int* remap_points = (src->vertex_format & D3DFVF_XYZ) ? AllocRemapTable(points.count) : NULL;
	int* remap_normals = (src->vertex_format & D3DFVF_NORMAL) ? AllocRemapTable(normals.count) : NULL;
	int* remap_mc0s = (tex_count >= D3DFVF_TEX1) ? AllocRemapTable(mc0s.count) : NULL;
	int* remap_mc1s = (tex_count >= D3DFVF_TEX2) ? AllocRemapTable(mc1s.count) : NULL;
	int* remap_c0s = (src->vertex_format & D3DFVF_DIFFUSE) ? AllocRemapTable(c0s.count) : NULL;

	// mark used indices and data
	U32 used_index_cnt = 0;
	U32 used_point_cnt = 0;
	U32 used_normal_cnt = 0;
	U32 used_mc0_cnt = 0;
	U32 used_mc1_cnt = 0;
	U32 used_c0_cnt = 0;

	for (int g = 0; g < num_facegroups; g++)
	{
		TriMeshFaceGroup* fg = facegroups[g];

		fg->clear_min_max_info();

		for (U32 fi = 0; fi < fg->num_face_indices; fi++)
		{
			const U32 id = fg->face_indices[fi];

			if (remap_indices[id] == REMAP_UNUSED)
			{
				remap_indices[id] = REMAP_USED;
				used_index_cnt++;

				MarkUsed(remap_points, points, id, used_point_cnt);
				MarkUsed(remap_normals, normals, id, used_normal_cnt);
				MarkUsed(remap_mc0s, mc0s, id, used_mc0_cnt);
				MarkUsed(remap_mc1s, mc1s, id, used_mc1_cnt);
				MarkUsed(remap_c0s, c0s, id, used_c0_cnt);
			}
		}
	}

	const bool all_used =
		used_index_cnt == src->num_vertices &&
		used_point_cnt == points.count &&
		used_normal_cnt == normals.count &&
		used_mc0_cnt == mc0s.count &&
		used_mc1_cnt == mc1s.count &&
		used_c0_cnt == c0s.count;

	if (!all_used)
	{
		dest->flags = src->flags;
		dest->vertex_format = src->vertex_format;

		// create remap tables
		MakeMap(remap_indices, src->num_vertices, REMAP_USED);
		MakeMap(remap_points, points.count, REMAP_USED);
		MakeMap(remap_normals, normals.count, REMAP_USED);
		MakeMap(remap_mc0s, mc0s.count, REMAP_USED);
		MakeMap(remap_mc1s, mc1s.count, REMAP_USED);
		MakeMap(remap_c0s, c0s.count, REMAP_USED);

		// reindex the face groups; their edges index the points
		for (int g = 0; g < num_facegroups; g++)
		{
			TriMeshFaceGroup* fg = facegroups[g];

			for (U32 fi = 0; fi < fg->num_face_indices; fi++)
			{
				fg->face_indices[fi] = static_cast<U16>(remap_indices[fg->face_indices[fi]]);
			}

			for (U32 ei = 0; ei < fg->num_edge_indices; ei++)
			{
				fg->edge_indices[ei] = static_cast<U16>(remap_points[fg->edge_indices[ei]]);
			}

			fg->set_min_max_info();
		}

		dest->num_vertices = used_index_cnt;

		// create and reindex the data
		if (remap_points)
		{
			Remap(points, src->num_vertices, dest->Ps, used_index_cnt, used_point_cnt, remap_indices, remap_points);
		}

		if (remap_normals)
		{
			Remap(normals, src->num_vertices, dest->Ns, used_index_cnt, used_normal_cnt, remap_indices, remap_normals);
		}

		if (remap_mc0s)
		{
			Remap(mc0s, src->num_vertices, dest->MCs[0], used_index_cnt, used_mc0_cnt, remap_indices, remap_mc0s);
		}

		if (remap_mc1s)
		{
			Remap(mc1s, src->num_vertices, dest->MCs[1], used_index_cnt, used_mc1_cnt, remap_indices, remap_mc1s);
		}

		if (remap_c0s)
		{
			Remap(c0s, src->num_vertices, dest->C0s, used_index_cnt, used_c0_cnt, remap_indices, remap_c0s);
		}
	}

	delete[] remap_indices;
	delete[] remap_points;
	delete[] remap_normals;
	delete[] remap_mc0s;
	delete[] remap_mc1s;
	delete[] remap_c0s;

	if (all_used)
	{
		// nothing to leave out; the face indices are made relative again
		for (int g = 0; g < num_facegroups; g++)
		{
			facegroups[g]->set_min_max_info();
		}

		return -1;
	}

	return 0;
}

//--------------------------------------------------------------------------//
// TriMeshArchetype
//--------------------------------------------------------------------------//

TriMeshArchetype::TriMeshArchetype()
{
	locked_facegroup = 0;
	locked_index_elements = 0;
	locked_point_indices = NULL;
	locked_normal_indices = NULL;
	locked_uv0_indices = NULL;
	locked_uv1_indices = NULL;
	locked_color0_indices = NULL;
	locked_edge_angle_indices = NULL;
	for (int i = 0; i < TM_NUM_EXTRA_ELEMENTS; i++)
	{
		locked_extra_indices[i] = NULL;
	}

	vertex_buffer = 0;

	memset(&vertex_buffer_desc, 0, sizeof(vertex_buffer_desc));

	path[0] = 0;

	initialize();
}

TriMeshArchetype::~TriMeshArchetype()
{
	cleanup();
}

//--------------------------------------------------------------------------//
// IDAComponent
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::QueryInterface(const C8* interface_name, void** instance)
{
	if (strcmp(interface_name, IID_IMesh) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IMatHookUp) == 0)
	{
		*instance = static_cast<IMatHookUp*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IRenderableMesh) == 0)
	{
		*instance = static_cast<IRenderableMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IDAComponent) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}

	return GR_GENERIC;
}

U32 TriMeshArchetype::AddRef(void)
{
	return 1;	// artificially ref counted.
}

U32 TriMeshArchetype::Release(void)
{
	return 1;
}

//--------------------------------------------------------------------------//
// IMesh
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::initialize(void)
{
	if (FAILED(cleanup()))
	{
		return GR_GENERIC;
	}

	vertex_buffer = 0;

	return GR_OK;
}

GENRESULT TriMeshArchetype::verify(void)
{
	return GR_OK;
}

GENRESULT TriMeshArchetype::optimize(IM_OPTIMIZE_FLAG_BIT operations_mask)
{
	hook_up();

	if (operations_mask & IM_OF_STATIC)
	{
		release_vertex_buffer();
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::acquire_unique(U32 flags)
{
	return GR_GENERIC;
}

GENRESULT TriMeshArchetype::release_unique(void)
{
	return GR_GENERIC;
}

GENRESULT TriMeshArchetype::get_num_facegroups(U32* out_num_facegroups)
{
	*out_num_facegroups = static_cast<U32>(facegroups.size());
	return GR_OK;
}

GENRESULT TriMeshArchetype::lock_facegroup(U32 facegroup_num, IM_LOCK_MODE lock_mode)
{
	if (is_facegroup_locked())
	{
		return GR_GENERIC;	// only one facegroup allowed to be locked at once.
	}

	if (facegroup_num >= facegroups.size())
	{
		return GR_GENERIC;	// invalid facegroup number
	}

	locked_facegroup = facegroup_num;
	locked_mode = lock_mode;

	return GR_OK;
}

GENRESULT TriMeshArchetype::unlock_facegroup(void)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	unlock_facegroup_data();
	unlock_facegroup_indices();

	clear_locked_facegroup();

	if (locked_mode == IM_LM_WRITE)
	{
		rebuild_shared_data(false);
		optimize_data_sharing();
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::add_facegroup(D3DPRIMITIVETYPE primitive_type)
{
	if (is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup* fg = new TriMeshFaceGroup;

	fg->primitive_type = primitive_type;

	facegroups.push_back(fg);
	clear_locked_facegroup();

	return GR_OK;
}

/*
 * The shipped code means to refuse this while a face group is locked, but
 * assigns where it should compare: the lock is dropped instead, and the call
 * only fails for a mesh that never had a face group. The face group itself
 * is not freed.
 */
GENRESULT TriMeshArchetype::remove_facegroup(U32 facegroup_num)
{
	clear_locked_facegroup();

	if (facegroups.capacity() == 0)
	{
		return GR_GENERIC;
	}

	// (the shipped code erases whatever facegroup_num it is given)
	if (facegroup_num >= facegroups.size())
	{
		return GR_GENERIC;
	}

	facegroups.erase(facegroups.begin() + facegroup_num);

	clear_locked_facegroup();

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_primitive_type(D3DPRIMITIVETYPE* out_primitive_type)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	*out_primitive_type = get_locked_facegroup().primitive_type;

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_material(IMaterial** out_material)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup& fg = get_locked_facegroup();

	if (fg.material_id != 0)
	{
		if ((*out_material = fg.material) != NULL)
		{
			(*out_material)->AddRef();
		}
	}
	else
	{
		*out_material = NULL;
	}

	return GR_OK;
}

/*
 * The shipped code handles the references of the face group's material twice,
 * once by hand and once through the smart pointer that holds it: the material
 * that is replaced is released twice and the new one gets two references.
 * Kept as it is.
 */
GENRESULT TriMeshArchetype::set_facegroup_material(IMaterial* material)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup& fg = get_locked_facegroup();

	if (fg.material)
	{
		fg.material->Release();
		fg.material = NULL;
	}

	fg.material_id = 0;

	if (material)
	{
		char name[MATERIAL_NAME_LEN];

		fg.material = material;
		fg.material->AddRef();

		if (material->get_name(name, MATERIAL_NAME_LEN) == GR_OK)
		{
			fg.material_id = DACOM_CRC::GetCRC32(name);
		}
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_material_context(void** out_extended_context)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	*out_extended_context = get_locked_facegroup().extended_context;

	return GR_OK;
}

GENRESULT TriMeshArchetype::set_facegroup_material_context(void* extended_context)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	get_locked_facegroup().extended_context = extended_context;

	return GR_OK;
}

GENRESULT TriMeshArchetype::lock_facegroup_data(IM_ELEMENT element_mask)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (!get_locked_facegroup().has_elements(element_mask))
	{
		return GR_DATA_NOT_FOUND;
	}

	make_locked_data_local();

	return GR_OK;
}

GENRESULT TriMeshArchetype::unlock_facegroup_data(void)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::lock_facegroup_indices(IM_ELEMENT element_mask)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (!get_locked_facegroup().has_elements(element_mask))
	{
		return GR_DATA_NOT_FOUND;
	}

	make_locked_data_local();

	for (IM_ELEMENT element_bit : indexed_elements)
	{
		if ((element_mask & element_bit) && !(locked_index_elements & element_bit))
		{
			if (FAILED(lock_indices(element_bit)))
			{
				return GR_GENERIC;
			}

			locked_index_elements |= element_bit;
		}
	}

	// the edge indices are handed out as they are
	if ((element_mask & IM_E_EDGES) && !(locked_index_elements & IM_E_EDGES))
	{
		locked_index_elements |= IM_E_EDGES;
	}

	if ((element_mask & IM_E_EDGE_ANGLES) && !(locked_index_elements & IM_E_EDGE_ANGLES))
	{
		if (FAILED(lock_edge_angle_indices()))
		{
			return GR_GENERIC;
		}

		locked_index_elements |= IM_E_EDGE_ANGLES;
	}

	if ((locked_index_elements & element_mask) != element_mask)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::unlock_facegroup_indices(void)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_index_elements == 0)
	{
		return GR_OK;
	}

	for (IM_ELEMENT element_bit : indexed_elements)
	{
		if (locked_index_elements & element_bit)
		{
			unlock_indices(element_bit);
		}
	}

	if (locked_index_elements & IM_E_EDGE_ANGLES)
	{
		unlock_edge_angle_indices();
	}

	locked_index_elements = 0;

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_data(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup& fg = get_locked_facegroup();

	if (!fg.has_elements(element_bit))
	{
		return GR_GENERIC;
	}

	const VertexBufferItemDesc* item;

	switch (element_bit)
	{
	case IM_E_POINTS:
	case IM_E_NORMALS:
	case IM_E_UV0S:
	case IM_E_UV1S:
	case IM_E_COLOR0S:
		item = fg.get_element_item(element_bit);
		break;

	case IM_E_EDGES:
		// the edges index the points
		item = &fg.current_vertex_desc->Ps;
		break;

	case IM_E_EDGE_ANGLES:
		*out_data = fg.edge_angles;
		*out_stride = sizeof(float);
		*out_count = fg.num_edge_indices / 2;
		*out_size = sizeof(float);
		return GR_OK;

	case IM_E_EXTRA0S:
	case IM_E_EXTRA1S:
	case IM_E_EXTRA2S:
	case IM_E_EXTRA3S:
		item = fg.get_element_item(element_bit);
		if (item == NULL)
		{
			*out_data = NULL;
			*out_stride = 0;
			*out_count = 0;
			*out_size = 0;
			return GR_OK;
		}
		break;

	default:
		return GR_GENERIC;
	}

	*out_data = item->data;
	*out_stride = item->stride;
	*out_count = item->count;
	*out_size = item->size;

	return GR_OK;
}

GENRESULT TriMeshArchetype::set_facegroup_data(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_mode != IM_LM_WRITE)
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup& fg = get_locked_facegroup();

	switch (element_bit)
	{
	case IM_E_POINTS:
		if (count != fg.current_vertex_desc->Ps.count)
		{
			// the edges index the points
			fg.set_edges(0, NULL, NULL);
		}
		break;

	case IM_E_NORMALS:
	case IM_E_UV0S:
	case IM_E_UV1S:
	case IM_E_COLOR0S:
		break;

	case IM_E_EXTRA0S:
	case IM_E_EXTRA1S:
	case IM_E_EXTRA2S:
	case IM_E_EXTRA3S:
		if (fg.extra_items == NULL)
		{
			fg.alloc_extra_elements();
		}
		break;

	default:
		return GR_GENERIC;		// (the edges and their angles cannot be written)
	}

	SetItemData(*fg.get_element_item(element_bit), data, stride, size, count);

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_indices_count(IM_INDEX_TYPE index_type, U32* out_num_indices)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	switch (index_type)
	{
	case IM_IT_EDGES:
		*out_num_indices = get_locked_facegroup().num_edge_indices;
		return GR_OK;

	case IM_IT_FACES:
		*out_num_indices = get_locked_facegroup().num_face_indices;
		return GR_OK;
	}

	return GR_GENERIC;
}

GENRESULT TriMeshArchetype::set_facegroup_indices_count(IM_INDEX_TYPE index_type, U32 num_indices)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_mode != IM_LM_WRITE)
	{
		return GR_GENERIC;
	}

	if (locked_index_elements != 0)
	{
		return GR_GENERIC;
	}

	if (index_type != IM_IT_FACES)
	{
		return GR_GENERIC;
	}

	make_locked_data_local();

	TriMeshFaceGroup& fg = get_locked_facegroup();

	// the edges go with the old faces
	fg.set_edges(0, NULL, NULL);

	if (fg.num_face_indices != num_indices)
	{
		delete[] fg.face_indices;
		fg.face_indices = new U16[num_indices];
		fg.num_face_indices = num_indices;
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_facegroup_indices(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	TriMeshFaceGroup& fg = get_locked_facegroup();

	switch (element_bit)
	{
	case IM_E_EDGES:
		*out_indices = fg.edge_indices;
		*out_count = fg.num_edge_indices;
		return GR_OK;

	case IM_E_EDGE_ANGLES:
		*out_indices = locked_edge_angle_indices;
		*out_count = fg.num_edge_indices / 2;
		return GR_OK;
	}

	U16** locked_indices = get_locked_indices(element_bit);
	if (locked_indices == NULL)
	{
		return GR_GENERIC;
	}

	*out_indices = *locked_indices;
	*out_count = fg.num_face_indices;

	return GR_OK;
}

GENRESULT TriMeshArchetype::set_facegroup_indices(IM_ELEMENT element_bit, const U16* indices, U32 count)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_mode != IM_LM_WRITE)
	{
		return GR_GENERIC;
	}

	if (!(locked_index_elements & element_bit))
	{
		return GR_GENERIC;
	}

	if (count != get_locked_facegroup().num_face_indices)
	{
		return GR_GENERIC;
	}

	// (the edges and their angles cannot be written)
	U16** locked_indices = get_locked_indices(element_bit);
	if (locked_indices == NULL)
	{
		return GR_GENERIC;
	}

	memcpy(*locked_indices, indices, count * sizeof(U16));

	return GR_OK;
}

GENRESULT TriMeshArchetype::add_elements(IM_ELEMENT element_bits)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_mode != IM_LM_WRITE)
	{
		return GR_GENERIC;
	}

	if (locked_index_elements != 0)
	{
		return GR_GENERIC;
	}

	GENRESULT result = GR_GENERIC;

	make_locked_data_local();

	TriMeshFaceGroup& fg = get_locked_facegroup();
	VertexBufferDesc& vbd = *fg.current_vertex_desc;

	if (element_bits & IM_E_POINTS)
	{
		result = GR_OK;
		if (vbd.Ps.indices == NULL)
		{
			vbd.Ps.indices = new U32[vbd.num_vertices];
			vbd.vertex_format |= D3DFVF_XYZ;
		}
	}

	if (element_bits & IM_E_NORMALS)
	{
		result = GR_OK;
		if (vbd.Ns.indices == NULL)
		{
			vbd.Ns.indices = new U32[vbd.num_vertices];
			vbd.vertex_format |= D3DFVF_NORMAL;
		}
	}

	if (element_bits & IM_E_UV0S)
	{
		result = GR_OK;
		if (vbd.MCs[0].indices == NULL)
		{
			vbd.MCs[0].indices = new U32[vbd.num_vertices];
			vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX1;
		}
	}

	if (element_bits & IM_E_UV1S)
	{
		result = GR_OK;
		if (vbd.MCs[1].indices == NULL)
		{
			vbd.MCs[1].indices = new U32[vbd.num_vertices];
			vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX2;
		}
	}

	if (element_bits & IM_E_COLOR0S)
	{
		result = GR_OK;
		if (vbd.C0s.indices == NULL)
		{
			vbd.C0s.indices = new U32[vbd.num_vertices];
			vbd.vertex_format |= D3DFVF_DIFFUSE;
		}
	}

	for (int extra = 0; extra < TM_NUM_EXTRA_ELEMENTS; extra++)
	{
		if (element_bits & (IM_E_EXTRA0S << extra))
		{
			result = GR_OK;
			if (fg.extra_items == NULL)
			{
				fg.alloc_extra_elements();
			}
			if (fg.extra_items[extra].indices == NULL)
			{
				fg.extra_items[extra].indices = new U32[vbd.num_vertices];
				fg.extra_counts[extra] = vbd.num_vertices;
			}
		}
	}

	// the edges and their angles cannot be added
	if (element_bits & IM_E_EDGES)
	{
		result = GR_GENERIC;
	}

	if (element_bits & IM_E_EDGE_ANGLES)
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT TriMeshArchetype::remove_elements(IM_ELEMENT element_bits)
{
	if (!is_facegroup_locked())
	{
		return GR_GENERIC;
	}

	if (locked_mode != IM_LM_WRITE)
	{
		return GR_GENERIC;
	}

	if (locked_index_elements != 0)
	{
		return GR_GENERIC;
	}

	GENRESULT result = GR_GENERIC;

	make_locked_data_local();

	TriMeshFaceGroup& fg = get_locked_facegroup();
	VertexBufferDesc& vbd = *fg.current_vertex_desc;

	if (element_bits & IM_E_POINTS)
	{
		FreeVertexBufferItemDesc(vbd.Ps);
		vbd.vertex_format &= ~D3DFVF_XYZ;
		result = GR_OK;
	}

	if (element_bits & IM_E_NORMALS)
	{
		FreeVertexBufferItemDesc(vbd.Ns);
		vbd.vertex_format &= ~D3DFVF_NORMAL;
		result = GR_OK;
	}

	if (element_bits & IM_E_UV0S)
	{
		FreeVertexBufferItemDesc(vbd.MCs[0]);
		vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX0;
		result = GR_OK;
	}

	if (element_bits & IM_E_UV1S)
	{
		FreeVertexBufferItemDesc(vbd.MCs[1]);
		vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX1;
		result = GR_OK;
	}

	if (element_bits & IM_E_COLOR0S)
	{
		FreeVertexBufferItemDesc(vbd.C0s);
		vbd.vertex_format &= ~D3DFVF_DIFFUSE;
		result = GR_OK;
	}

	for (int extra = 0; extra < TM_NUM_EXTRA_ELEMENTS; extra++)
	{
		if ((element_bits & (IM_E_EXTRA0S << extra)) && fg.extra_items)
		{
			FreeVertexBufferItemDesc(fg.extra_items[extra]);
			fg.extra_counts[extra] = 0;
			result = GR_OK;
		}
	}

	if (element_bits & IM_E_EDGES)
	{
		delete[] fg.edge_indices;
		fg.edge_indices = NULL;
		if (fg.edge_angles == NULL)
		{
			fg.num_edge_indices = 0;
		}

		result = GR_OK;
	}

	if (element_bits & IM_E_EDGE_ANGLES)
	{
		delete[] fg.edge_angles;
		fg.edge_angles = NULL;
		if (fg.edge_indices == NULL)
		{
			fg.num_edge_indices = 0;
		}

		result = GR_OK;
	}

	return result;
}

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

/*
 * Looks the materials of the face groups up in the material library (again)
 * and puts the face groups in the order they are drawn in. Fails when a face
 * group ends up without a material, after doing all of that.
 */
GENRESULT TriMeshArchetype::hook_up(void)
{
	bool failed = false;

	if (!materiallibrary)
	{
		return GR_GENERIC;
	}

	FaceGroupList ordered[TM_NUM_RENDER_ORDERS];

	for (TriMeshFaceGroup* fg : facegroups)
	{
		// keeps the material the group has until the lookup is done
		COMPTR<IMaterial> old_material(fg->material);

		if (fg->material_id != 0)
		{
			CRCString name;

			name.pString = "???";
			name.CRC = fg->material_id;

			if (materiallibrary->find_material(&name, fg->material) != GR_OK)
			{
				fg->material = NULL;
				failed = true;
			}
		}
		else
		{
			fg->material = NULL;
			failed = true;
		}

		fg->render_order = TM_RO_NO_MATERIAL;

		if (fg->material)
		{
			U32 flags;

			fg->material->get_flags(&flags);

			if (flags & IMF_TWO_SIDED)
			{
				fg->render_order = TM_RO_TWO_SIDED;
			}
			else if (!(flags & IMF_UNKNOWN_08))
			{
				fg->render_order = TM_RO_OTHER;
			}
			else if (flags & (IMF_TRANSLUCENT | IMF_BATCHED))
			{
				fg->render_order = TM_RO_BLENDED;
			}
			else
			{
				fg->render_order = TM_RO_BASIC;
			}
		}

		ordered[fg->render_order].push_back(fg);
	}

	const size_t num_facegroups = facegroups.size();

	facegroups.clear();
	facegroups.reserve(num_facegroups);

	for (U32 order = 0; order < TM_NUM_RENDER_ORDERS; order++)
	{
		for (TriMeshFaceGroup* fg : ordered[order])
		{
			facegroups.push_back(fg);
		}
	}

	return failed ? GR_GENERIC : GR_OK;
}

//--------------------------------------------------------------------------//
// IRenderableMesh
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::get_num_vertices(U32* out_num_vertices)
{
	*out_num_vertices = vertex_buffer_desc.num_vertices;
	return GR_OK;
}

GENRESULT TriMeshArchetype::copy_vertices(void* dst, U32 vertex_format, U32 start_vertex, U32 num_vertices)
{
	return vbuffermanager->copy_vertex_data(dst, vertex_format, &vertex_buffer_desc, start_vertex, num_vertices);
}

// The index list is the one of the first face group.
GENRESULT TriMeshArchetype::get_num_indices(U32* out_num_indices)
{
	*out_num_indices = facegroups.front()->num_face_indices;
	return GR_OK;
}

GENRESULT TriMeshArchetype::copy_indices(U16** dst, U32 num_indices)
{
	const TriMeshFaceGroup* fg = facegroups.front();

	if (num_indices == fg->num_face_indices)
	{
		memcpy(*dst, fg->face_indices, fg->num_face_indices * sizeof(U16));
		return GR_OK;
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Loading, copying and splitting
//--------------------------------------------------------------------------//

/*
 * The lock on a face group is dropped before the face groups go, and what
 * says which one is locked is not touched after that: a mesh that had face
 * groups is left looking locked (lock_facegroup and add_facegroup fail) until
 * unlock_facegroup is called. That is how the shipped code behaves.
 */
GENRESULT TriMeshArchetype::cleanup(void)
{
	release_vertex_buffer();

	unlock_facegroup();

	centroid.zero();

	memset(bounding_box, 0, sizeof(bounding_box));

	bounding_sphere_center.zero();
	bounding_sphere_radius = -1.0f;

	for (TriMeshFaceGroup* fg : facegroups)
	{
		delete fg;
	}

	facegroups.clear();

	FreeVertexBufferDesc(vertex_buffer_desc);

	uv0_anim.cleanup();

	tm_f_flags = 0;

	locked_mode = 0;

	return GR_OK;
}

GENRESULT TriMeshArchetype::load(IFileSystem* ifs, IRenderPipeline8B* _renderpipeline, IVertexBufferManager* _vbuffermanager, IMaterialLibrary* _materiallibrary, U32 tristrips)
{
	ifs->GetAbsolutePath(path, "", MAX_PATH);

	tm_f_flags &= ~TM_F_MESH_VALID_BIT;

	if (!ifs->SetCurrentDirectory(MESH_DIRECTORY))
	{
		return GR_GENERIC;
	}

	// Set up the vertex buffer descriptor, the code below fills in the data
	// and indices
	VertexBufferDesc& vbd = vertex_buffer_desc;

	memset(&vbd, 0, sizeof(VertexBufferDesc));

	vbd.flags |= VBD_F_INDEXED;

	if (ifs->SetCurrentDirectory(GEOMETRY_DIRECTORY))
	{
		// The points are taken as they come, even if there are none. (Without
		// a "Points" file the shipped code leaves the data pointer unset.)
		ReadAllocItemData(ifs, "Points", sizeof(Vector), vbd.Ps.count, vbd.Ps.data);
		vbd.vertex_format = D3DFVF_XYZ;
		vbd.Ps.stride = sizeof(Vector);
		vbd.Ps.size = sizeof(Vector);
		ReadAllocVector(ifs, "Point_indices", vbd.num_vertices, vbd.Ps.indices);

		if (LoadItem(ifs, "Vertex_normals", "Vertex_normal_indices", sizeof(Vector), vbd.Ns, vbd.num_vertices))
		{
			vbd.vertex_format |= D3DFVF_NORMAL;
		}

		if (LoadItem(ifs, "UV0", "UV0_indices", sizeof(TexCoord), vbd.MCs[0], vbd.num_vertices))
		{
			vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX1;
		}

		if (LoadItem(ifs, "UV1", "UV1_indices", sizeof(TexCoord), vbd.MCs[1], vbd.num_vertices))
		{
			vbd.vertex_format = (vbd.vertex_format & ~D3DFVF_TEXCOUNT_MASK) | D3DFVF_TEX2;
		}

		if (LoadItem(ifs, "Color0", "Color0_indices", sizeof(U32), vbd.C0s, vbd.num_vertices))
		{
			vbd.vertex_format |= D3DFVF_DIFFUSE;
		}

		ReadAllocVector(ifs, "UV0_anim_lookup", uv0_anim.num_lookups, uv0_anim.lookup);
		if (uv0_anim.num_lookups)
		{
			U32 num_frames;

			read_type(ifs, "UV0_frame_count", &uv0_anim.frame_count);
			ReadAllocVector(ifs, "UV0_anim", num_frames, uv0_anim.frames);
			read_type(ifs, "UV0_fps", &uv0_anim.fps);
			read_type(ifs, "UV0_interpolate", &uv0_anim.interpolate);

			uv0_anim.duration = static_cast<float>(uv0_anim.frame_count - 1) / uv0_anim.fps;
		}

		ifs->SetCurrentDirectory("..");		// out of "Geometry"
	}

	if (ifs->SetCurrentDirectory(FACE_GROUPS_DIRECTORY))
	{
		U32 cnt;

		if (read_type(ifs, "Count", &cnt))
		{
			for (U32 fg = 0; fg < cnt; fg++)
			{
				if (!ifs->SetCurrentDirectory(TEMPSTR("Group%d", fg)))
				{
					continue;
				}

				char material_name[MATERIAL_NAME_LEN];

				TriMeshFaceGroup* facegroup = new TriMeshFaceGroup;

				if (read_string(ifs, "Material_name", MATERIAL_NAME_LEN, material_name))
				{
					_strlwr(material_name);
					facegroup->material_id = DACOM_CRC::GetCRC32(material_name);
				}
				else
				{
					GENERAL_WARNING("No Material_name found");
				}

				ReadAllocVector(ifs, "Tristrip_indices", facegroup->num_face_indices, facegroup->face_indices);

				if (facegroup->face_indices)
				{
					facegroup->primitive_type = D3DPT_TRIANGLESTRIP;
					if (!tristrips)
					{
						facegroup->convert_strip_to_list();
					}
				}
				else
				{
					facegroup->primitive_type = D3DPT_TRIANGLELIST;
					ReadAllocVector(ifs, "Face_indices", facegroup->num_face_indices, facegroup->face_indices);
				}

				ReadAllocVector(ifs, "Edge_indices", facegroup->num_edge_indices, facegroup->edge_indices);
				U32 num_angles;
				ReadAllocVector(ifs, "Edge_angles", num_angles, facegroup->edge_angles);

				facegroup->set_min_max_info();

				facegroup->current_vertex_desc = &vertex_buffer_desc;
				facegroup->shared_vertex_desc = facegroup->current_vertex_desc;

				facegroups.push_back(facegroup);
				clear_locked_facegroup();

				ifs->SetCurrentDirectory("..");		// out of "Group#"
			}
		}

		materiallibrary = _materiallibrary;
		renderpipeline = _renderpipeline;
		vbuffermanager = _vbuffermanager;

		hook_up();

		ifs->SetCurrentDirectory("..");		// out of "Face_groups"
	}

	ifs->SetCurrentDirectory("..");		// out of "Mesh"

	// Now we are valid
	tm_f_flags |= TM_F_MESH_VALID_BIT;

	return GR_OK;
}

GENRESULT TriMeshArchetype::clone(TriMeshArchetype** out_archetype)
{
	*out_archetype = new TriMeshArchetype;
	TriMeshArchetype& dest = **out_archetype;

	CopyVertexBufferDesc(vertex_buffer_desc, dest.vertex_buffer_desc);

	for (const TriMeshFaceGroup* fg : facegroups)
	{
		TriMeshFaceGroup* new_fg = new TriMeshFaceGroup(*fg);

		if (new_fg->current_vertex_desc == new_fg->shared_vertex_desc)
		{
			new_fg->current_vertex_desc = &dest.vertex_buffer_desc;
			new_fg->shared_vertex_desc = new_fg->current_vertex_desc;
		}
		else
		{
			new_fg->shared_vertex_desc = &dest.vertex_buffer_desc;
		}

		dest.facegroups.push_back(new_fg);
	}

	dest.tm_f_flags = tm_f_flags;
	dest.centroid = centroid;
	memcpy(dest.bounding_box, bounding_box, sizeof(bounding_box));
	dest.bounding_sphere_center = bounding_sphere_center;
	dest.bounding_sphere_radius = bounding_sphere_radius;
	strncpy(dest.path, path, MAX_PATH);

	dest.clear_locked_facegroup();

	return GR_OK;
}

/*
 * Every face group is sorted into the faces in front of the plane and the
 * ones behind it, which go to a new face group of the first and of the second
 * archetype. What happens to the faces that span the plane is up to the flags:
 * with SA_KEEP_NONE they are dropped, with SA_SPLIT_JAGGED or SA_SPLIT_EXACT
 * they are cut in two (TriMeshFaceGroup::distribute_split_faces, which does
 * the same for both), and otherwise they go to the side most of their corners
 * are on.
 */
GENRESULT TriMeshArchetype::split(const Vector& plane_normal, float plane_d, U32 split_flags, TriMeshArchetype** out_archetype_0, TriMeshArchetype** out_archetype_1) const
{
	*out_archetype_0 = new TriMeshArchetype;
	*out_archetype_1 = new TriMeshArchetype;

	TriMeshArchetype& front = **out_archetype_0;
	TriMeshArchetype& back = **out_archetype_1;

	for (TriMeshFaceGroup* src_fg_ptr : facegroups)
	{
		TriMeshFaceGroup& src_fg = *src_fg_ptr;

		// A triangle strip is a triangle list for as long as it is being split.
		// (The shipped code gives that list room for a third of the indices
		// it can take.)
		const bool is_strip = (src_fg.primitive_type == D3DPT_TRIANGLESTRIP);
		U16* strip_indices = NULL;
		U32 num_strip_indices = 0;

		if (is_strip)
		{
			strip_indices = src_fg.face_indices;
			num_strip_indices = src_fg.num_face_indices;

			const U32 max_list_indices = (num_strip_indices > 2) ? (num_strip_indices - 2) * 3 : 0;

			src_fg.face_indices = new U16[max_list_indices];
			src_fg.num_face_indices = TriMeshFaceGroup::strip_to_list(strip_indices, num_strip_indices, src_fg.face_indices);
			src_fg.primitive_type = D3DPT_TRIANGLELIST;
		}

		int front_face_cnt = 0;
		int back_face_cnt = 0;
		int split_face_cnt = 0;

		const int face_cnt = src_fg.num_face_indices / 3;

		FaceStatus* f_status = new FaceStatus[face_cnt];

		for (int f_id = 0; f_id < face_cnt; f_id++)
		{
			f_status[f_id] = src_fg.get_face_side(f_id, plane_normal, plane_d);

			if (f_status[f_id] == PS_FRONT)
			{
				front_face_cnt++;
			}
			else if (f_status[f_id] == PS_BACK)
			{
				back_face_cnt++;
			}
			else if (!(split_flags & SA_KEEP_NONE) && (f_status[f_id] & PS_SPAN))
			{
				if (split_flags & (SA_SPLIT_JAGGED | SA_SPLIT_EXACT))
				{
					split_face_cnt++;
				}
				else	// we make SA_SPLIT_NONE the default even if no flags are specified
				{
					if (f_status[f_id] & (PS_SPAN01_2 | PS_SPAN02_1 | PS_SPAN12_0))
					{
						f_status[f_id] = PS_FRONT;
						front_face_cnt++;
					}
					else
					{
						f_status[f_id] = PS_BACK;
						back_face_cnt++;
					}
				}
			}
		}

		TriMeshFaceGroup* new_fg_front = new TriMeshFaceGroup;
		new_fg_front->copy_face_group_style(src_fg);
		new_fg_front->current_vertex_desc = &front.vertex_buffer_desc;
		new_fg_front->shared_vertex_desc = new_fg_front->current_vertex_desc;

		TriMeshFaceGroup* new_fg_back = new TriMeshFaceGroup;
		new_fg_back->copy_face_group_style(src_fg);
		new_fg_back->current_vertex_desc = &back.vertex_buffer_desc;
		new_fg_back->shared_vertex_desc = new_fg_back->current_vertex_desc;

		// A new face group gets its own copy of the vertex data its faces use,
		// taken from the data of the group they come from.
		if (front_face_cnt > 0)
		{
			new_fg_front->current_vertex_desc = src_fg.current_vertex_desc;
			new_fg_front->shared_vertex_desc = new_fg_front->current_vertex_desc;
			new_fg_front->copy_selected_faces(src_fg, f_status, PS_FRONT, front_face_cnt);
			new_fg_front->shared_vertex_desc = &front.vertex_buffer_desc;
		}

		if (back_face_cnt > 0)
		{
			new_fg_back->current_vertex_desc = src_fg.current_vertex_desc;
			new_fg_back->shared_vertex_desc = new_fg_back->current_vertex_desc;
			new_fg_back->copy_selected_faces(src_fg, f_status, PS_BACK, back_face_cnt);
			new_fg_back->shared_vertex_desc = &back.vertex_buffer_desc;
		}

		if (split_face_cnt > 0)
		{
			src_fg.distribute_split_faces(*new_fg_front, *new_fg_back, f_status, split_face_cnt);
		}

		// insert
		if (new_fg_front->num_face_indices > 0)
		{
			front.facegroups.push_back(new_fg_front);
			front.clear_locked_facegroup();
		}
		else
		{
			delete new_fg_front;
		}

		// insert
		if (new_fg_back->num_face_indices > 0)
		{
			back.facegroups.push_back(new_fg_back);
			back.clear_locked_facegroup();
		}
		else
		{
			delete new_fg_back;
		}

		delete[] f_status;

		if (is_strip)
		{
			delete[] src_fg.face_indices;
			src_fg.face_indices = strip_indices;
			src_fg.num_face_indices = num_strip_indices;
			src_fg.primitive_type = D3DPT_TRIANGLESTRIP;
		}
	}

	if (front.facegroups.size() && back.facegroups.size())
	{
		front.optimize_data_sharing();
		back.optimize_data_sharing();

		front.tm_f_flags = TM_F_MESH_VALID_BIT;
		back.tm_f_flags = TM_F_MESH_VALID_BIT;

		front.path[0] = 0;
		back.path[0] = 0;

		return GR_OK;
	}
	else
	{
		// the plane does not dissect the mesh
		delete *out_archetype_0;
		*out_archetype_0 = NULL;
		delete *out_archetype_1;
		*out_archetype_1 = NULL;

		return GR_GENERIC;
	}
}

//--------------------------------------------------------------------------//
// Sharing of the vertex data
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::optimize_data_sharing(void)
{
	// (the shipped code takes the first face group whether or not there is one)
	if (facegroups.empty())
	{
		return GR_OK;
	}

	TriMeshFaceGroup& fg0 = *facegroups.front();

	bool can_merge = true;
	U32 index_cnt = 0;
	U32 point_cnt = 0;
	U32 normal_cnt = 0;
	U32 mc0_cnt = 0;
	U32 mc1_cnt = 0;
	U32 c0_cnt = 0;

	for (const TriMeshFaceGroup* fg : facegroups)
	{
		const VertexBufferDesc& desc = *fg->current_vertex_desc;

		if (&desc == &vertex_buffer_desc)
		{
			return GR_OK;	// shared buffer is still being used
		}

		if (fg0.current_vertex_desc->vertex_format != desc.vertex_format ||
			fg0.current_vertex_desc->flags != desc.flags)
		{
			can_merge = false;
		}
		else
		{
			const U32 tex_count = desc.vertex_format & D3DFVF_TEXCOUNT_MASK;

			index_cnt += desc.num_vertices;

			if (desc.vertex_format & D3DFVF_XYZ)
			{
				point_cnt += desc.Ps.count;
			}
			if (desc.vertex_format & D3DFVF_NORMAL)
			{
				normal_cnt += desc.Ns.count;
			}
			if (tex_count >= D3DFVF_TEX1)
			{
				mc0_cnt += desc.MCs[0].count;
			}
			if (tex_count >= D3DFVF_TEX2)
			{
				mc1_cnt += desc.MCs[1].count;
			}
			if (desc.vertex_format & D3DFVF_DIFFUSE)
			{
				c0_cnt += desc.C0s.count;
			}
		}
	}

	// free the shared vertex data, no face group is using it any more
	FreeVertexBufferDesc(vertex_buffer_desc);

	if (!can_merge)
	{
		return GR_OK;
	}

	// the data of a single face group becomes the shared data as it is
	if (facegroups.size() == 1)
	{
		memcpy(&vertex_buffer_desc, fg0.current_vertex_desc, sizeof(VertexBufferDesc));
		delete fg0.current_vertex_desc;
		fg0.current_vertex_desc = &vertex_buffer_desc;
		return GR_OK;
	}

	// go ahead and merge
	const VertexBufferDesc& desc0 = *fg0.current_vertex_desc;

	vertex_buffer_desc.flags = desc0.flags;
	vertex_buffer_desc.vertex_format = desc0.vertex_format;
	vertex_buffer_desc.num_vertices = index_cnt;

	AllocMergedItem(vertex_buffer_desc.Ps, desc0.Ps, point_cnt, index_cnt);

	if (normal_cnt)
	{
		AllocMergedItem(vertex_buffer_desc.Ns, desc0.Ns, normal_cnt, index_cnt);
	}

	if (mc0_cnt)
	{
		AllocMergedItem(vertex_buffer_desc.MCs[0], desc0.MCs[0], mc0_cnt, index_cnt);
	}

	if (mc1_cnt)
	{
		AllocMergedItem(vertex_buffer_desc.MCs[1], desc0.MCs[1], mc1_cnt, index_cnt);
	}

	if (c0_cnt)
	{
		AllocMergedItem(vertex_buffer_desc.C0s, desc0.C0s, c0_cnt, index_cnt);
	}

	U32 index_offset = 0;
	U32 point_offset = 0;
	U32 normal_offset = 0;
	U32 mc0_offset = 0;
	U32 mc1_offset = 0;
	U32 c0_offset = 0;

	for (TriMeshFaceGroup* fg : facegroups)
	{
		VertexBufferDesc* desc = fg->current_vertex_desc;

		// indices
		fg->clear_min_max_info();

		for (U32 fi = 0; fi < fg->num_face_indices; fi++)
		{
			fg->face_indices[fi] = static_cast<U16>(fg->face_indices[fi] + index_offset);
		}

		// points and normals are copied as Vectors, whatever their item says
		AppendMergedItem(vertex_buffer_desc.Ps, desc->Ps, desc->num_vertices, index_offset, point_offset, sizeof(Vector));

		if (normal_cnt)
		{
			AppendMergedItem(vertex_buffer_desc.Ns, desc->Ns, desc->num_vertices, index_offset, normal_offset, sizeof(Vector));
		}

		if (mc0_cnt)
		{
			AppendMergedItem(vertex_buffer_desc.MCs[0], desc->MCs[0], desc->num_vertices, index_offset, mc0_offset, vertex_buffer_desc.MCs[0].size);
		}

		if (mc1_cnt)
		{
			AppendMergedItem(vertex_buffer_desc.MCs[1], desc->MCs[1], desc->num_vertices, index_offset, mc1_offset, vertex_buffer_desc.MCs[1].size);
		}

		if (c0_cnt)
		{
			AppendMergedItem(vertex_buffer_desc.C0s, desc->C0s, desc->num_vertices, index_offset, c0_offset, vertex_buffer_desc.C0s.size);
		}

		index_offset += desc->num_vertices;
		point_offset += desc->Ps.count;
		normal_offset += desc->Ns.count;
		mc0_offset += desc->MCs[0].count;
		mc1_offset += desc->MCs[1].count;
		c0_offset += desc->C0s.count;

		FreeVertexBufferDesc(*desc);
		delete desc;
		fg->current_vertex_desc = &vertex_buffer_desc;

		fg->set_min_max_info();
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::rebuild_shared_data(bool force)
{
	// the face groups that are (still) on the shared data
	FaceGroupList sharing;

	for (TriMeshFaceGroup* fg : facegroups)
	{
		if (fg->current_vertex_desc == fg->shared_vertex_desc)
		{
			sharing.push_back(fg);
		}
	}

	if (sharing.empty())
	{
		FreeVertexBufferDesc(vertex_buffer_desc);
	}
	else if (sharing.size() < facegroups.size() || force)
	{
		VertexBufferDesc compacted;
		memset(&compacted, 0, sizeof(VertexBufferDesc));

		if (CompactVertexBufferDesc(sharing.data(), static_cast<int>(sharing.size()), &vertex_buffer_desc, &compacted) == 0)
		{
			// The face groups keep pointing at vertex_buffer_desc, which takes
			// over what was built.
			FreeVertexBufferDesc(vertex_buffer_desc);
			memcpy(&vertex_buffer_desc, &compacted, sizeof(VertexBufferDesc));
		}
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::make_locked_data_local(void)
{
	if (locked_mode == IM_LM_WRITE)
	{
		get_locked_facegroup().make_used_data_local();
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Instances
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::create_instance(INSTANCE_INDEX inst_index, TriMeshInstance** out_instance)
{
	*out_instance = NULL;

	TriMeshInstance* mesh = new TriMeshInstance();

	if (FAILED(mesh->initialize(this, inst_index)))
	{
		return GR_GENERIC;
	}

	*out_instance = mesh;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Bounds and statistics
//--------------------------------------------------------------------------//

GENRESULT TriMeshArchetype::get_bounding_box(float* out_box)
{
	if (!(tm_f_flags & TM_F_MESH_VALID_BIT))
	{
		return GR_GENERIC;
	}

	if (tm_f_flags & TM_F_BOX_VALID_BIT)
	{
		memcpy(out_box, bounding_box, sizeof(bounding_box));
		return GR_OK;
	}

	memset(bounding_box, 0, sizeof(bounding_box));

	if (vertex_buffer_desc.Ps.count)
	{
		const Vector* P = static_cast<const Vector*>(vertex_buffer_desc.Ps.data);

		bounding_box[BBOX_MAX_X] = bounding_box[BBOX_MIN_X] = P->x;
		bounding_box[BBOX_MAX_Y] = bounding_box[BBOX_MIN_Y] = P->y;
		bounding_box[BBOX_MAX_Z] = bounding_box[BBOX_MIN_Z] = P->z;
		P++;

		for (U32 cnt = 1; cnt < vertex_buffer_desc.Ps.count; cnt++, P++)
		{
			if (P->x > bounding_box[BBOX_MAX_X])
			{
				bounding_box[BBOX_MAX_X] = P->x;
			}
			else if (P->x < bounding_box[BBOX_MIN_X])
			{
				bounding_box[BBOX_MIN_X] = P->x;
			}

			if (P->y > bounding_box[BBOX_MAX_Y])
			{
				bounding_box[BBOX_MAX_Y] = P->y;
			}
			else if (P->y < bounding_box[BBOX_MIN_Y])
			{
				bounding_box[BBOX_MIN_Y] = P->y;
			}

			if (P->z > bounding_box[BBOX_MAX_Z])
			{
				bounding_box[BBOX_MAX_Z] = P->z;
			}
			else if (P->z < bounding_box[BBOX_MIN_Z])
			{
				bounding_box[BBOX_MIN_Z] = P->z;
			}
		}

		tm_f_flags |= TM_F_BOX_VALID_BIT;
	}

	memcpy(out_box, bounding_box, sizeof(bounding_box));

	return GR_OK;
}

GENRESULT TriMeshArchetype::get_bounding_sphere(Vector* out_center, float* out_radius)
{
	if (!(tm_f_flags & TM_F_MESH_VALID_BIT))
	{
		return GR_GENERIC;
	}

	if (tm_f_flags & TM_F_SPHERE_VALID_BIT)
	{
		*out_center = bounding_sphere_center;
		*out_radius = bounding_sphere_radius;
		return GR_OK;
	}

	bounding_sphere_center.zero();
	bounding_sphere_radius = 0.0f;

	if (vertex_buffer_desc.Ps.count)
	{
		const Vector* Ps = static_cast<const Vector*>(vertex_buffer_desc.Ps.data);
		const Vector* P;
		U32 i;
		U32 min_xi = 0, max_xi = 0;
		U32 min_yi = 0, max_yi = 0;
		U32 min_zi = 0, max_zi = 0;

		// initial guess
		for (P = Ps + 1, i = 1; i < vertex_buffer_desc.Ps.count; i++, P++)
		{
			if (P->x < Ps[min_xi].x)
			{
				min_xi = i;
			}
			else if (P->x > Ps[max_xi].x)
			{
				max_xi = i;
			}

			if (P->y < Ps[min_yi].y)
			{
				min_yi = i;
			}
			else if (P->y > Ps[max_yi].y)
			{
				max_yi = i;
			}

			if (P->z < Ps[min_zi].z)
			{
				min_zi = i;
			}
			else if (P->z > Ps[max_zi].z)
			{
				max_zi = i;
			}
		}

		const float dx = Ps[max_xi].x - Ps[min_xi].x;
		const float dy = Ps[max_yi].y - Ps[min_yi].y;
		const float dz = Ps[max_zi].z - Ps[min_zi].z;

		float largest = (dx > dy) ? dx : dy;
		largest = (largest > dz) ? largest : dz;

		bounding_sphere_center = 0.5f * Vector(Ps[min_xi].x + Ps[max_xi].x, Ps[max_yi].y + Ps[min_yi].y, Ps[max_zi].z + Ps[min_zi].z);
		bounding_sphere_radius = 0.5f * largest;
		float rad_sq = bounding_sphere_radius * bounding_sphere_radius;

		// refine guess
		for (P = Ps, i = 0; i < vertex_buffer_desc.Ps.count; i++, P++)
		{
			const Vector delta = *P - bounding_sphere_center;

			// (summed in the order the shipped code sums it)
			const float old_sq = delta.y * delta.y + delta.z * delta.z + delta.x * delta.x;

			if (old_sq > rad_sq)
			{
				//
				// Point is outside current bounding sphere, need to update.
				//
				const float old = sqrtf(old_sq);
				bounding_sphere_radius = 0.5f * (bounding_sphere_radius + old);
				rad_sq = bounding_sphere_radius * bounding_sphere_radius;

				const float offset = old - bounding_sphere_radius;
				bounding_sphere_center = (bounding_sphere_radius * bounding_sphere_center + offset * *P) / old;
			}
		}

		tm_f_flags |= TM_F_SPHERE_VALID_BIT;
	}

	*out_center = bounding_sphere_center;
	*out_radius = bounding_sphere_radius;

	return GR_OK;
}

/*
 * Two things are kept as the shipped code has them: the centroid counts as
 * worked out once the bounding sphere is (TM_F_CENTROID_VALID_BIT is set but
 * never looked at), and it is the first point summed up once per point
 * rather than the sum of the points.
 */
GENRESULT TriMeshArchetype::get_centroid(Vector* out_centroid)
{
	if (!(tm_f_flags & TM_F_MESH_VALID_BIT))
	{
		return GR_GENERIC;
	}

	if (tm_f_flags & TM_F_SPHERE_VALID_BIT)
	{
		*out_centroid = centroid;
		return GR_OK;
	}

	centroid.zero();

	if (vertex_buffer_desc.Ps.count)
	{
		const Vector* P = static_cast<const Vector*>(vertex_buffer_desc.Ps.data);

		for (U32 cnt = 0; cnt < vertex_buffer_desc.Ps.count; cnt++)
		{
			centroid += *P;
		}

		centroid /= static_cast<float>(vertex_buffer_desc.Ps.count);

		tm_f_flags |= TM_F_CENTROID_VALID_BIT;
	}

	*out_centroid = centroid;

	return GR_OK;
}

U32 TriMeshArchetype::get_num_mesh_faces(void)
{
	U32 fc = 0;

	for (const TriMeshFaceGroup* fg : facegroups)
	{
		if (fg->primitive_type == D3DPT_TRIANGLESTRIP)
		{
			fc += fg->num_face_indices - 2;
		}
		else
		{
			fc += fg->num_face_indices / 3;
		}
	}

	return fc;
}

U32 TriMeshArchetype::get_num_mesh_vertices(void)
{
	bool counted_shared = false;
	U32 count = 0;

	for (const TriMeshFaceGroup* fg : facegroups)
	{
		if (fg->current_vertex_desc != fg->shared_vertex_desc)
		{
			count += fg->current_vertex_desc->num_vertices;
		}
		else if (!counted_shared)
		{
			count += fg->shared_vertex_desc->num_vertices;
			counted_shared = true;
		}
	}

	return count;
}

//--------------------------------------------------------------------------//
// Index lists of the locked face group
//--------------------------------------------------------------------------//

U16** TriMeshArchetype::get_locked_indices(IM_ELEMENT element_bit)
{
	switch (element_bit)
	{
	case IM_E_POINTS:	return &locked_point_indices;
	case IM_E_NORMALS:	return &locked_normal_indices;
	case IM_E_UV0S:		return &locked_uv0_indices;
	case IM_E_UV1S:		return &locked_uv1_indices;
	case IM_E_COLOR0S:	return &locked_color0_indices;
	}

	const int extra = TriMeshFaceGroup::get_extra_element_num(element_bit);
	if (extra >= 0)
	{
		return &locked_extra_indices[extra];
	}

	return NULL;
}

/*
 * A vertex of the mesh is an index into the data of each of its elements. For
 * the element asked for, this makes the list of those indices that goes with
 * the face indices of the locked face group.
 */
GENRESULT TriMeshArchetype::lock_indices(IM_ELEMENT element_bit)
{
	TriMeshFaceGroup& fg = get_locked_facegroup();

	U16** locked_indices = get_locked_indices(element_bit);
	if (locked_indices == NULL)
	{
		return GR_GENERIC;
	}

	if (TriMeshFaceGroup::get_extra_element_num(element_bit) >= 0 && fg.extra_items == NULL)
	{
		fg.alloc_extra_elements();
	}

	const U32* indices = fg.get_element_item(element_bit)->indices;
	if (indices == NULL)
	{
		return GR_GENERIC;
	}

	*locked_indices = new U16[fg.num_face_indices];

	const U32* vi = indices + fg.min_vertex_index;

	for (U32 fi = 0; fi < fg.num_face_indices; fi++)
	{
		(*locked_indices)[fi] = static_cast<U16>(vi[fg.face_indices[fi]]);
	}

	return GR_OK;
}

/*
 * A face group that is locked for writing takes the list back as the indices
 * of its vertices, with the face indices counting from the first vertex
 * again. Either way the list is freed.
 */
GENRESULT TriMeshArchetype::unlock_indices(IM_ELEMENT element_bit)
{
	TriMeshFaceGroup& fg = get_locked_facegroup();

	U16** locked_indices = get_locked_indices(element_bit);
	const VertexBufferItemDesc* item = fg.get_element_item(element_bit);

	// (the shipped code goes on without them)
	if (locked_indices == NULL || item == NULL)
	{
		return GR_GENERIC;
	}

	if (locked_mode == IM_LM_WRITE)
	{
		U32* indices = item->indices;

		fg.min_vertex_index = 0;

		for (U32 fi = 0; fi < fg.num_face_indices; fi++)
		{
			indices[fg.face_indices[fi]] = (*locked_indices)[fi];
		}

		fg.set_min_max_info();
	}

	delete[] *locked_indices;
	*locked_indices = NULL;

	return GR_OK;
}

GENRESULT TriMeshArchetype::lock_edge_angle_indices(void)
{
	const TriMeshFaceGroup& fg = get_locked_facegroup();

	if (fg.edge_angles == NULL)
	{
		return GR_GENERIC;
	}

	// generate parallel indices
	const int edge_angle_index_count = fg.num_edge_indices / 2;

	locked_edge_angle_indices = new U16[edge_angle_index_count];
	for (int i = 0; i < edge_angle_index_count; i++)
	{
		locked_edge_angle_indices[i] = static_cast<U16>(i);
	}

	return GR_OK;
}

GENRESULT TriMeshArchetype::unlock_edge_angle_indices(void)
{
	delete[] locked_edge_angle_indices;
	locked_edge_angle_indices = NULL;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Vertex buffer
//--------------------------------------------------------------------------//

bool TriMeshArchetype::get_vertex_buffer(IRP_VERTEXBUFFERHANDLE* out_vertex_buffer)
{
	*out_vertex_buffer = vertex_buffer;

	return vertex_buffer != 0;
}

// Empty in the shipped DLL as well: the archetype never has a vertex buffer.
void TriMeshArchetype::release_vertex_buffer(void)
{
}
