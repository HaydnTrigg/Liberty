#include <DACOM.h>

#include "MaterialLibrary.h"

#include <windows.h>
#include <string.h>

#include <algorithm>

#include <ReadFile/FileSys.h>				// IFileSystem, DAFILEDESC
#include <DACOM/IProfileParser_Utility.h>	// IProfileParser, COMPTR
#include <Core/TempStr.h>					// TEMPSTR

/*
 * MaterialLibrary.cpp
 *
 * shading.dll - the DACOM "MaterialLibrary" component.
 *
 * Ported from the shipped shading.dll (dalibs Src/Shading/Materials/
 * MaterialLibrary.cpp). The original's VC6 containers are replaced by their
 * std:: equivalents with the same ordering: the material maps are a list with
 * the newest map first, the global set and the libraries are maps keyed by
 * name CRC and library id.
 */

#define MATERIAL_LIBRARY_DIRECTORY	"Material library"
#define MATERIAL_COUNT_FILE			"Material count"
#define MATERIAL_TYPE_FILE			"Type"
#define MATERIAL_MAP_SECTION		"MaterialMap"

#define MATERIAL_TYPE_FILE_MAX		259		// longest "Type" file read

#define INVALID_LIBRARY_ID			0xFFFFFFFF

//--------------------------------------------------------------------------//
// MaterialPattern
//--------------------------------------------------------------------------//

MaterialPattern::MaterialPattern(const char* pattern)
{
	if (pattern == nullptr)
	{
		return;
	}

	try
	{
		regex = std::make_unique<std::regex>(pattern, std::regex::ECMAScript | std::regex::nosubs | std::regex::optimize);
	}
	catch (const std::regex_error&)
	{
		regex.reset();
	}
}

/*
 * Unanchored search, like Spencer's regexec: '^' and '$' anchor to the ends of
 * the string, anything else may match anywhere in it.
 */
bool MaterialPattern::match(const char* str) const
{
	return regex != nullptr && str != nullptr && std::regex_search(str, *regex);
}

//--------------------------------------------------------------------------//
// Global option table
//--------------------------------------------------------------------------//

std::vector<MaterialGlobalOption>& GetMaterialGlobalOptions()
{
	static std::vector<MaterialGlobalOption> options(5, MaterialGlobalOption{ false, 0xFFFFFFFF });
	return options;
}

//--------------------------------------------------------------------------//
// Profile line helpers
//--------------------------------------------------------------------------//

// Skips leading blanks.
static char* skip_blanks(char* str)
{
	while (*str == ' ' || *str == '\t')
	{
		++str;
	}
	return str;
}

// Walks back from 'last' over any of 'trim' and terminates the string after the
// last character kept. Never walks before 'begin'.
static void terminate_after(char* begin, char* last, const char* trim)
{
	while (last >= begin && *last != 0 && strchr(trim, *last) != nullptr)
	{
		--last;
	}
	last[1] = 0;
}

//--------------------------------------------------------------------------//
// MaterialLibrary
//--------------------------------------------------------------------------//

MaterialLibrary::MaterialMap::MaterialMap(U32 _map_type, const char* _pattern, const char* _clsid) :
	compiled(_pattern),
	map_type(_map_type),
	pattern(_pattern != nullptr ? _pattern : ""),
	clsid(_clsid != nullptr ? _clsid : "")
{
}

MaterialLibrary::MaterialLibrary() :
	next_library_id(1),
	system_services(nullptr)
{
}

/*
 * As in the shipped component the materials still in the global set are not
 * released here; only the bookkeeping is freed.
 */
MaterialLibrary::~MaterialLibrary()
{
}

/*
 * One-time initialization, driven by the DACOM factory. The aggregate outer is
 * the system container, handed to every material's initialize().
 */
GENRESULT MaterialLibrary::init(AGGDESC* info)
{
	system_services = info->outer;
	return GR_OK;
}

IML_MATERIAL_ENTRY* MaterialLibrary::find_entry(U32 crc)
{
	MATERIAL_MAP::iterator it = materials.find(crc);
	return it != materials.end() ? &it->second : nullptr;
}

U32 MaterialLibrary::insert_library(const std::vector<U32>& library_materials)
{
	const U32 library_id = next_library_id;

	Library& library = libraries[library_id];
	library.name.clear();
	library.materials = library_materials;

	next_library_id++;
	return library_id;
}

/*
 * Reads the [MaterialMap] section. Each line is either
 *     <type pattern> = <clsid>
 * or
 *     <keyword> = <pattern> = <clsid>
 * where a keyword of "name" makes a name map and anything else a type map.
 */
void MaterialLibrary::load_material_maps(void)
{
	COMPTR<IProfileParser> parser;
	if (DACOM_Acquire()->QueryInterface(IID_IProfileParser, parser) < GR_OK)
	{
		return;
	}

	HANDLE section = parser->CreateSection(MATERIAL_MAP_SECTION);
	if (section == 0)
	{
		return;
	}

	char line[1024 + 4];
	for (U32 line_number = 0; parser->ReadProfileLine(section, line_number, line, 1024) != 0; line_number++)
	{
		char* last = strrchr(line, '=');
		if (last == nullptr)
		{
			continue;
		}

		char* first = strchr(line, '=');
		char* pattern;
		U32 map_type;

		if (first == last)
		{
			pattern = line;
			map_type = IML_MAP_TYPE;
		}
		else
		{
			char* keyword = skip_blanks(line);
			terminate_after(line, first, "=; \t");
			map_type = (_stricmp(keyword, "name") != 0) ? IML_MAP_TYPE : IML_MAP_NAME;
			pattern = first + 1;
		}

		pattern = skip_blanks(pattern);
		terminate_after(line, last, "=; \t");

		char* clsid = skip_blanks(last + 1);
		terminate_after(clsid, clsid + strlen(clsid) - 1, "; \t");

		add_material_map(map_type, pattern, clsid);
	}

	parser->CloseSection(section);
}

/*
 * Builds an instance of the material's component, initializes and names it
 * and adds it to the global set with a single (global) reference.
 */
IML_MATERIAL_ENTRY* MaterialLibrary::create_material_entry(const char* material_name, const char* material_class, bool use_material_maps, IDAComponent* outer)
{
	const U32 crc = DACOM_CRC::GetCRC32(material_name);

	char name[MATERIAL_NAME_LEN];
	strncpy(name, material_name, sizeof(name));
	name[sizeof(name) - 1] = 0;
	_strlwr(name);

	char type[MATERIAL_NAME_LEN];
	strncpy(type, material_class, sizeof(type));
	type[sizeof(type) - 1] = 0;

	char clsid[MATERIAL_CLSID_LEN];
	if (!use_material_maps || match_material_map(name, type, sizeof(clsid), clsid) < GR_OK)
	{
		strcpy(clsid, type);
	}

	IDAComponent* inner = nullptr;
	AGGDESC desc(clsid);
	desc.outer = outer;
	desc.inner = &inner;

	IDAComponent* component = nullptr;
	if (DACOM_Acquire()->CreateInstance(&desc, (void**)&component) < GR_OK)
	{
		GENERAL_WARNING(TEMPSTR("Unable to create material '%s' ('%s', '%s')\n", name, type, clsid));
		return nullptr;
	}

	IML_MATERIAL_ENTRY* entry = nullptr;

	IMaterial* material = nullptr;
	if (component->QueryInterface(IID_IMaterial, (void**)&material) >= GR_OK)
	{
		if (material->initialize(system_services) >= GR_OK)
		{
			material->set_name(name);

			entry = &materials[crc];
			entry->material = material;
			material->AddRef();
			entry->ref_count = 1;
		}

		material->Release();
	}

	component->Release();
	return entry;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary - material maps
//--------------------------------------------------------------------------//

GENRESULT MaterialLibrary::add_material_map(U32 map_type, const char* pattern, const char* clsid)
{
	GENERAL_NOTICE(TEMPSTR("Adding material map: %s:%s:%s", (map_type == IML_MAP_TYPE) ? "Type" : "Name", pattern, clsid));

	char clsid_buffer[MATERIAL_NAME_LEN];
	strncpy(clsid_buffer, clsid, sizeof(clsid_buffer));
	clsid_buffer[sizeof(clsid_buffer) - 1] = 0;

	material_maps.emplace_front(map_type, pattern, clsid_buffer);
	return GR_OK;
}

GENRESULT MaterialLibrary::find_material_map(U32 map_type, const char* pattern, U32 clsid_buffer_len, char* out_clsid)
{
	for (const MaterialMap& map : material_maps)
	{
		if (map.map_type == map_type && strcmp(map.pattern.c_str(), pattern) == 0)
		{
			strcpy(out_clsid, map.clsid.c_str());
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT MaterialLibrary::match_material_map(const char* material_name, const char* material_type, U32 clsid_buffer_len, char* out_clsid)
{
	for (const MaterialMap& map : material_maps)
	{
		const bool matched =
			(map.map_type == IML_MAP_NAME) ? map.compiled.match(material_name) :
			(map.map_type == IML_MAP_TYPE) ? map.compiled.match(material_type) :
			false;

		if (matched)
		{
			strcpy(out_clsid, map.clsid.c_str());
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT MaterialLibrary::remove_material_map(U32 map_type, const char* pattern)
{
	for (std::list<MaterialMap>::iterator it = material_maps.begin(); it != material_maps.end(); ++it)
	{
		if (it->map_type == map_type && strcmp(pattern, it->pattern.c_str()) == 0)
		{
			material_maps.erase(it);
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary - libraries
//--------------------------------------------------------------------------//

GENRESULT MaterialLibrary::create_library(U32* out_library_id)
{
	*out_library_id = insert_library(std::vector<U32>());
	return GR_OK;
}

/*
 * Every sub-directory of "Material library" is one material: its name is the
 * directory name and its type the contents of the "Type" file inside it.
 * Materials already in the global set are shared rather than reloaded.
 */
GENRESULT MaterialLibrary::load_library(IFileSystem* IFS, U32* out_library_id)
{
	if (IFS == nullptr)
	{
		GENERAL_WARNING("IFileSystem argument is NULL in MaterialLibrary::load_library");
		return GR_GENERIC;
	}

	bool loaded = false;
	std::vector<U32> library_materials;

	if (IFS->SetCurrentDirectory(MATERIAL_LIBRARY_DIRECTORY))
	{
		// The material count is read but not otherwise used.
		DAFILEDESC count_desc(MATERIAL_COUNT_FILE);
		HANDLE count_file = IFS->OpenChild(&count_desc);
		if (count_file != INVALID_HANDLE_VALUE)
		{
			U32 material_count;
			DWORD bytes_read;
			IFS->ReadFile(count_file, &material_count, sizeof(material_count), &bytes_read, 0);
			IFS->CloseHandle(count_file);
		}

		WIN32_FIND_DATA find_data;
		HANDLE search = IFS->FindFirstFile("*.*", &find_data);
		if (search != INVALID_HANDLE_VALUE)
		{
			do
			{
				if (find_data.cFileName[0] == '.' || (find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0)
				{
					continue;
				}

				const U32 crc = DACOM_CRC::GetCRC32(find_data.cFileName);

				IML_MATERIAL_ENTRY* entry = find_entry(crc);
				if (entry != nullptr)
				{
					if (out_library_id != nullptr)
					{
						entry->ref_count++;
						entry->material->AddRef();
						library_materials.push_back(crc);
					}
					continue;
				}

				if (!IFS->SetCurrentDirectory(find_data.cFileName))
				{
					continue;
				}

				char type[MATERIAL_TYPE_FILE_MAX + 1];
				bool have_type = false;

				DAFILEDESC type_desc(MATERIAL_TYPE_FILE);
				HANDLE type_file = IFS->OpenChild(&type_desc);
				if (type_file != INVALID_HANDLE_VALUE)
				{
					DWORD size = IFS->GetFileSize(type_file, 0);
					if (size >= MATERIAL_TYPE_FILE_MAX)
					{
						size = MATERIAL_TYPE_FILE_MAX;
					}

					DWORD bytes_read = 0;
					if (IFS->ReadFile(type_file, type, size, &bytes_read, 0) && bytes_read == size)
					{
						type[bytes_read] = 0;
						have_type = true;
					}

					IFS->CloseHandle(type_file);
				}

				if (have_type)
				{
					entry = create_material_entry(find_data.cFileName, type, true, nullptr);
					if (entry != nullptr)
					{
						if (entry->material->load_from_filesystem(IFS) < GR_OK)
						{
							GENERAL_NOTICE(TEMPSTR("Unable to load material '%s' as type '%s'\n", find_data.cFileName, type));

							CRCString crc_name = { find_data.cFileName, crc };
							remove_material(0, &crc_name);
						}
						else
						{
							entry->material->set_name(find_data.cFileName);

							if (out_library_id != nullptr)
							{
								entry->ref_count++;
								entry->material->AddRef();
								library_materials.push_back(crc);
							}
						}
					}
				}

				IFS->SetCurrentDirectory("..");
			}
			while (IFS->FindNextFile(search, &find_data));

			IFS->FindClose(search);
		}

		IFS->SetCurrentDirectory("..");

		if (out_library_id != nullptr)
		{
			*out_library_id = insert_library(library_materials);
		}

		loaded = true;
	}

	if (out_library_id != nullptr && !loaded)
	{
		*out_library_id = INVALID_LIBRARY_ID;
	}

	return loaded ? GR_OK : GR_GENERIC;
}

GENRESULT MaterialLibrary::sub_6ECCCE0(DWORD arg1, DWORD arg2)
{
	return GR_NOT_IMPLEMENTED;
}

/*
 * Drops a library's references. A material that is left with only the global
 * reference is released and removed from the global set. Library 0 releases
 * every material only the global set still holds.
 */
GENRESULT MaterialLibrary::free_library(U32 library_id)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		for (MATERIAL_MAP::iterator it = materials.begin(); it != materials.end(); )
		{
			IML_MATERIAL_ENTRY& entry = it->second;
			if (entry.ref_count > 1)
			{
				++it;
				continue;
			}

			entry.ref_count--;
			entry.material->Release();
			entry.material = nullptr;
			it = materials.erase(it);
		}

		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library == libraries.end())
	{
		return GR_GENERIC;
	}

	for (U32 crc : library->second.materials)
	{
		MATERIAL_MAP::iterator it = materials.find(crc);
		if (it == materials.end())
		{
			continue;
		}

		IML_MATERIAL_ENTRY& entry = it->second;
		if (entry.ref_count > 1)
		{
			entry.ref_count--;
			entry.material->Release();
		}

		if (entry.ref_count <= 1)
		{
			entry.ref_count--;
			entry.material->Release();
			entry.material = nullptr;
			materials.erase(it);
		}
	}

	libraries.erase(library);
	return GR_OK;
}

GENRESULT MaterialLibrary::verify_library(U32 library_id, U32 max_num_passes, float max_detail_level)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		for (MATERIAL_MAP::value_type& it : materials)
		{
			it.second.material->verify(max_num_passes, max_detail_level);
		}
		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library != libraries.end())
	{
		for (U32 crc : library->second.materials)
		{
			if (IML_MATERIAL_ENTRY* entry = find_entry(crc))
			{
				entry->material->verify(max_num_passes, max_detail_level);
			}
		}
	}

	return GR_OK;
}

GENRESULT MaterialLibrary::update_library(U32 library_id, float dt)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		for (MATERIAL_MAP::value_type& it : materials)
		{
			it.second.material->update(dt);
		}
		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library != libraries.end())
	{
		for (U32 crc : library->second.materials)
		{
			if (IML_MATERIAL_ENTRY* entry = find_entry(crc))
			{
				entry->material->update(dt);
			}
		}
	}

	return GR_OK;
}

GENRESULT MaterialLibrary::set_library_name(U32 library_id, const char* name)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		return GR_GENERIC;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library == libraries.end())
	{
		return GR_GENERIC;
	}

	library->second.name = (name != nullptr) ? name : "";
	return GR_OK;
}

GENRESULT MaterialLibrary::get_library_name(U32 library_id, char* out_name, U32 max_name_len)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		return GR_GENERIC;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library == libraries.end())
	{
		return GR_GENERIC;
	}

	if (library->second.name.empty())
	{
		*out_name = 0;
		return GR_OK;
	}

	strncpy(out_name, library->second.name.c_str(), max_name_len);
	out_name[max_name_len - 1] = 0;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary - materials
//--------------------------------------------------------------------------//

/*
 * Returns the material of that name, creating it (through the material maps)
 * when the global set does not have it yet.
 */
GENRESULT MaterialLibrary::create_material(const char* material_name, const char* material_class, IDAComponent* outer, IMaterial** out_material)
{
	IML_MATERIAL_ENTRY* entry = find_entry(DACOM_CRC::GetCRC32(material_name));
	if (entry == nullptr)
	{
		entry = create_material_entry(material_name, material_class, true, outer);
		if (entry == nullptr)
		{
			return GR_GENERIC;
		}
	}

	*out_material = entry->material;
	if (entry->material != nullptr)
	{
		entry->material->AddRef();
	}
	return GR_OK;
}

GENRESULT MaterialLibrary::find_material(const CRCString* material_name, IMaterial** out_material)
{
	IML_MATERIAL_ENTRY* entry = find_entry(material_name->CRC);
	if (entry == nullptr)
	{
		return GR_GENERIC;
	}

	*out_material = entry->material;
	entry->material->AddRef();
	return GR_OK;
}

/*
 * Adds a material to the global set (one reference) and, for a non-zero
 * library id, to that library (one more). Adding a material the global set
 * already has only succeeds for a library.
 */
GENRESULT MaterialLibrary::add_material(U32 library_id, const CRCString* material_name, IMaterial* material)
{
	if (library_id != 0)
	{
		LIBRARY_MAP::iterator library = libraries.find(library_id);
		if (library == libraries.end())
		{
			return GR_GENERIC;
		}

		library->second.materials.push_back(material_name->CRC);
	}

	IML_MATERIAL_ENTRY* entry = find_entry(material_name->CRC);
	if (entry != nullptr)
	{
		if (library_id == 0)
		{
			return GR_GENERIC;
		}

		entry->ref_count++;
		entry->material->AddRef();
		return GR_OK;
	}

	IML_MATERIAL_ENTRY& new_entry = materials[material_name->CRC];
	new_entry.material = material;
	if (material != nullptr)
	{
		material->AddRef();
	}
	new_entry.ref_count = 1;

	if (library_id != 0)
	{
		new_entry.ref_count = 2;
		new_entry.material->AddRef();
	}

	return GR_OK;
}

/*
 * Library 0 drops the global reference; any other library drops its own. The
 * entry leaves the global set once at most one reference is left.
 *
 * Faithful to the shipped code: removing from a library erases the entry
 * without releasing the global reference, and removing from the global set
 * keeps the entry (with a NULL material) while libraries still hold it. The
 * original dereferenced a missing entry; that case returns here instead.
 */
GENRESULT MaterialLibrary::remove_material(U32 library_id, const CRCString* material_name)
{
	GENRESULT result = GR_OK;

	IML_MATERIAL_ENTRY* entry = find_entry(material_name->CRC);

	if (library_id != 0)
	{
		LIBRARY_MAP::iterator library = libraries.find(library_id);
		if (library == libraries.end())
		{
			result = GR_GENERIC;
		}
		else
		{
			std::vector<U32>& library_materials = library->second.materials;
			std::vector<U32>::iterator it = std::find(library_materials.begin(), library_materials.end(), material_name->CRC);
			if (it != library_materials.end())
			{
				library_materials.erase(it);

				if (entry != nullptr && entry->ref_count > 1)
				{
					entry->ref_count--;
					entry->material->Release();
				}
			}
		}
	}
	else if (entry != nullptr)
	{
		entry->ref_count--;
		entry->material->Release();
		entry->material = nullptr;
	}

	if (entry == nullptr || entry->ref_count > 1)
	{
		return result;
	}

	materials.erase(material_name->CRC);
	return result;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary - enumeration
//--------------------------------------------------------------------------//

GENRESULT MaterialLibrary::get_library_count(U32* out_library_count)
{
	*out_library_count = (U32)libraries.size() + 1;
	return GR_OK;
}

GENRESULT MaterialLibrary::get_library(U32 library_num, U32* out_library_id)
{
	if (library_num >= libraries.size() + 1)
	{
		return GR_GENERIC;
	}

	if (library_num == 0)
	{
		*out_library_id = 0;
		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.begin();
	std::advance(library, library_num - 1);
	*out_library_id = library->first;
	return GR_OK;
}

GENRESULT MaterialLibrary::get_material_count(U32 library_id, U32* out_material_count)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		*out_material_count = (U32)materials.size();
		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library == libraries.end())
	{
		return GR_GENERIC;
	}

	*out_material_count = (U32)library->second.materials.size();
	return GR_OK;
}

GENRESULT MaterialLibrary::get_material(U32 library_id, U32 material_num, IMaterial** out_material)
{
	if (library_id == INVALID_LIBRARY_ID)
	{
		return (GENRESULT)library_id;
	}

	if (library_id == 0)
	{
		if (material_num >= materials.size())
		{
			return GR_GENERIC;
		}

		MATERIAL_MAP::iterator it = materials.begin();
		std::advance(it, material_num);

		*out_material = it->second.material;
		it->second.material->AddRef();
		return GR_OK;
	}

	LIBRARY_MAP::iterator library = libraries.find(library_id);
	if (library == libraries.end() || material_num >= library->second.materials.size())
	{
		return GR_GENERIC;
	}

	IML_MATERIAL_ENTRY* entry = find_entry(library->second.materials[material_num]);
	if (entry == nullptr)
	{
		return GR_GENERIC;
	}

	*out_material = entry->material;
	if (entry->material != nullptr)
	{
		entry->material->AddRef();
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary - global options
//--------------------------------------------------------------------------//

/*
 * Grows the table as needed (new entries are undefined, value 0xFFFFFFFF) and
 * marks the option defined with the given value.
 */
GENRESULT MaterialLibrary::define_global_option(U32 option, const DWORD* value)
{
	std::vector<MaterialGlobalOption>& options = GetMaterialGlobalOptions();
	if (option >= options.size())
	{
		options.resize(option + 1, MaterialGlobalOption{ false, 0xFFFFFFFF });
	}

	options[option].value = *value;
	options[option].defined = true;
	return GR_OK;
}

/*
 * The shipped code indexed the table unchecked; out-of-range options fail here.
 */
GENRESULT MaterialLibrary::set_global_option(U32 option, const DWORD* value)
{
	std::vector<MaterialGlobalOption>& options = GetMaterialGlobalOptions();
	if (option >= options.size())
	{
		return GR_GENERIC;
	}

	options[option].value = *value;
	return GR_OK;
}

GENRESULT MaterialLibrary::get_global_option(U32 option, DWORD* out_value)
{
	std::vector<MaterialGlobalOption>& options = GetMaterialGlobalOptions();
	if (option >= options.size())
	{
		return GR_GENERIC;
	}

	*out_value = options[option].value;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IAggregateComponent
//--------------------------------------------------------------------------//

/*
 * Loads the material maps from the DACOM profile. Fails only when the profile
 * parser is unavailable.
 */
GENRESULT MaterialLibrary::Initialize(void)
{
	COMPTR<IProfileParser> parser;
	if (DACOM_Acquire()->QueryInterface(IID_IProfileParser, parser) < GR_OK)
	{
		return GR_GENERIC;
	}

	load_material_maps();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (Shading/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_materialLibraryFactory = nullptr;

extern "C"
{
	/*
	 * Registers the MaterialLibrary component factory with the component manager.
	 */
	void Register_MaterialLibrary()
	{
		g_materialLibraryFactory = RegisterComponentFactory<DAComponentAggregate<MaterialLibrary>>(DACOM_LIBRARY_NAME, CLSID_MaterialLibrary, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the MaterialLibrary component factory.
	 */
	void Shutdown_MaterialLibrary()
	{
		if (g_materialLibraryFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_materialLibraryFactory, CLSID_MaterialLibrary);
			g_materialLibraryFactory = nullptr;
		}
	}
}
