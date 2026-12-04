#pragma once
#ifndef __DX9TEXTURE_H__
#define __DX9TEXTURE_H__

#include "RPTexture.h"
#include "D3D8Compat.h"

/*
 * DX9Texture.h
 *
 * What an IRP_TEXTUREHANDLE points to: a Direct3D texture or cube texture.
 * The handle owns its reference to the texture.
 */

struct DX9Texture
{
	IDirect3DBaseTexture9* texture = nullptr;
	bool cube_map = false;

	DX9Texture(IDirect3DBaseTexture9* _texture, bool _cube_map) :
		texture(_texture),
		cube_map(_cube_map)
	{
	}

	DX9Texture(const DX9Texture&) = delete;
	DX9Texture& operator=(const DX9Texture&) = delete;

	~DX9Texture()
	{
		dispose();
	}

	bool is_valid(void) const
	{
		return texture != nullptr;
	}

	// Releases the Direct3D texture.
	void dispose();

	// The description of a mip level (a face of a cube map has the same).
	HRESULT get_desc(U32 level, D3DSURFACE_DESC* out_desc) const;

	// The number of mip levels.
	U32 get_level_count(void) const;

	// A mip level of a texture, a face (top level) of a cube map; the caller
	// releases the surface.
	HRESULT get_subsurface(U32 subsurface, IDirect3DSurface9** out_surface) const;
};

#endif // __DX9TEXTURE_H__
