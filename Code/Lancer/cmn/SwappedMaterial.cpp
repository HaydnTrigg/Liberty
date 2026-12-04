#include <string.h>

#include <Common/Common.h>
#include <DACOM/DACOM.h>
#include <Shading/IMaterial.h>
#include <Shading/IMaterialLibrary.h>

#include "cmn/SwappedMaterial.h"

/*
 * cmn/SwappedMaterial.cpp
 *
 * A material whose texture is swapped: the material is looked up by name in
 * the material libraries, its texture is its "Dt_name" option.
 */

// A material option value that gives back what it owns: the material hands
// out strings on the process heap and components with a reference.
struct OwnedOptionValue : MATERIAL_OPTION_VALUE
{
	OwnedOptionValue()
	{
		type = MOV_NONE;
		memset(v, 0, sizeof(v));
	}

	~OwnedOptionValue()
	{
		Clear(this);
	}

	OwnedOptionValue(const OwnedOptionValue&) = delete;
	OwnedOptionValue& operator=(const OwnedOptionValue&) = delete;

	// The string replaced by a copy of 'text'.
	void set_string(const char* text)
	{
		if (string != nullptr)
		{
			HeapFree(GetProcessHeap(), 0, string);
		}
		string = static_cast<char*>(HeapAlloc(GetProcessHeap(), 0, strlen(text) + 1));
		strcpy(string, text);
	}

	static void Clear(MATERIAL_OPTION_VALUE* value)
	{
		switch (value->type)
		{
		case MOV_STRING:
		case MOV_TEXTURE_NAME:
			if (value->string != nullptr)
			{
				HeapFree(GetProcessHeap(), 0, value->string);
			}
			break;
		case MOV_COMPONENT:
			if (value->component != nullptr)
			{
				value->component->Release();
			}
			break;
		}
		value->string = nullptr;
	}
};

// A material option whose values give back what they own.
struct OwnedOption : MATERIAL_OPTION
{
	OwnedOption()
	{
		memset(static_cast<MATERIAL_OPTION*>(this), 0, sizeof(MATERIAL_OPTION));
	}

	~OwnedOption()
	{
		OwnedOptionValue::Clear(&default_value);
		OwnedOptionValue::Clear(&min_value);
		OwnedOptionValue::Clear(&max_value);
	}

	OwnedOption(const OwnedOption&) = delete;
	OwnedOption& operator=(const OwnedOption&) = delete;
};

// The material of the first library whose name starts with 'name' (without
// case), with a reference; null if there is none.
static IMaterial* FindMaterial(const char* name)
{
	U32 count;
	DALib::MaterialLib->get_material_count(0, &count);

	for (U32 i = 0; i < count; i++)
	{
		IMaterial* found = nullptr;
		DALib::MaterialLib->get_material(0, i, &found);

		char buffer[1024];
		found->get_name(buffer, sizeof(buffer) - 1);
		if (_strnicmp(buffer, name, strlen(name)) == 0)
		{
			return found;
		}

		found->Release();
	}
	return nullptr;
}

// Calls 'use' with the index and the value of every Dt_name option of the
// material that names a texture; false if there is none.
template <class Use>
static bool ForEachTextureOption(IMaterial* material, Use use)
{
	U32 options;
	material->get_num_material_options(&options);

	bool found = false;
	for (U32 i = 0; i < options; i++)
	{
		OwnedOption option;
		material->get_material_option(i, &option);
		if (strcmp(option.name, "Dt_name") == 0)
		{
			OwnedOptionValue value;
			material->get_material_option_value(i, &value);
			if (value.type == MOV_TEXTURE_NAME)
			{
				use(i, value);
				found = true;
			}
		}
	}
	return found;
}

SwappedMaterial::SwappedMaterial()
{
	reset();
}

void SwappedMaterial::reset()
{
	material = nullptr;
	texture = nullptr;
	texture_id = 0;
	swap_id = 0;
	swapped = false;
}

SwappedMaterial::~SwappedMaterial()
{
	release();
}

void SwappedMaterial::release()
{
	restore();
	malloc_strfree(&material);
	malloc_strfree(&texture);
	release_textures();
	reset();
}

bool SwappedMaterial::load()
{
	IMaterial* mat = FindMaterial(material);
	if (mat == nullptr)
	{
		return false;
	}

	const bool found = ForEachTextureOption(mat, [this](U32, MATERIAL_OPTION_VALUE& value)
	{
		malloc_strcpy(&texture, value.string);
		CRCString id = { texture, DACOM_CRC::GetCRC32(texture) };
		DALib::TextureLib->get_texture_id2(&id, &texture_id);
	});
	if (!found)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find Dt_name parameter in material %s", __FILE__, __LINE__, get_material());
	}

	mat->Release();
	return true;
}

void SwappedMaterial::set_texture(const char* name)
{
	IMaterial* mat = FindMaterial(material);
	if (mat == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: cannot find material name %s\n", __FILE__, __LINE__, get_material());
		return;
	}

	const bool found = ForEachTextureOption(mat, [mat, name](U32 index, MATERIAL_OPTION_VALUE& value)
	{
		static_cast<OwnedOptionValue&>(value).set_string(name);
		mat->set_material_option_value(index, &value);
	});
	if (!found)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot find Dt_name parameter in material %s", __FILE__, __LINE__, get_material());
	}

	mat->verify(0, 1.0f);
	mat->Release();
}

bool SwappedMaterial::set_material(const char* name)
{
	malloc_strcpy(&material, name);
	const bool result = load();
	swapped = false;
	return result;
}

void SwappedMaterial::swap(const char* name, const char* file)
{
	restore();

	// The texture from the file, as a texture or else as a texture library.
	IFileSystem* fs;
	DAEngine_create_filesystem(file, &fs, "UTF");
	CRCString id = { name, DACOM_CRC::GetCRC32(name) };
	if (DALib::TextureLib->load_texture(fs, name) != GR_OK)
	{
		U32 library;
		DALib::TextureLib->load_library(fs, &library);
		DALib::TextureLib->get_texture_id2(&id, &swap_id);
		DALib::TextureLib->free_library(library);
	}
	else
	{
		DALib::TextureLib->get_texture_id2(&id, &swap_id);
	}
	DAEngine_release_filesystem(&fs);

	set_texture(name);
	swapped = true;
}
