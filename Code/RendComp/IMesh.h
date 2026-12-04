#pragma once

#ifndef IMESH_H
#define IMESH_H

#include <DACOM.h>

#include <RP9/D3D8Compat.h>					// D3DPRIMITIVETYPE
#include <Shading/IMaterial.h>

/*
 * IMesh.h
 *
 * The mesh interfaces of rendcomp.dll: what the archetypes and the instances
 * of its render components offer through query_archetype_interface /
 * query_instance_interface.
 *
 * Slot order and argument counts match the vtables of the shipped rendcomp.dll;
 * names follow the Conquest TriMesh sources where the method survived.
 */

//--------------------------------------------------------------------------//
// Elements
//--------------------------------------------------------------------------//

typedef U32 IM_ELEMENT;

const IM_ELEMENT IM_E_POINTS		= (1<<0);	// One Vector per element
const IM_ELEMENT IM_E_UV0S			= (1<<1);	// Two floats per element
const IM_ELEMENT IM_E_UV1S			= (1<<2);	// Two floats per element
const IM_ELEMENT IM_E_NORMALS		= (1<<3);	// One Vector per element
const IM_ELEMENT IM_E_COLOR0S		= (1<<4);	// One packed 32-bit BGRA per element
const IM_ELEMENT IM_E_COLOR1S		= (1<<5);	// One packed 32-bit BGRA per element
const IM_ELEMENT IM_E_FACE_NORMALS	= (1<<6);	// One Vector per element
const IM_ELEMENT IM_E_EDGES			= (1<<7);	// Two Vectors per element
const IM_ELEMENT IM_E_EDGE_ANGLES	= (1<<8);	// One float per element
const IM_ELEMENT IM_E_EXTRA0S		= (1<<14);	// Four more elements a face group can carry
const IM_ELEMENT IM_E_EXTRA1S		= (1<<15);	// (whatever the application stores there)
const IM_ELEMENT IM_E_EXTRA2S		= (1<<16);
const IM_ELEMENT IM_E_EXTRA3S		= (1<<17);

// IMesh::optimize
typedef U32 IM_OPTIMIZE_FLAG_BIT;

const IM_OPTIMIZE_FLAG_BIT IM_OF_STRIP	= (1<<0);	// convert to strips
const IM_OPTIMIZE_FLAG_BIT IM_OF_VCACHE	= (1<<1);	// optimize for vertex cache
const IM_OPTIMIZE_FLAG_BIT IM_OF_STATIC	= (1<<2);	// mark this mesh as static (suitable for caching in vidmem)

// IMesh::lock_facegroup
typedef U32 IM_LOCK_MODE;

const IM_LOCK_MODE IM_LM_READ		= 1;
const IM_LOCK_MODE IM_LM_WRITE		= 2;	// the group gets vertex data of its own

// IMesh::get / set_facegroup_indices_count
typedef U32 IM_INDEX_TYPE;

const IM_INDEX_TYPE IM_IT_FACES		= 1;
const IM_INDEX_TYPE IM_IT_EDGES		= 2;

//--------------------------------------------------------------------------//
// IMesh
//--------------------------------------------------------------------------//

#define IID_IMesh DACOM_MAKE_IID("IMesh")
DACOM_INTERFACE(IMesh, IID_IMesh);

struct DACOM_NO_VTABLE IMesh : public IDAComponent
{
	DEFMETHOD(initialize)(void) = 0;
	DEFMETHOD(verify)(void) = 0;
	DEFMETHOD(optimize)(IM_OPTIMIZE_FLAG_BIT operations_mask) = 0;

	DEFMETHOD(acquire_unique)(U32 flags) = 0;
	DEFMETHOD(release_unique)(void) = 0;

	// Face groups. Everything from get_facegroup_primitive_type on works on
	// the face group that is currently locked.
	DEFMETHOD(get_num_facegroups)(U32* out_num_facegroups) = 0;
	DEFMETHOD(lock_facegroup)(U32 facegroup_num, IM_LOCK_MODE lock_mode) = 0;
	DEFMETHOD(unlock_facegroup)(void) = 0;
	DEFMETHOD(add_facegroup)(D3DPRIMITIVETYPE primitive_type) = 0;
	DEFMETHOD(remove_facegroup)(U32 facegroup_num) = 0;

	DEFMETHOD(get_facegroup_primitive_type)(D3DPRIMITIVETYPE* out_primitive_type) = 0;
	DEFMETHOD(get_facegroup_material)(IMaterial** out_material) = 0;
	DEFMETHOD(set_facegroup_material)(IMaterial* material) = 0;
	DEFMETHOD(get_facegroup_material_context)(void** out_extended_context) = 0;
	DEFMETHOD(set_facegroup_material_context)(void* extended_context) = 0;

	DEFMETHOD(lock_facegroup_data)(IM_ELEMENT element_mask) = 0;
	DEFMETHOD(unlock_facegroup_data)(void) = 0;
	DEFMETHOD(lock_facegroup_indices)(IM_ELEMENT element_mask) = 0;
	DEFMETHOD(unlock_facegroup_indices)(void) = 0;

	DEFMETHOD(get_facegroup_data)(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count) = 0;
	DEFMETHOD(set_facegroup_data)(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count) = 0;
	DEFMETHOD(get_facegroup_indices)(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count) = 0;
	DEFMETHOD(set_facegroup_indices)(IM_ELEMENT element_bit, const U16* indices, U32 count) = 0;
	DEFMETHOD(get_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32* out_num_indices) = 0;
	DEFMETHOD(set_facegroup_indices_count)(IM_INDEX_TYPE index_type, U32 num_indices) = 0;

	DEFMETHOD(add_elements)(IM_ELEMENT element_bits) = 0;
	DEFMETHOD(remove_elements)(IM_ELEMENT element_bits) = 0;
};

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

#define IID_IMatHookUp DACOM_MAKE_IID("IMatHookUp")
DACOM_INTERFACE(IMatHookUp, IID_IMatHookUp);

// Looks the materials of a mesh up in the material library again (by name CRC).
struct DACOM_NO_VTABLE IMatHookUp : public IDAComponent
{
	DEFMETHOD(hook_up)(void) = 0;
};

//--------------------------------------------------------------------------//
// IRenderableMesh
//--------------------------------------------------------------------------//

#define IID_IRenderableMesh DACOM_MAKE_IID("IRenderableMesh")
DACOM_INTERFACE(IRenderableMesh, IID_IRenderableMesh);

// The whole mesh as one vertex list and one index list.
struct DACOM_NO_VTABLE IRenderableMesh : public IDAComponent
{
	DEFMETHOD(get_num_vertices)(U32* out_num_vertices) = 0;
	DEFMETHOD(copy_vertices)(void* dst, U32 vertex_format, U32 start_vertex, U32 num_vertices) = 0;
	DEFMETHOD(get_num_indices)(U32* out_num_indices) = 0;
	DEFMETHOD(copy_indices)(U16** dst, U32 num_indices) = 0;
};

//--------------------------------------------------------------------------//
// ITriMeshAnim
//--------------------------------------------------------------------------//

#define IID_ITriMeshAnim DACOM_MAKE_IID("ITriMeshAnim")
DACOM_INTERFACE(ITriMeshAnim, IID_ITriMeshAnim);

// Texture coordinate animation of a TriMesh instance.
struct DACOM_NO_VTABLE ITriMeshAnim : public IDAComponent
{
	// Not COMAPI: a plain __thiscall virtual.
	virtual void update(float dt) = 0;
};

#endif // IMESH_H
