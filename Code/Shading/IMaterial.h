#pragma once

#ifndef IMATERIAL_H
#define IMATERIAL_H

#include <DACOM.h>

#include <RP9/RenderPipeline.h>		// D3DPRIMITIVETYPE, IRP_* handles
#include <RP9/VertexBufferDesc.h>

/*
 * IMaterial.h
 *
 * Public DACOM interface implemented by every shading.dll material component.
 *
 * The slot order and argument counts match the vtables of the shipped
 * shading.dll (stdcall stack purge verified per slot); names follow the older
 * DA IMaterial header where the method survived. The shipped implementation
 * lives in dalibs' include/IMaterialImpl.h (see Materials/IMaterialImpl.h).
 */

struct IFileSystem;
struct IMaterial;
class Transform;

//--------------------------------------------------------------------------//
// MaterialContext
//--------------------------------------------------------------------------//

// Vertex buffer already holding the archetype vertices (MaterialContext::vertex_buffer).
struct MaterialContextVB
{
	IRP_VERTEXBUFFERHANDLE	handle;
	U32						unknown4;
	U32						base_vertex;	// added to the render call's start vertex
};

// Index buffer already holding the indices (MaterialContext::index_buffer).
struct MaterialContextIB
{
	IRP_INDEXBUFFERHANDLE	handle;
	U32						base_index;		// added to the render call's start index
};

// Per-draw context handed to apply / unapply / render. Only the fields the
// materials read are named.
struct MaterialContext
{
	intptr_t			inst_index;		// the engine instance being drawn (INSTANCE_INDEX)
	const Transform*	object_to_world;
	const Transform*	world_to_view;
	VertexBufferDesc*	vertices;		// source vertices (C0s.data set = per-vertex colour)
	const U16*			indices;		// index list, indexed by the render call's start index
	MaterialContextVB*	vertex_buffer;	// NULL when the vertices are not in a vertex buffer yet
	MaterialContextIB*	index_buffer;	// used by the IM_RF_PREBOUND path
	IMaterial*			material;		// the face group's own material, which the override materials draw with
	uintptr_t			unknown20;		// an address the component hands its materials (the engine, a face group's context)
};

// IMaterial::render flags.
#define IM_RF_PERSISTENT_VERTICES	0x0004	// batcher: the vertex description outlives the call (not copied)
#define IM_RF_PERSISTENT_INDICES	0x0008	// batcher: the index list outlives the call (not copied)
#define IM_RF_HAS_DEPTH			0x0020	// batcher: the queued primitive carries a view-space depth
#define IM_RF_SORTED			0x0040	// batched materials: sort by the object's view-space depth
#define IM_RF_PREBOUND			0x0100	// vertices and indices are bound; draw through IRPDraw
#define IM_RF_NO_ALPHA_TEST		0x0400	// skip the alpha test of 1-bit alpha textures

//--------------------------------------------------------------------------//
// Material options
//--------------------------------------------------------------------------//

// MATERIAL_OPTION_VALUE::type
#define MOV_NONE			0
#define MOV_U32				1	// u
#define MOV_FLOAT			2	// f
#define MOV_FLOAT3			3	// v[0..2] (RGB colour)
#define MOV_FLOAT4			4	// v[0..3] (RGBA colour)
#define MOV_STRING			5	// string (process heap)
#define MOV_COMPONENT		6	// component (ref-counted)
#define MOV_TEXTURE_NAME	7	// string (process heap)
#define MOV_WRAP_MODE		8	// u: bits 4..7 of the texture flags file
#define MOV_ADDRESS_MODE	9	// u: bits 0..1 (U) or 2..3 (V) of the texture flags file
#define MOV_U32_EX			10	// u

// A typed option value. Strings are allocated on the process heap and
// components hold a reference, so values can cross module boundaries.
struct MATERIAL_OPTION_VALUE
{
	U32 type;
	union
	{
		U32				u;
		float			f;
		float			v[4];
		char*			string;
		IDAComponent*	component;
	};
};

// MATERIAL_OPTION::flags
#define MOF_NOT_PERSISTED	0x00001		// not read from / written to the file system
#define MOF_REQUIRED		0x00004		// meant to be reported when it cannot be loaded (only a trace, which the shipped build compiled out)
#define MOF_ADDRESS_U		0x20000		// MOV_ADDRESS_MODE: the U bits of the flags file
#define MOF_ADDRESS_V		0x40000		// MOV_ADDRESS_MODE: the V bits of the flags file

// One editable material option. name is the file the option is stored in.
struct MATERIAL_OPTION
{
	U32						flags;
	const char*				name;
	const char*				description;
	const void*				reserved;
	MATERIAL_OPTION_VALUE	default_value;
	MATERIAL_OPTION_VALUE	min_value;
	MATERIAL_OPTION_VALUE	max_value;
};

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

// Material names and type names are truncated to this, with the NUL.
#define MATERIAL_NAME_LEN		64

// get_flags bits. The meaning of 0x08, 0x40 and 0x80 is not known yet.
#define IMF_TWO_SIDED			0x01	// drawn twice, the second time with flipped normals / culling
#define IMF_TRANSLUCENT			0x02	// alpha blended
#define IMF_UNKNOWN_08			0x08
#define IMF_BATCHED				0x10	// set by BatchedMaterial on top of the wrapped material's flags
#define IMF_APPLY_PER_PRIMITIVE	0x20	// the batcher applies and unapplies the material around every primitive
#define IMF_UNKNOWN_40			0x40
#define IMF_UNKNOWN_80			0x80

#define IID_IMaterial DACOM_MAKE_IID("IMaterial")
DACOM_INTERFACE(IMaterial, IID_IMaterial);

struct DACOM_NO_VTABLE IMaterial : public IDAComponent
{
	// Acquires the system services (texture library, render pipeline, ...) and
	// applies the option defaults.
	DEFMETHOD(initialize)(IDAComponent* system_container) = 0;

	// Load / save the option values.
	DEFMETHOD(load_from_filesystem)(IFileSystem* IFS) = 0;
	DEFMETHOD(write_to_filesystem)(IFileSystem* IFS) = 0;

	// Connects the textures and checks the material on the current hardware.
	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) = 0;

	// Advance animated textures / material values.
	DEFMETHOD(update)(float dt) = 0;

	// Set (and afterwards restore) the render state needed by this material.
	DEFMETHOD(apply)(MaterialContext* context) = 0;
	DEFMETHOD(unapply)(MaterialContext* context) = 0;

	// Draw an indexed primitive with this material.
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) = 0;

	DEFMETHOD(set_name)(const char* new_name) = 0;
	DEFMETHOD(get_name)(char* out_name, U32 max_name_len) = 0;
	DEFMETHOD(get_type)(char* out_type, U32 max_type_len) = 0;
	DEFMETHOD(get_num_passes)(U32* out_num_passes) = 0;

	// Material capability flags.
	DEFMETHOD(get_flags)(U32* out_flags) = 0;

	// Editable material options.
	DEFMETHOD(get_num_material_options)(U32* out_num_options) = 0;
	DEFMETHOD(get_material_option)(U32 option_index, MATERIAL_OPTION* out_option) = 0;
	DEFMETHOD(get_material_option_value)(U32 option_index, MATERIAL_OPTION_VALUE* out_value) = 0;
	DEFMETHOD(set_material_option_value)(U32 option_index, const MATERIAL_OPTION_VALUE* value) = 0;

	// Not COMAPI: a plain __thiscall virtual returning the material type name
	// (e.g. "BtDetailMapMaterial"); get_type copies this string.
	virtual const char* get_type_name(void) = 0;
};

#endif // IMATERIAL_H
