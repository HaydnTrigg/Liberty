#pragma once

#ifndef IMATERIALLIBRARY_H
#define IMATERIALLIBRARY_H

#include <DACOM.h>

#include "IMaterial.h"
#include "ITextureLibrary.h"

/*
 * IMaterialLibrary.h
 *
 * Public DACOM interface implemented by shading.dll's MaterialLibrary component
 * (and, through it, MaterialBatcher - the instance DALib actually picks up).
 *
 * Slot order and argument counts match the shipped vtable (stdcall stack purge
 * verified per slot).
 *
 * Every material the library owns is keyed by the CRC of its name and shared:
 * the global set holds one reference and each library that contains the
 * material holds another. Libraries are numbered (create_library / load_library
 * hand out the ids); library id 0 addresses the global set and 0xFFFFFFFF is
 * ignored.
 *
 * Material maps route material names or types to a component CLSID. Patterns
 * are regular expressions searched (unanchored) in the lowercased material
 * name or the material type; the most recently added map is tried first.
 */

struct IFileSystem;

// add_material_map / find_material_map / remove_material_map map_type values.
#define IML_MAP_NAME	0	// pattern is matched against the material name
#define IML_MAP_TYPE	1	// pattern is matched against the material type

// The global options (define_global_option / set_global_option) the shipped
// materials read, each as a boolean. The names are inferred from that use.
#define GLOBAL_OPTION_DETAIL_TEXTURE	0	// the detail map materials use their detail texture stages
#define GLOBAL_OPTION_ATMOSPHERE		1	// AtmosphereMaterial draws
#define GLOBAL_OPTION_EMISSIVE_TEXTURE	2	// DcDtEt uses its emissive texture stage
#define GLOBAL_OPTION_HUD_ANIMATION		4	// flmaterials.dll's HUDAnimMaterial animates and draws

// A material in the library's global set, as returned by create_material_entry.
struct IML_MATERIAL_ENTRY
{
	U32			ref_count;	// one for the global set plus one per containing library
	IMaterial*	material;
};

#define IID_IMaterialLibrary DACOM_MAKE_IID("IMaterialLibrary")
DACOM_INTERFACE(IMaterialLibrary, IID_IMaterialLibrary);

struct DACOM_NO_VTABLE IMaterialLibrary : public IDAComponent
{
	// Material class maps.
	DEFMETHOD(add_material_map)(U32 map_type, const char* pattern, const char* clsid) = 0;
	DEFMETHOD(find_material_map)(U32 map_type, const char* pattern, U32 clsid_buffer_len, char* out_clsid) = 0;
	// Resolves the CLSID of the first map whose pattern matches the material
	// name (IML_MAP_NAME) or type (IML_MAP_TYPE).
	DEFMETHOD(match_material_map)(const char* material_name, const char* material_type, U32 clsid_buffer_len, char* out_clsid) = 0;
	DEFMETHOD(remove_material_map)(U32 map_type, const char* pattern) = 0;

	// Libraries.
	DEFMETHOD(create_library)(U32* out_library_id) = 0;
	// Loads every material under "Material library" in IFS. When out_library_id
	// is not NULL the loaded materials are also gathered into a new library.
	DEFMETHOD(load_library)(IFileSystem* IFS, U32* out_library_id) = 0;
	// The shipped implementation unconditionally returns GR_NOT_IMPLEMENTED.
	DEFMETHOD(sub_6ECCCE0)(DWORD arg1, DWORD arg2) = 0;
	DEFMETHOD(free_library)(U32 library_id) = 0;
	DEFMETHOD(verify_library)(U32 library_id, U32 max_num_passes, float max_detail_level) = 0;
	DEFMETHOD(update_library)(U32 library_id, float dt) = 0;
	DEFMETHOD(set_library_name)(U32 library_id, const char* name) = 0;
	DEFMETHOD(get_library_name)(U32 library_id, char* out_name, U32 max_name_len) = 0;

	// Materials.
	DEFMETHOD(create_material)(const char* material_name, const char* material_class, IDAComponent* outer, IMaterial** out_material) = 0;
	DEFMETHOD(find_material)(const CRCString* material_name, IMaterial** out_material) = 0;
	DEFMETHOD(add_material)(U32 library_id, const CRCString* material_name, IMaterial* material) = 0;
	DEFMETHOD(remove_material)(U32 library_id, const CRCString* material_name) = 0;

	// Enumeration. Library number 0 is always the global set.
	DEFMETHOD(get_library_count)(U32* out_library_count) = 0;
	DEFMETHOD(get_library)(U32 library_num, U32* out_library_id) = 0;
	DEFMETHOD(get_material_count)(U32 library_id, U32* out_material_count) = 0;
	DEFMETHOD(get_material)(U32 library_id, U32 material_num, IMaterial** out_material) = 0;

	// Process-wide material option table shared with the materials (see
	// GLOBAL_OPTION_*).
	DEFMETHOD(define_global_option)(U32 option, const DWORD* value) = 0;
	DEFMETHOD(set_global_option)(U32 option, const DWORD* value) = 0;
	DEFMETHOD(get_global_option)(U32 option, DWORD* out_value) = 0;

	// Not COMAPI: a plain __thiscall virtual. Creates, initializes and names a
	// material component and adds it to the global set. The CLSID comes from the
	// material maps when use_material_maps is set (falling back to
	// material_class). Returns NULL on failure.
	virtual IML_MATERIAL_ENTRY* create_material_entry(const char* material_name, const char* material_class, bool use_material_maps, IDAComponent* outer) = 0;
};

#endif // IMATERIALLIBRARY_H
