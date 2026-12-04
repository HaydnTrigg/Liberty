#pragma once

#ifndef LANCER_CMN_SWAPPEDMATERIAL_H
#define LANCER_CMN_SWAPPEDMATERIAL_H

#include <DALib/DALib.h>
#include <Shading/ITextureLibrary.h>

/*
 * cmn/SwappedMaterial.h
 *
 * A material of the loaded material libraries whose texture (its "Dt_name"
 * option) can be swapped for another one and back: the video screens of the
 * mission and news vendors. The material is found by name (the start of its
 * name, without case).
 */

class SwappedMaterial
{
public:
	SwappedMaterial();

	// release().
	~SwappedMaterial();

	// Gives the material its own texture back, frees the names and the
	// textures and forgets the material (the object can be used again).
	void release();

	// Forgets everything, frees nothing.
	void reset();

	// The material of that name and its own texture; false if no material
	// has the name.
	bool set_material(const char* name);

	// The texture of that name (loaded from the file as a texture, else as a
	// texture library) in the material's own texture's place.
	void swap(const char* texture, const char* file);

	const char* get_material() const
	{
		return material;
	}

private:
	// The name and the id of the material's own texture (false: no material
	// of that name).
	bool load();

	// The material's Dt_name option.
	void set_texture(const char* texture);

	void release_textures()
	{
		if (texture_id)
		{
			DALib::TextureLib->release_texture_id(texture_id);
			texture_id = 0;
		}
		if (swap_id)
		{
			DALib::TextureLib->release_texture_id(swap_id);
			swap_id = 0;
		}
	}

	// The material's own texture back.
	void restore()
	{
		if (swapped)
		{
			set_texture(texture);
			release_textures();
			swapped = false;
		}
	}

	char* material;			// the material's name (malloc_strcpy)
	char* texture;			// its own texture's name (malloc_strcpy)
	ITL_TEXTURE_ID texture_id;	// the texture library's id of its own texture (a reference held; 0: none)
	ITL_TEXTURE_ID swap_id;	// the texture swapped in (a reference held; 0: none)
	bool swapped;
};

#endif // LANCER_CMN_SWAPPEDMATERIAL_H
