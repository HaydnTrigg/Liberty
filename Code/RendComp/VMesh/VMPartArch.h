#pragma once

#ifndef VMPARTARCH_H
#define VMPARTARCH_H

#include "RendComp.h"
#include "IMesh.h"
#include "IVMesh.h"
#include "VMeshData.h"

/*
 * VMPartArch.h
 *
 * The archetype of the VMesh render component: a model part ("VMeshPart")
 * that draws a slice ("VMeshRef") of a mesh of the VMesh library. A render
 * archetype handle of the component is the address of one of these.
 *
 * The archetype offers IMesh (read only: everything that would change the
 * mesh is not implemented), IMatHookUp, IRenderableMesh and IVMeshPart. It is
 * not reference counted; the component destroys it. There is no instance
 * object: the archetype only counts its instances.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/VMesh/
 * VMPartArch.cpp).
 */

struct VMPartArch final : public IVMeshPart, public IMesh, public IMatHookUp, public IRenderableMesh
{
	VMPartArch(void);
	~VMPartArch(void);

	// *** IDAComponent methods ***

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override;
	DEFMETHOD_(U32, AddRef)(void) override;
	DEFMETHOD_(U32, Release)(void) override;

	// *** IVMeshPart methods ***

	bool render(ICamera* camera, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material) override;
	bool get_buffers(MaterialContextVB* out_vertex_buffer, MaterialContextIB* out_index_buffer) override;
	const VMeshRef* get_mesh_ref(void) override;
	const VMeshDataHeader* get_mesh_data(void) override;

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

	// *** VMPartArch methods ***

	// Reads the "VMeshRef" file of the current directory of filesys and hooks
	// the part up to its mesh and materials.
	GENRESULT load(IFileSystem* filesys);

	// Not implemented: fails with GR_NOT_IMPLEMENTED.
	static GENRESULT clone(const VMPartArch* archetype, VMPartArch** out_archetype);

	// Releases the materials of the part, the mesh and the "VMeshRef" data.
	GENRESULT cleanup(void);

	GENRESULT get_bounding_box(SINGLE out_box[6]) const;
	GENRESULT get_bounding_sphere(Vector* out_center, SINGLE* out_radius) const;
	GENRESULT get_centroid(Vector* out_centroid) const;

	// Statistics: the triangles of all groups, the vertices of the part.
	U32 get_num_mesh_faces(void) const;
	U32 get_num_mesh_vertices(void) const;

	S32					locked_facegroup;	// -1 when none is locked
	S32					instance_count;
	VMeshDataPtr		mesh;				// NULL until hook_up has found it
	VMeshRef*			mesh_ref;			// the "VMeshRef" file, a block from operator new
	VertexBufferDesc	vertex_buffer_desc;	// the vertices of the part, set by hook_up
};

#endif // VMPARTARCH_H
