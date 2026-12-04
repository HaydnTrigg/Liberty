#pragma once

#ifndef IMPFXTEXINFO_H
#define IMPFXTEXINFO_H

#include "AlchemyInternal.h"

/*
 * ImpFxTexInfo.h
 *
 * ALTexInfo: the texture an appearance draws with. The texture is found in
 * the texture library (g_fxTextures) by the CRC of its name, held through a
 * texture reference and played frame by frame. (ImpFxTexInfo.cpp)
 */

class ALTexInfo
{
public:
	ALTexInfo();

	~ALTexInfo()
	{
		release();
	}

	// Lets go of the texture reference and forgets the name.
	void release();
	// Takes over the name's CRC (the reference goes when the name changed);
	// returns 0.
	int set_name(const CRCString* name);
	// The name ("T<index>_name") and the flags ("T<index>_flags") of a texture
	// stage from the file.
	GENRESULT load(IFileSystem* file, char index);
	// The texture reference of the name, its frame count and first frame
	// ("couldnt get effect texture" when the library does not have it).
	void create();
	// Advances the reference by dt and fetches its current frame.
	int update(float dt);
	int get_frame(int frameNumber, ITL_TEXTUREFRAME_IRP* out) const;

	U32 nameCrc;					// DACOM_CRC::GetCRC32 of the texture name (0: none)
	ITL_TEXTURE_REF_ID texture;		// ITL_INVALID_REF_ID: none
	ITL_TEXTUREFRAME_IRP frame;		// the current frame
	U32 frameCount;
	U32 flags;						// T<index>_flags
};

#endif // IMPFXTEXINFO_H
