#pragma once

#ifndef MATERIALLIBRARY_H
#define MATERIALLIBRARY_H

#include <list>
#include <map>
#include <memory>
#include <regex>
#include <string>
#include <vector>

#include "IMaterialLibrary.h"

/*
 * MaterialLibrary.h
 *
 * The DACOM "MaterialLibrary" component, implementing IMaterialLibrary and
 * IAggregateComponent. A plain DACOM component (the IDAComponent / aggregation
 * plumbing is supplied by the DAComponentAggregate<> wrapper); the registration
 * hooks are the hand-written Register_/Shutdown_MaterialLibrary in
 * MaterialLibrary.cpp.
 */
#define CLSID_MaterialLibrary "MaterialLibrary"

// Longest component name a material map can resolve a material to, with the NUL.
#define MATERIAL_CLSID_LEN	260

// A compiled material-map / batch-map pattern. The shipped DLL used Henry
// Spencer's regexp package; the patterns in dacom.ini only use the subset
// (^ $ . * literals) that std::regex's ECMAScript grammar treats the same way.
// A pattern that fails to compile never matches.
struct MaterialPattern
{
	explicit MaterialPattern(const char* pattern);

	bool match(const char* str) const;

	std::unique_ptr<std::regex> regex;
};

// One entry of the process-wide material option table (see
// IMaterialLibrary::define_global_option).
struct MaterialGlobalOption
{
	bool	defined;
	DWORD	value;
};

// The option table, shared by the library and the materials. Starts with five
// undefined entries.
std::vector<MaterialGlobalOption>& GetMaterialGlobalOptions();

// Reads a global option (GLOBAL_OPTION_*) as a boolean. An option that was
// never defined reads as set.
inline bool IsMaterialGlobalOptionSet(U32 option)
{
	return GetMaterialGlobalOptions()[option].value != 0;
}

struct MaterialLibrary : public IMaterialLibrary, public IAggregateComponent
{
	BEGIN_DACOM_MAP_INBOUND(MaterialLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IMaterialLibrary, IMaterialLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
		END_DACOM_MAP()

	MaterialLibrary();
	~MaterialLibrary();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// *** IMaterialLibrary methods ***

	DEFMETHOD(add_material_map)(U32 map_type, const char* pattern, const char* clsid) override;
	DEFMETHOD(find_material_map)(U32 map_type, const char* pattern, U32 clsid_buffer_len, char* out_clsid) override;
	DEFMETHOD(match_material_map)(const char* material_name, const char* material_type, U32 clsid_buffer_len, char* out_clsid) override;
	DEFMETHOD(remove_material_map)(U32 map_type, const char* pattern) override;

	DEFMETHOD(create_library)(U32* out_library_id) override;
	DEFMETHOD(load_library)(IFileSystem* IFS, U32* out_library_id) override;
	DEFMETHOD(sub_6ECCCE0)(DWORD arg1, DWORD arg2) override;
	DEFMETHOD(free_library)(U32 library_id) override;
	DEFMETHOD(verify_library)(U32 library_id, U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update_library)(U32 library_id, float dt) override;
	DEFMETHOD(set_library_name)(U32 library_id, const char* name) override;
	DEFMETHOD(get_library_name)(U32 library_id, char* out_name, U32 max_name_len) override;

	DEFMETHOD(create_material)(const char* material_name, const char* material_class, IDAComponent* outer, IMaterial** out_material) override;
	DEFMETHOD(find_material)(const CRCString* material_name, IMaterial** out_material) override;
	DEFMETHOD(add_material)(U32 library_id, const CRCString* material_name, IMaterial* material) override;
	DEFMETHOD(remove_material)(U32 library_id, const CRCString* material_name) override;

	DEFMETHOD(get_library_count)(U32* out_library_count) override;
	DEFMETHOD(get_library)(U32 library_num, U32* out_library_id) override;
	DEFMETHOD(get_material_count)(U32 library_id, U32* out_material_count) override;
	DEFMETHOD(get_material)(U32 library_id, U32 material_num, IMaterial** out_material) override;

	DEFMETHOD(define_global_option)(U32 option, const DWORD* value) override;
	DEFMETHOD(set_global_option)(U32 option, const DWORD* value) override;
	DEFMETHOD(get_global_option)(U32 option, DWORD* out_value) override;

	IML_MATERIAL_ENTRY* create_material_entry(const char* material_name, const char* material_class, bool use_material_maps, IDAComponent* outer) override;

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

protected:

	struct MaterialMap
	{
		MaterialMap(U32 map_type, const char* pattern, const char* clsid);

		MaterialPattern	compiled;
		U32				map_type;
		std::string		pattern;
		std::string		clsid;
	};

	struct Library
	{
		std::string			name;		// empty when the library is unnamed
		std::vector<U32>	materials;	// name CRCs of the contained materials
	};

	typedef std::map<U32, IML_MATERIAL_ENTRY>	MATERIAL_MAP;
	typedef std::map<U32, Library>				LIBRARY_MAP;

	// Looks up a material of the global set by name CRC.
	IML_MATERIAL_ENTRY* find_entry(U32 crc);

	// Adds a library holding the given materials and returns its new id.
	U32 insert_library(const std::vector<U32>& materials);

	// Reads the [MaterialMap] section of the DACOM profile.
	void load_material_maps(void);

	std::list<MaterialMap>	material_maps;		// most recently added first
	MATERIAL_MAP			materials;			// global set, keyed by name CRC
	LIBRARY_MAP				libraries;			// keyed by library id
	U32						next_library_id;
	IDAComponent*			system_services;	// the aggregate outer (system container)
};

/*
 * Component registration hooks, invoked from shading.dll's entry point
 * (DllMain.cpp). SHADING_DEC is the host module's export/import decoration.
 */
extern "C"
{
	SHADING_DEC void Register_MaterialLibrary();
	SHADING_DEC void Shutdown_MaterialLibrary();
}

#endif // MATERIALLIBRARY_H
