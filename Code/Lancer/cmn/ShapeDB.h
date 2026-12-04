#pragma once

#ifndef LANCER_CMN_SHAPEDB_H
#define LANCER_CMN_SHAPEDB_H

#include <string.h>

#include <map>

#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RP9/RenderPipeline.h>
#include <Shading/ITextureLibrary.h>

/*
 * cmn/ShapeDB.h
 *
 * The shape databases: named parts of textures of the texture library. A
 * ShapeDB file's [Texture] sections load texture files and name shapes of
 * their textures (texture_name, then shape_name / dim, or tex_shape: a whole
 * texture); its [Shape] sections name a part of the last texture (x / y / w /
 * h, upper_left / lower_right, dim). A ShapeMap keeps the shapes by name,
 * without case, and remembers its last lookup. The unit also hooks the
 * materials up to archetypes and instances and loads the client archetypes of
 * an equipment list.
 */

struct EquipDescVector;
struct IFileSystem;

// The shapes are kept by name, compared without case.
struct ShapeNameLess
{
	bool operator()(const TString<24>& a, const TString<24>& b) const
	{
		return _stricmp(a.data, b.data) < 0;
	}
};

// A texture of the texture library, with a reference released with it. (As
// shipped the assignment copies the id without a reference of its own.)
struct TextureRef
{
	TextureRef() : texture(0), hasAlpha(-1)
	{
	}

	TextureRef(const TextureRef& other) : texture(0)
	{
		set(other.texture);
		hasAlpha = other.hasAlpha;
	}

	TextureRef& operator=(const TextureRef& other) = default;

	~TextureRef()
	{
		release();
	}

	void release()
	{
		if (texture)
		{
			DALib::TextureLib->release_texture_id(texture);
			texture = 0;
		}
	}

	// The texture of that name (false, with an error: none).
	bool load(const char* name);

	// The render pipeline's texture of a frame (0: none).
	uintptr_t get_rp_texture(U32 frame);

	// The same as the render pipeline's handle (nullptr: none).
	IRP_TEXTUREHANDLE get_rp_handle(U32 frame)
	{
		return reinterpret_cast<IRP_TEXTUREHANDLE>(get_rp_texture(frame));
	}

	// Another texture, with a reference (0: none).
	void set(ITL_TEXTURE_ID id);

	ITL_TEXTURE_ID texture;		// the texture library's id (0: none)
	int hasAlpha;				// the texture has alpha (-1: not asked yet; space/SpaceTerrainRenderComp.h TextureHasAlpha)
};

// A shape: a part of a texture.
struct Shape : public TextureRef
{
	// The texture, the shape the whole of it.
	void set_texture(ITL_TEXTURE_ID id)
	{
		set(id);
		if (texture)
		{
			set_rect(0.0f, 0.0f, 0.0f, 0.0f, -1.0f, -1.0f, -1.0f, -1.0f);
		}
	}

	// The part of the texture (pixels, or fractions of the texture when not
	// above 1; size 0: the whole texture) and an inner rectangle of it (upper
	// left / lower right corners; below 0: the shape's own).
	void set_rect(float x, float y, float w, float h, float ulx, float uly, float lrx, float lry);

	float u0;					// the texture coordinates
	float v0;
	float u1;
	float v1;
	int width;					// the size in pixels
	int height;
	float scale_x;				// the inner rectangle's size relative to the shape's
	float scale_y;
	float offset_x;				// its centre's distance from the shape's centre, in half sizes of the shape
	float offset_y;
};

// The shapes by name and the entry of the last lookup.
class ShapeMap : public std::map<TString<24>, Shape, ShapeNameLess>
{
public:
	ShapeMap() : cache(end())
	{
	}

	// The entry of a name (the name cut to 23 characters; end(): none),
	// through the entry of the last lookup.
	iterator lookup(const char* name)
	{
		TString<24> key(name);
		if (cache == end() || _stricmp(cache->first, key) != 0)
		{
			cache = find(key);
		}
		return cache;
	}

	// The shape of a name (null, with a warning: none).
	Shape* find_shape(const char* name)
	{
		iterator it = lookup(name);
		if (it == end())
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: ShapeDB: unable to find shape '%s'", __FILE__,
				__LINE__, name);
			return nullptr;
		}
		return &it->second;
	}

	// Drops every shape (the textures are not released: unload).
	void clear()
	{
		std::map<TString<24>, Shape, ShapeNameLess>::clear();
		cache = end();
	}

	// The [Texture] / [Shape] sections of a ShapeDB file ('dir': the file's
	// directory; null: the path as it is); the number of shapes after it.
	int load(const char* file, IFileSystem* dir);

	// Releases every shape's texture and drops the shapes.
	void unload();

	iterator cache;
};

// The effects' shapes (space/Effect loads them).
extern ShapeMap effectShapes;

// Loads the client archetypes of each mounted, not internal item of the
// equipment ('param' goes to ICliObj::load).
void ShapeDB_LoadEquipment(const EquipDescVector& equipment, bool param);

// The material hookups of every level of detail of an archetype's parts / of
// an instance and its children.
void ShapeDB_HookUpMaterials(ARCHETYPE_INDEX archetype);
void ShapeDB_HookUpInstanceMaterials(INSTANCE_INDEX instance);

#endif // LANCER_CMN_SHAPEDB_H
