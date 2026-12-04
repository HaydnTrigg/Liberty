#include <map>
#include <mutex>

#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <ReadFile/FileSys.h>
#include <RendComp/VMesh/IVMesh.h>
#include <Shading/IMaterialAnimation.h>
#include <Shading/IMaterialLibrary.h>
#include <Shading/ITextureLibrary.h>

#include "PerfOptions.h"
#include "cmn/CliArch.h"
#include "cmn/MaterialLib.h"

/*
 * cmn/MaterialLib.cpp
 *
 * The register of the loaded model files' libraries: one entry per file (by
 * the CRC of its name), shared and reference counted. The register is locked
 * while it changes (the archetypes are loaded by a thread of their own too).
 */

// No texture or material library.
static const U32 NO_LIBRARY = static_cast<U32>(-1);

// A file's libraries.
struct MaterialLibEntry
{
	explicit MaterialLibEntry(U32 id) : id(id)
	{
	}

	// Loads the file's textures; with reduced texture detail no larger than
	// max_size (none for 0, 128 below 0).
	bool load_textures(IFileSystem* fs, int max_size);

	// The materials ready to draw.
	void activate()
	{
		if (materials != NO_LIBRARY)
		{
			DALib::MaterialLib->verify_library(materials, 0, 1.0f);
			DALib::MaterialLib->update_library(materials, 0.0f);
		}
	}

	// One reference less: the libraries go with the last. The references
	// left.
	int release()
	{
		if (--refs <= 0)
		{
			unload();
		}
		return refs;
	}

	// Gives the libraries back.
	void unload()
	{
		if (textures != NO_LIBRARY)
		{
			DALib::TextureLib->free_library(textures);
			textures = NO_LIBRARY;
		}
		if (materials != NO_LIBRARY)
		{
			DALib::MaterialLib->free_library(materials);
			materials = NO_LIBRARY;
		}
		if (animations != nullptr)
		{
			DALib::MatAnimLibrary->free_library(animations);
			animations = nullptr;
		}
		if (meshes != nullptr)
		{
			DALib::VMeshLibrary->free_library(meshes);
			meshes = nullptr;
		}
	}

	U32 id;								// the CRC of the file's name
	U32 textures = NO_LIBRARY;
	U32 materials = NO_LIBRARY;
	VMESHLIBRARY meshes = nullptr;
	HMATANIMLIBRARY animations = nullptr;
	int refs = 1;
};

static std::mutex materialLibLock;

// The entries by the CRC of their file's name.
static std::map<U32, MaterialLibEntry> materialLibs;

// The entry of a file: a new one (true) or the existing one with one more
// reference.
static bool MaterialLib_Add(const char* file, MaterialLibEntry** entry)
{
	std::lock_guard<std::mutex> lock(materialLibLock);
	const U32 id = DACOM_CRC::GetCRC32(file);
	auto [it, inserted] = materialLibs.try_emplace(id, id);
	*entry = &it->second;
	if (!inserted)
	{
		(*entry)->refs++;
	}
	return inserted;
}

static void MaterialLib_Remove(MaterialLibEntry* entry)
{
	std::lock_guard<std::mutex> lock(materialLibLock);
	materialLibs.erase(entry->id);
}

// The file's libraries - textures, materials, material animations, meshes;
// false when it gave none.
static bool MaterialLib_LoadLibraries(MaterialLibEntry* entry, IFileSystem* fs, int id)
{
	const bool textures = entry->load_textures(fs, id);
	GENRESULT materials = GR_GENERIC;
	if (DALib::MaterialLib != nullptr)
	{
		materials = DALib::MaterialLib->load_library(fs, &entry->materials);
	}
	if (DALib::MatAnimLibrary != nullptr)
	{
		entry->animations = DALib::MatAnimLibrary->load_library(fs);
	}
	if (DALib::VMeshLibrary != nullptr)
	{
		entry->meshes = DALib::VMeshLibrary->load_library(fs, -1);
	}
	return textures || materials >= GR_OK || entry->meshes != nullptr || entry->animations != nullptr;
}

bool MaterialLibEntry::load_textures(IFileSystem* fs, int max_size)
{
	U32 old = 0;
	const bool limited = PerfOptions::GetEnumOption(PerfOptions::HIGH_DETAIL_TEXTURES) < 1.0f;
	if (limited)
	{
		if (max_size == 0)
		{
			return false;
		}
		if (max_size < 0)
		{
			max_size = 128;
		}
		DALib::TextureLib->get_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, &old);
		DALib::TextureLib->set_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, max_size);
	}

	const GENRESULT result = DALib::TextureLib->load_library(fs, &textures);
	if (limited)
	{
		DALib::TextureLib->set_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, old);
	}
	return result >= GR_OK;
}

MaterialLibEntry* MaterialLib_Load(const char* file, bool activate, int id)
{
	if (file == nullptr || *file == 0)
	{
		return nullptr;
	}

	MaterialLibEntry* entry;
	if (MaterialLib_Add(file, &entry))
	{
		DAFILEDESC desc(file);
		COMPTR<IFileSystem> fs;
		if (DALib::Data->CreateInstance(&desc, fs) < GR_OK)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: DATA: MaterialLib::Load(%s) couldn't load file.", __FILE__, __LINE__, file);
			MaterialLib_Remove(entry);
			return nullptr;
		}
		else if (!MaterialLib_LoadLibraries(entry, fs, id))
		{
			MaterialLib_Remove(entry);
			return nullptr;
		}
	}

	if (activate)
	{
		entry->activate();
	}
	return entry;
}

MaterialLibEntry* MaterialLib_LoadFrom(IFileSystem* fs, const char* file, bool activate, int id)
{
	MaterialLibEntry* entry;
	if (MaterialLib_Add(file, &entry) && !MaterialLib_LoadLibraries(entry, fs, id))
	{
		MaterialLib_Remove(entry);
		return nullptr;
	}

	if (activate)
	{
		entry->activate();
	}
	return entry;
}

int MaterialLib_LoadList(const std::vector<Archetype::MaterialLibRef>* libs, MaterialLibEntry** loaded, unsigned int max)
{
	int count = 0;
	if (libs != nullptr)
	{
		if (libs->size() > max)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "too many material files passed to the material loader");
		}

		for (const Archetype::MaterialLibRef& lib : *libs)
		{
			if (count >= static_cast<int>(max))
			{
				break;
			}
			loaded[count] = MaterialLib_Load(lib.file, true, lib.id);
			count++;
		}
	}
	return count;
}

int MaterialLib_Activate(MaterialLibEntry* lib)
{
	if (lib == nullptr)
	{
		return -1;
	}

	std::lock_guard<std::mutex> lock(materialLibLock);
	lib->activate();
	return 0;
}

int MaterialLib_Release(MaterialLibEntry** lib)
{
	int refs = -1;
	if (*lib != nullptr)
	{
		std::lock_guard<std::mutex> lock(materialLibLock);
		MaterialLibEntry* entry = *lib;
		refs = entry->release();
		if (refs <= 0)
		{
			materialLibs.erase(entry->id);
		}
	}
	*lib = nullptr;
	return refs;
}

int MaterialLib_ReleaseAll()
{
	std::lock_guard<std::mutex> lock(materialLibLock);
	const int count = static_cast<int>(materialLibs.size());
	for (auto& [id, entry] : materialLibs)
	{
		entry.unload();
	}
	materialLibs.clear();
	return count;
}

void MaterialLib_Update(float dt)
{
	DALib::TextureLib->update(0, dt);
	DALib::MatAnimLibrary->update(MAT_ANIM_ALL_LIBRARIES, dt);
}
