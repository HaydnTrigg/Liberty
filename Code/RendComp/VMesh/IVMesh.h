#pragma once

#ifndef IVMESH_H
#define IVMESH_H

#include <DACOM.h>

#include <Core/Vector.h>
#include <Shading/IMaterial.h>		// MaterialContextVB, MaterialContextIB

#include <EngBase/IEngine.h>		// INSTANCE_INDEX

/*
 * IVMesh.h
 *
 * The public side of the VMesh family of rendcomp.dll: the file formats of the
 * meshes ("VMeshData", "VMeshRef" and "VWireData") and the interfaces of the
 * VMeshLibrary component, of the VMeshWire engine component and of the
 * archetypes of the VMesh render component.
 *
 * Freelancer only; there is no Conquest source for any of it. Slot order,
 * calling conventions and argument counts match the vtables of the shipped
 * rendcomp.dll. The game reads the three file structures directly through the
 * pointers these interfaces hand out, so their layouts are fixed.
 */

struct IFileSystem;
struct ICamera;
class Transform;

//--------------------------------------------------------------------------//
// File formats
//--------------------------------------------------------------------------//

// VMeshDataHeader::flags
#define VMD_F_GROUP_INDICES		(1<<0)	// the indices of a group count from the first vertex of the group

// Start of the "VMeshData" file of a mesh. num_groups VMeshGroup records,
// num_indices 16 bit indices and num_vertices vertices (laid out according to
// vertex_format) follow the header in that order.
struct VMeshDataHeader
{
	U32		flags;				// 00 VMD_F_*; meshes without VMD_F_GROUP_INDICES are refused
	U32		primitive_type;		// 04 D3DPRIMITIVETYPE of every group
	U16		num_groups;			// 08
	U16		num_indices;		// 0A
	U16		vertex_format;		// 0C flexible vertex format (D3DFVF_*)
	U16		num_vertices;		// 0E
};

// The primitives of a mesh that are drawn with one material.
struct VMeshGroup
{
	U32		material_crc;		// 00 name CRC of the material, 0 for none
	U16		start_vertex;		// 04 first vertex used, counted from the first vertex of the part
	U16		end_vertex;			// 06 last vertex used
	U16		num_indices;		// 08
	U16		unknown0A;			// 0A not read by rendcomp.dll
};

// The "VMeshRef" file of a model part: the slice of a mesh the part is made of.
struct VMeshRef
{
	U32		unknown00;			// 00 not read by rendcomp.dll
	U32		mesh_crc;			// 04 name CRC of the mesh
	U16		start_vertex;		// 08
	U16		num_vertices;		// 0A
	U16		start_index;		// 0C
	U16		num_indices;		// 0E
	U16		start_group;		// 10
	U16		num_groups;			// 12
	SINGLE	bounding_box[6];	// 14 indexed by BBOX_* (IRenderComponent.h)
	Vector	center;				// 2C bounding sphere
	SINGLE	radius;				// 38
};

// Start of the "VWireData" file of a model part: the line list of its
// wireframe. num_indices 16 bit indices follow the header.
struct VWireData
{
	U32		unknown00;			// 00 not read by rendcomp.dll
	U32		mesh_crc;			// 04 name CRC of the mesh the indices refer to
	U16		start_vertex;		// 08 vertex of the mesh index 0 stands for
	U16		num_vertices;		// 0A not read by rendcomp.dll; Freelancer.exe does
	U16		num_indices;		// 0C
	U16		vertex_range;		// 0E number of vertices the indices reach over

	const U16* get_indices(void) const
	{
		return reinterpret_cast<const U16*>(this + 1);
	}
};

//--------------------------------------------------------------------------//
// IVMeshLibrary
//--------------------------------------------------------------------------//

// The meshes one IVMeshLibrary::load_library call loaded. Opaque: all a client
// can do with it is hand it back to free_library.
typedef void* VMESHLIBRARY;

#define IID_IVMeshLibrary DACOM_MAKE_IID("IVMeshLibrary")
DACOM_INTERFACE(IVMeshLibrary, IID_IVMeshLibrary);

// The interface of the "VMeshLibrary" component, which keeps the meshes the
// VMesh parts and wireframes refer to by name CRC. Both methods are plain
// __thiscall virtuals, not COMAPI.
struct DACOM_NO_VTABLE IVMeshLibrary : public IDAComponent
{
	// Loads every mesh under "VMeshLibrary" in filesys; a mesh that is loaded
	// already is shared. When min_lod is not negative, meshes named "...lod<n>..."
	// with n below it are left out. Returns NULL when no mesh was loaded.
	virtual VMESHLIBRARY load_library(IFileSystem* filesys, S32 min_lod) = 0;

	// Lets go of the meshes of a load_library call. A mesh goes away with the
	// last library and the last part that holds it.
	virtual void free_library(VMESHLIBRARY library) = 0;
};

//--------------------------------------------------------------------------//
// IVMeshWire
//--------------------------------------------------------------------------//

#define IID_IVMeshWire DACOM_MAKE_IID("IVMeshWire")
DACOM_INTERFACE(IVMeshWire, IID_IVMeshWire);

// The wireframe of a model part, as the "VMeshWire" engine component answers
// query_archetype_interface / query_instance_interface. The methods are plain
// __thiscall virtuals, not COMAPI.
struct DACOM_NO_VTABLE IVMeshWire : public IDAComponent
{
	virtual const VWireData* get_wire_data(void) = 0;

	// Draws the wireframe as a line list with the render state as it is.
	// GR_DATA_NOT_FOUND when the mesh is not loaded.
	virtual GENRESULT draw(void) = 0;

	// The "VMeshData" of the mesh the wireframe refers to, NULL when it is not
	// loaded.
	virtual const VMeshDataHeader* get_mesh_data(void) = 0;
};

//--------------------------------------------------------------------------//
// IVMeshPart
//--------------------------------------------------------------------------//

// IVMeshPart::render takes IMaterial::render flags (IM_RF_*) and this one.
#define VMP_RF_KEEP_TRANSFORMS	0x0200	// leave the transforms of the render pipeline alone

// The interface of a VMesh archetype itself. The methods are plain __thiscall
// virtuals, not COMAPI.
//
// It has no interface id of its own in the shipped DLL: an archetype answers
// it when queried for IID_IVMeshLibrary (and deformable2.dll gets at render
// that way), although it has nothing in common with the interface of the
// VMeshLibrary component.
struct DACOM_NO_VTABLE IVMeshPart : public IDAComponent
{
	// Draws the part for an engine instance. tr, when not NULL, is applied on
	// top of the object-to-world transform of the instance; material, when
	// not NULL, replaces the materials of the mesh. Returns false when there
	// is no mesh to draw.
	virtual bool render(ICamera* camera, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material) = 0;

	// Selects the vertex and index buffer the mesh is in (filling them when
	// they are not valid) and tells where the part starts in each.
	virtual bool get_buffers(MaterialContextVB* out_vertex_buffer, MaterialContextIB* out_index_buffer) = 0;

	virtual const VMeshRef* get_mesh_ref(void) = 0;

	// The "VMeshData" of the mesh of the part, NULL when it is not loaded.
	virtual const VMeshDataHeader* get_mesh_data(void) = 0;
};

#endif // IVMESH_H
