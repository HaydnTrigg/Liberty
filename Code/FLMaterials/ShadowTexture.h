#pragma once

#ifndef SHADOWTEXTURE_H
#define SHADOWTEXTURE_H

#include <DACOM.h>
#include <Shading/ITextureLibrary.h>

/*
 * ShadowTexture.h
 *
 * The texture of the projected shadows ("efxshadow", from efx.txm): looked up
 * in the texture library the first time it is wanted (ShadowMaterial::apply,
 * FLAppearance's shadow draw) and given back when the holder goes. The
 * original's shadows_inl.h.
 */

#define SHADOW_TEXTURE_NAME		"efxshadow"

struct ShadowTexture
{
	ShadowTexture() = default;
	ShadowTexture(const ShadowTexture&) = delete;
	ShadowTexture& operator=(const ShadowTexture&) = delete;

	~ShadowTexture()
	{
		if (texture_id != 0)
		{
			library->release_texture_id(texture_id);
		}
	}

	// Looks the texture up in the library, once.
	void init(ITextureLibraryA* texture_library)
	{
		if (initialized)
		{
			return;
		}
		initialized = true;
		library = texture_library;

		CRCString crc_name = { SHADOW_TEXTURE_NAME, DACOM_CRC::GetCRC32(SHADOW_TEXTURE_NAME) };
		if (library->get_texture_id2(&crc_name, &texture_id) < GR_OK)
		{
			GENERAL_WARNING("couldnt find texture '" SHADOW_TEXTURE_NAME "' (from efx.txm?)");
			return;
		}

		ITL_TEXTUREFRAME_IRP frame;
		if (library->get_texture_frame(texture_id, 0, &frame) >= GR_OK)
		{
			texture = frame.rp_texture_id;
		}
	}

	ITextureLibraryA*	library = nullptr;		// the library the texture was looked up in
	uintptr_t			texture = 0;			// the render pipeline texture of its first frame (0: not found)
	ITL_TEXTURE_ID		texture_id = 0;			// its texture library id (0: not found)
	bool				initialized = false;	// the lookup was tried
};

#endif // SHADOWTEXTURE_H
