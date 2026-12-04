#pragma once

#ifndef TRIMESHARCHETYPE_H
#define TRIMESHARCHETYPE_H

#include <string.h>

#include "RendComp.h"
#include "IMesh.h"

#include "TriMeshFaceGroup.h"

/*
 * TriMeshArchetype.h
 *
 * The archetype of the TriMesh render component: a triangle mesh as it is
 * stored in the "Mesh" directory of a model file - one vertex buffer
 * description shared by a list of face groups, each with its own material.
 *
 * A render archetype handle of the TriMesh component is the address of one of
 * these. Other modules reach it through IRenderComponent::
 * query_archetype_interface only: as IMesh (to look at or edit the face
 * groups), IMatHookUp and IRenderableMesh. It is not reference counted; the
 * component that created it destroys it.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/TriMesh/
 * TriMeshArchetype.h; an older version is in the Conquest tree).
 */

struct TriMeshInstance;

// tm_f_flags
#define TM_F_MESH_VALID_BIT		(1<<0)
#define TM_F_SPHERE_VALID_BIT	(1<<1)
#define TM_F_BOX_VALID_BIT		(1<<2)
#define TM_F_CENTROID_VALID_BIT	(1<<3)
#define TM_F_VBUFFER_VALID_BIT	(1<<4)

//--------------------------------------------------------------------------//
// Texture coordinate animation
//--------------------------------------------------------------------------//

// A texture coordinate as the mesh files store it.
struct TexCoord
{
	float u;
	float v;
};

/*
 * The animation of the first texture coordinate set of a mesh ("UV0_anim" and
 * the files around it): frame_count frames of num_lookups texture coordinates
 * each, where lookup[i] is the UV0 the i-th coordinate of a frame animates
 * (0xFFFFFFFF for none). The instances of the archetype play it
 * (TriMeshInstance::update).
 */
struct TriMeshUVAnim
{
	U32			num_lookups;
	U32*		lookup;			// "UV0_anim_lookup"
	U32			frame_count;	// "UV0_frame_count"
	TexCoord*	frames;			// "UV0_anim"
	float		fps;			// "UV0_fps"
	U32			interpolate;	// "UV0_interpolate": blend from each frame to the next
	float		duration;		// in seconds: (frame_count - 1) / fps

	TriMeshUVAnim()
	{
		clear();
	}

	~TriMeshUVAnim()
	{
		cleanup();
	}

	void cleanup(void)
	{
		delete[] lookup;
		delete[] frames;
		clear();
	}

protected:

	void clear(void)
	{
		num_lookups = 0;
		lookup = NULL;
		frame_count = 0;
		frames = NULL;
		fps = 0.0f;
		interpolate = 0;
		duration = 0.0f;
	}
};

//--------------------------------------------------------------------------//
// TriMeshArchetype
//--------------------------------------------------------------------------//

struct TriMeshArchetype final : public IMesh, public IMatHookUp, public IRenderableMesh
{
	TriMeshArchetype();
	~TriMeshArchetype();

	// *** IDAComponent methods ***

	// No reference is added: the interfaces live as long as the archetype.
	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override;
	DEFMETHOD_(U32, AddRef)(void) override;
	DEFMETHOD_(U32, Release)(void) override;

	// *** IMesh methods ***

	DEFMETHOD(initialize)(void) override;
	DEFMETHOD(verify)(void) override;
	DEFMETHOD(optimize)(IM_OPTIMIZE_FLAG_BIT operations_mask) override;
	DEFMETHOD(acquire_unique)(U32 flags) override;
	DEFMETHOD(release_unique)(void) override;
	DEFMETHOD(get_num_facegroups)(U32* out_num_facegroups) override;
	DEFMETHOD(lock_facegroup)(U32 facegroup_num, IM_LOCK_MODE lock_mode) override;
	DEFMETHOD(unlock_facegroup)(void) override;
	DEFMETHOD(add_facegroup)(D3DPRIMITIVETYPE primitive_type) override;
	DEFMETHOD(remove_facegroup)(U32 facegroup_num) override;
	DEFMETHOD(get_facegroup_primitive_type)(D3DPRIMITIVETYPE* out_primitive_type) override;
	DEFMETHOD(get_facegroup_material)(IMaterial** out_material) override;
	DEFMETHOD(set_facegroup_material)(IMaterial* material) override;
	DEFMETHOD(get_facegroup_material_context)(void** out_extended_context) override;
	DEFMETHOD(set_facegroup_material_context)(void* extended_context) override;
	DEFMETHOD(lock_facegroup_data)(IM_ELEMENT element_mask) override;
	DEFMETHOD(unlock_facegroup_data)(void) override;
	DEFMETHOD(lock_facegroup_indices)(IM_ELEMENT element_mask) override;
	DEFMETHOD(unlock_facegroup_indices)(void) override;
	DEFMETHOD(get_facegroup_data)(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count) override;
	DEFMETHOD(set_facegroup_data)(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count) override;
	DEFMETHOD(get_facegroup_indices)(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count) override;
	DEFMETHOD(set_facegroup_indices)(IM_ELEMENT element_bit, const U16* indices, U32 count) override;
	DEFMETHOD(get_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32* out_num_indices) override;
	DEFMETHOD(set_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32 num_indices) override;
	DEFMETHOD(add_elements)(IM_ELEMENT element_bits) override;
	DEFMETHOD(remove_elements)(IM_ELEMENT element_bits) override;

	// *** IMatHookUp methods ***

	DEFMETHOD(hook_up)(void) override;

	// *** IRenderableMesh methods ***

	DEFMETHOD(get_num_vertices)(U32* out_num_vertices) override;
	DEFMETHOD(copy_vertices)(void* dst, U32 vertex_format, U32 start_vertex, U32 num_vertices) override;
	DEFMETHOD(get_num_indices)(U32* out_num_indices) override;
	DEFMETHOD(copy_indices)(U16** dst, U32 num_indices) override;

	// *** Used by the TriMesh component and its instances ***

	// Frees everything the mesh holds.
	GENRESULT cleanup(void);

	// Reads the "Mesh" directory of the file system. tristrips says whether the
	// face groups stored as triangle strips stay strips.
	GENRESULT load(IFileSystem* ifs, IRenderPipeline8B* renderpipeline, IVertexBufferManager* vbuffermanager, IMaterialLibrary* materiallibrary, U32 tristrips);

	// Makes a copy of the mesh. The copy gets neither the texture coordinate
	// animation nor the services the mesh was loaded with.
	GENRESULT clone(TriMeshArchetype** out_archetype);

	// Splits the mesh at a plane into the part in front of it and the part
	// behind it (SA_* flags). Fails, creating nothing, when one of the parts
	// would be empty.
	GENRESULT split(const Vector& plane_normal, float plane_d, U32 split_flags, TriMeshArchetype** out_archetype_0, TriMeshArchetype** out_archetype_1) const;

	// Once no face group uses the shared vertex data any more, frees it and,
	// if the face groups allow that, merges their own data into new shared data.
	GENRESULT optimize_data_sharing(void);

	GENRESULT create_instance(INSTANCE_INDEX inst_index, TriMeshInstance** out_instance);

	// out_box is indexed with BBOX_*.
	GENRESULT get_bounding_box(float* out_box);
	GENRESULT get_bounding_sphere(Vector* out_center, float* out_radius);
	GENRESULT get_centroid(Vector* out_centroid);

	U32 get_num_mesh_faces(void);
	U32 get_num_mesh_vertices(void);

	// The vertex buffer that holds the vertices of the mesh. There never is
	// one: false is returned and the instances fill a buffer of the vertex
	// buffer manager each time they draw.
	bool get_vertex_buffer(IRP_VERTEXBUFFERHANDLE* out_vertex_buffer);

	FaceGroupList		facegroups;
	VertexBufferDesc	vertex_buffer_desc;		// can be empty if each group uses its own buffer

	TriMeshUVAnim		uv0_anim;

protected:

	bool is_facegroup_locked(void) const
	{
		return locked_facegroup != facegroups.size();
	}

	TriMeshFaceGroup& get_locked_facegroup(void)
	{
		return *facegroups[locked_facegroup];
	}

	void clear_locked_facegroup(void)
	{
		locked_facegroup = static_cast<U32>(facegroups.size());
	}

	// The list lock_facegroup_indices fills for a vertex element of the locked
	// face group. NULL for the elements that have none.
	U16** get_locked_indices(IM_ELEMENT element_bit);

	// Make / write back and free the list of one vertex element.
	GENRESULT lock_indices(IM_ELEMENT element_bit);
	GENRESULT unlock_indices(IM_ELEMENT element_bit);
	GENRESULT lock_edge_angle_indices(void);
	GENRESULT unlock_edge_angle_indices(void);

	// Gives the locked face group vertex data of its own when it is locked
	// for writing.
	GENRESULT make_locked_data_local(void);

	// Drops from the shared vertex data what the face groups still on it no
	// longer use. Without 'force' that is only done when some face group has
	// left the shared data.
	GENRESULT rebuild_shared_data(bool force);

	void release_vertex_buffer(void);

	U32						tm_f_flags;				// TM_F_*

	char					path[MAX_PATH];			// of the file system the mesh was loaded from

	Vector					centroid;
	float					bounding_box[6];
	Vector					bounding_sphere_center;
	float					bounding_sphere_radius;

	IRP_VERTEXBUFFERHANDLE	vertex_buffer;			// never set

	// The position of the locked face group in 'facegroups'. No face group is
	// locked when this is the number of face groups (the shipped code keeps an
	// iterator here and compares it with facegroups.end()).
	U32						locked_facegroup;
	IM_LOCK_MODE			locked_mode;			// how the locked group is locked

	// The index lists of the locked face group that lock_facegroup_indices
	// built: for every face index, the index of the vertex's element in the
	// data of that element.
	IM_ELEMENT				locked_index_elements;
	U16*					locked_point_indices;
	U16*					locked_normal_indices;
	U16*					locked_uv0_indices;
	U16*					locked_uv1_indices;
	U16*					locked_color0_indices;
	U16*					locked_edge_angle_indices;
	U16*					locked_extra_indices[TM_NUM_EXTRA_ELEMENTS];

	// Set by load.
	COMPTR<IMaterialLibrary>		materiallibrary;
	COMPTR<IRenderPipeline8B>		renderpipeline;
	COMPTR<IVertexBufferManager>	vbuffermanager;
};

#endif // TRIMESHARCHETYPE_H
