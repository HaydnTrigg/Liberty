#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <vector>

#include <Common/Archetype.h>
#include <Common/EquipDescVector.h>
#include <Common/INI_Reader.h>
#include <DACOM/TSmartPointer.h>
#include <ReadFile/FileSys.h>
#include <RendComp/IMesh.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>

#include "cmn/ShapeDB.h"

/*
 * cmn/ShapeDB.cpp
 *
 * The shape databases, the material hookups of archetypes and instances
 * (every level of detail) and the client archetypes of an equipment list.
 * The texture files' libraries are only held while a ShapeDB file is read:
 * the shapes keep references to their textures.
 */

void ShapeDB_LoadEquipment(const EquipDescVector& equipment, bool param)
{
	for (const EquipDesc& item : equipment.equip)
	{
		Archetype::Equipment* arch = Archetype::GetEquipment(item.get_arch_id());
		if (arch != nullptr && !item.is_internal() && item.is_equipped())
		{
			arch->cliObj->load(param);
		}
	}
}

// Hooks up the materials of the mesh a query gives (an archetype's or an
// instance's current level).
template <class Query>
static void HookUp(Query query)
{
	IMatHookUp* hookup = nullptr;
	if (query(reinterpret_cast<IDAComponent**>(&hookup)) >= GR_OK)
	{
		hookup->hook_up();
		hookup->Release();
	}
}

// The material hookups of every level of detail of an archetype, the last
// level first.
static void HookUpArchetypeLods(ARCHETYPE_INDEX archetype)
{
	S32 count = 0;
	DALib::Renderer->get_archetype_num_lods(archetype, &count);
	for (int i = 0; i < count; i++)
	{
		DALib::Renderer->set_archetype_lod(archetype, count - i - 1);
		HookUp([archetype](IDAComponent** mesh)
		{
			return DALib::Engine->query_archetype_interface(archetype, IID_IMatHookUp, mesh);
		});
	}
}

static bool __cdecl HookUpPart(ARCHETYPE_INDEX, ARCHETYPE_INDEX part, const JointInfo*, void*)
{
	HookUpArchetypeLods(part);
	return true;
}

void ShapeDB_HookUpMaterials(ARCHETYPE_INDEX archetype)
{
	if (DALib::Engine->is_archetype_compound(archetype))
	{
		DALib::Engine->enumerate_archetype_parts(archetype, HookUpPart, nullptr);
	}
	else
	{
		HookUpArchetypeLods(archetype);
	}
}

// The material hookups of every level of detail of an instance, the last
// level first.
static void HookUpInstanceLods(INSTANCE_INDEX instance)
{
	S32 count = 0;
	DALib::Renderer->get_instance_num_lods(instance, &count);
	for (int i = 0; i < count; i++)
	{
		DALib::Renderer->set_instance_lod(instance, count - i - 1);
		HookUp([instance](IDAComponent** mesh)
		{
			return DALib::Engine->query_instance_interface(instance, IID_IMatHookUp, mesh);
		});
	}
}

void ShapeDB_HookUpInstanceMaterials(INSTANCE_INDEX instance)
{
	HookUpInstanceLods(instance);
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, INVALID_INSTANCE_INDEX);
		child != INVALID_INSTANCE_INDEX; child = DALib::Engine->get_instance_child_next(instance, EN_DONT_RECURSE, child))
	{
		HookUpInstanceLods(child);
	}
}

// The texture library's id of a texture name.
static GENRESULT GetTextureID(const char* name, ITL_TEXTURE_ID& id)
{
	CRCString crcname = { name, DACOM_CRC::GetCRC32(name) };
	return DALib::TextureLib->get_texture_id2(&crcname, &id);
}

bool TextureRef::load(const char* name)
{
	release();

	if (GetTextureID(name, texture) != GR_OK)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: texture (%s) is not defined", __FILE__, __LINE__, name);
	}
	return texture != 0;
}

uintptr_t TextureRef::get_rp_texture(U32 frame)
{
	if (texture == 0)
	{
		return 0;
	}

	ITL_TEXTUREFRAME_IRP image;
	DALib::TextureLib->get_texture_frame(texture, frame, &image);
	return image.rp_texture_id;
}

void TextureRef::set(ITL_TEXTURE_ID id)
{
	release();
	texture = id;
	if (texture != 0)
	{
		DALib::TextureLib->add_ref_texture_id(texture, nullptr);
	}
}

void Shape::set_rect(float x, float y, float w, float h, float ulx, float uly, float lrx, float lry)
{
	ITL_TEXTUREFRAME_IRP image;
	U32 tex_width = 0;
	U32 tex_height = 0;
	U32 levels;
	DALib::TextureLib->get_texture_frame(texture, 0, &image);
	DALib::Pipeline->get_texture_dim(reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(image.rp_texture_id)), &tex_width,
		&tex_height, &levels);

	// Values not above 1 are fractions of the texture.
	if (x <= 1.0f && y <= 1.0f)
	{
		x *= tex_width;
		y *= tex_height;
	}

	if (w != 0.0f && h != 0.0f)
	{
		if (w <= 1.0f && h <= 1.0f)
		{
			w *= tex_width;
			h *= tex_height;
		}
	}
	else
	{
		w = static_cast<float>(tex_width);
		h = static_cast<float>(tex_height);
	}

	// The texture coordinates a hundredth of a pixel inside.
	const float right = x + w;
	const float bottom = y + h;
	u0 = (x + 0.01f) / tex_width;
	v0 = (y + 0.01f) / tex_height;
	u1 = (right - 0.01f) / tex_width;
	v1 = (bottom - 0.01f) / tex_height;
	width = static_cast<int>(w);
	height = static_cast<int>(h);

	if (ulx < 0.0f)
	{
		ulx = x;
	}
	if (uly < 0.0f)
	{
		uly = y;
	}
	if (lrx < 0.0f)
	{
		lrx = right;
	}
	if (lry < 0.0f)
	{
		lry = bottom;
	}

	// The inner rectangle relative to the shape: its size and its centre's
	// offset in half sizes of the shape (an odd inner width centres half a
	// pixel to the right).
	const float odd = static_cast<int>(lrx - ulx) % 2 == 1 ? 0.5f : 0.0f;
	const float inner_w = lrx - ulx;
	const float inner_h = lry - uly;

	const float size_x = w != 0.0f ? w : 1.0f;
	const float size_y = h != 0.0f ? h : 1.0f;
	const float center_x = x + size_x * 0.5f;
	const float center_y = y + size_y * 0.5f;
	const float inner_center_x = inner_w * 0.5f + ulx + odd;
	const float inner_center_y = inner_h * 0.5f + uly;

	const float inv_w = 1.0f / (size_x * 0.5f);
	const float inv_h = 1.0f / (size_y * 0.5f);
	scale_x = inner_w * inv_w * 0.5f;
	scale_y = inner_h * inv_h * 0.5f;
	offset_x = (inner_center_x - center_x) * inv_w;
	offset_y = (inner_center_y - center_y) * inv_h;
}

void ShapeMap::unload()
{
	for (auto& [name, shape] : *this)
	{
		shape.release();
	}
	clear();
}

// The texture of that name (a [Texture] section's texture_name or
// tex_shape; 0, with a warning: none). The texture library's reference is
// not kept (the shapes take their own).
static ITL_TEXTURE_ID FindTexture(INI_Reader& ini, const char* name)
{
	ITL_TEXTURE_ID id = 0;
	if (GetTextureID(name, id) != GR_OK)
	{
		ini.log_link("");
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: '%s'\n\nmissing texture (%s)", __FILE__, __LINE__, "", name);
	}
	else
	{
		DALib::TextureLib->release_texture_id(id);
	}
	return id;
}

// A ShapeDB file opened ('dir': its directory; null: the path as it is).
static bool OpenShapeFile(INI_Reader& ini, const char* file, IFileSystem* dir)
{
	char path[MAX_PATH];
	if (dir != nullptr)
	{
		char dir_name[MAX_PATH];
		dir->GetFileName(dir_name, MAX_PATH);
		_makepath(path, nullptr, dir_name, file, nullptr);
	}
	else
	{
		strcpy(path, file);
	}
	return ini.open(path, false);
}

// Reports an error of the file's section (its place through log_link).
#define SHAPEDB_ERROR(ini, text, ...) \
	do \
	{ \
		(ini).log_link(""); \
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s\n" text, __FILE__, __LINE__, "" __VA_OPT__(,) __VA_ARGS__); \
	} while (0)

int ShapeMap::load(const char* file, IFileSystem* dir)
{
	INI_Reader ini;
	std::vector<U32> libraries;		// the texture files' libraries while the file is read

	// The textures are loaded in full.
	U32 old_lod_min = 0;
	DALib::TextureLib->get_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, &old_lod_min);
	DALib::TextureLib->set_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, 0);

	if (OpenShapeFile(ini, file, dir))
	{
		TString<260> current;			// the [Texture] file loaded last
		ITL_TEXTURE_ID texture = 0;		// the texture_name
		bool shaped = true;				// the texture_name was given shapes

		while (ini.read_header())
		{
			Shape* shape = nullptr;		// the shape_name the next dim is for

			if (ini.is_header("Texture"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						texture = 0;
						shaped = true;
						shape = nullptr;

						const TString<260> name(ini.get_value_string(0));
						if (name.len != 0 && _stricmp(current, name) != 0)
						{
							current = name;

							COMPTR<IFileSystem> fs;
							DAFILEDESC desc(current);
							if (DALib::Data->CreateInstance(&desc, fs) == GR_OK)
							{
								U32 library;
								DALib::TextureLib->load_library(fs, &library);
								libraries.push_back(library);
							}
							else
							{
								SHAPEDB_ERROR(ini, "file not found (%s)", static_cast<const char*>(current));
							}
						}
					}
					else if (ini.is_value("name") || ini.is_value("texture_name"))
					{
						if (!shaped)
						{
							SHAPEDB_ERROR(ini, "shape definition never followed texture");
						}

						shape = nullptr;
						shaped = false;
						const TString<260> name(ini.get_value_string(0));
						texture = FindTexture(ini, name);
					}
					else if (ini.is_value("shape_name"))
					{
						shaped = true;
						if (texture == 0)
						{
							SHAPEDB_ERROR(ini, "'shape_name' field must be preceeded by valid 'texture_name' field");
							continue;
						}

						const TString<260> name(ini.get_value_string(0));
						Shape& found = (*this)[TString<24>(name)];
						if (found.texture == 0)
						{
							found.set_texture(texture);
							shape = &found;
						}
						else
						{
							shape = nullptr;
							SHAPEDB_ERROR(ini, "shape name (%s) already found", static_cast<const char*>(name));
						}
					}
					else if (ini.is_value("tex_shape"))
					{
						shape = nullptr;
						texture = 0;
						if (!shaped)
						{
							SHAPEDB_ERROR(ini, "shape definition never followed texture");
						}

						const char* name = ini.get_value_string(0);
						const ITL_TEXTURE_ID id = FindTexture(ini, name);
						if (id != 0)
						{
							Shape& found = (*this)[TString<24>(name)];
							if (found.texture == 0)
							{
								found.set_texture(id);
							}
							else
							{
								SHAPEDB_ERROR(ini, "shape name (%s) already found", name);
							}
						}
					}
					else if (ini.is_value("dim"))
					{
						if (texture == 0)
						{
							SHAPEDB_ERROR(ini, "'dim' field must be preceeded by 'texture_name' field");
						}
						else if (shape == nullptr)
						{
							SHAPEDB_ERROR(ini, "'dim' field must be preceeded by 'shape_name' field");
						}
						else
						{
							// The inner rectangle's corners default to the
							// shape's own.
							auto value = [&ini](unsigned int i)
							{
								return static_cast<float>(!ini.is_value_empty(i) ? ini.value_num(i) : -1.0);
							};
							shape->set_rect(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
								static_cast<float>(ini.value_num(2)), static_cast<float>(ini.value_num(3)), value(4), value(5), value(6),
								value(7));
							shape = nullptr;
						}
					}
					else
					{
						char text[MAX_PATH];
						sprintf(text, "unknown [Shape] parameter %s", ini.get_name_ptr());
						ini.log_link(text);
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, text);
					}
				}
			}
			else if (ini.is_header("Shape"))
			{
				shaped = true;
				TString<260> name;
				float x = 0.0f;
				float y = 0.0f;
				float w = 0.0f;
				float h = 0.0f;
				float ulx = -1.0f;
				float uly = -1.0f;
				float lrx = -1.0f;
				float lry = -1.0f;

				while (ini.read_value())
				{
					if (ini.is_value("name") || ini.is_value("shape_name"))
					{
						name = ini.get_value_string(0);
					}
					else if (ini.is_value("x"))
					{
						x = static_cast<float>(ini.value_num(0));
					}
					else if (ini.is_value("y"))
					{
						y = static_cast<float>(ini.value_num(0));
					}
					else if (ini.is_value("w"))
					{
						w = static_cast<float>(ini.value_num(0));
					}
					else if (ini.is_value("h"))
					{
						h = static_cast<float>(ini.value_num(0));
					}
					else if (ini.is_value("upper_left"))
					{
						ulx = static_cast<float>(ini.value_num(0));
						uly = static_cast<float>(ini.value_num(1));
					}
					else if (ini.is_value("lower_right"))
					{
						lrx = static_cast<float>(ini.value_num(0) + 1.0);
						lry = static_cast<float>(ini.value_num(1) + 1.0);
					}
					else if (ini.is_value("dim"))
					{
						x = static_cast<float>(ini.value_num(0));
						y = static_cast<float>(ini.value_num(1));
						w = static_cast<float>(ini.value_num(2));
						h = static_cast<float>(ini.value_num(3));
						ulx = static_cast<float>(ini.value_num(4));
						uly = static_cast<float>(ini.value_num(5));
						lrx = static_cast<float>(ini.value_num(6));
						lry = static_cast<float>(ini.value_num(7));
					}
					else
					{
						ini.log_link("");
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s\nunknown shape parameter", __FILE__, __LINE__, "");
					}
				}

				if (name.data[0] == 0)
				{
					SHAPEDB_ERROR(ini, "no shape name was specified");
				}
				else if (texture == 0)
				{
					ini.log_link("");
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "bad texture id");
				}
				else
				{
					Shape& found = (*this)[TString<24>(name)];
					if (found.texture != 0)
					{
						SHAPEDB_ERROR(ini, "shape name (%s) already found", static_cast<const char*>(name));
					}
					else
					{
						found.set_texture(texture);
						found.set_rect(x, y, w, h, ulx, uly, lrx, lry);
					}
				}
			}
		}
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: unable to load ShapeDB file '%s'", __FILE__, __LINE__, file);
	}

	for (U32 library : libraries)
	{
		DALib::TextureLib->free_library(library);
	}
	DALib::TextureLib->set_library_state(ITL_STATE_TEXTURE_LOD_LOAD_MIN, old_lod_min);

	return static_cast<int>(size());
}
