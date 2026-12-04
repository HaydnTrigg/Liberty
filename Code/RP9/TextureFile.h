#pragma once
#ifndef __TEXTUREFILE_H__
#define __TEXTUREFILE_H__

#include "RPTexture.h"

#include "D3D8Compat.h"

/*
 * TextureFile.h
 *
 * The image files of IRPTexture: DDS files in memory (the information of
 * load_dds_info, the textures and cube maps of load_texture / load_cubemap)
 * and the screen shots of print_screen (BMP and TGA).
 */

// The information of a DDS file in memory; GR_FILE_ERROR when it is too
// short, GR_GENERIC when it is no DDS file.
GENRESULT dds_get_info(const void* data, U32 size, DDSInfo* out_info);

// The bytes of a mip level of a format the files hold, rows of 4x4 blocks
// for a compressed format (Direct3D 8's D3DSURFACE_DESC::Size).
U32 level_size(D3DFORMAT format, U32 width, U32 height);

// Creates a managed texture (cube_map: a cube texture) from a DDS file in
// memory. A cube map without mip levels of a 32 bit format gets its mip
// chain made with a box filter.
HRESULT dds_create_texture(IDirect3DDevice9* device, const void* data, U32 size, bool cube_map, IDirect3DBaseTexture9** out_texture);

// Writes the part `rect` (NULL: all) of an A8R8G8B8 surface to a file; the
// extension of the name picks the format (.bmp or .tga).
HRESULT save_surface(const char* filename, IDirect3DSurface9* surface, const RECT* rect);

#endif // __TEXTUREFILE_H__
