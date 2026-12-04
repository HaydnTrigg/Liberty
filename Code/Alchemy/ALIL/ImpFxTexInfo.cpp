#include <cstring>

#include <ReadFile/FileSys_Utility.h>

#include "ALIL/ImpFxTexInfo.h"

/*
 * ImpFxTexInfo.cpp
 *
 * ALTexInfo: the texture of an appearance (ImpFxTexInfo.h).
 */

ALTexInfo::ALTexInfo()
{
	nameCrc = 0;
	texture = ITL_INVALID_REF_ID;
	memset(&frame, 0, sizeof(frame));
	frameCount = 0;
	flags = 0;
}

void ALTexInfo::release()
{
	if (texture != ITL_INVALID_REF_ID && g_fxTextures != nullptr)
	{
		g_fxTextures->release_texture_ref(texture);
		texture = ITL_INVALID_REF_ID;
	}
	nameCrc = 0;
}

int ALTexInfo::set_name(const CRCString* name)
{
	if (nameCrc != name->CRC)
	{
		release();
		nameCrc = name->CRC;
	}
	return 0;
}

GENRESULT ALTexInfo::load(IFileSystem* file, char index)
{
	char nameKey[] = "T0_name";
	char flagsKey[] = "T0_flags";
	nameKey[1] = static_cast<char>('0' + index);
	flagsKey[1] = static_cast<char>('0' + index);

	char name[MAX_PATH];
	if (FAILED(read_string(file, nameKey, MAX_PATH, name)))
	{
		nameCrc = 0;
		return GR_GENERIC;
	}

	// A new name lets go of the texture of the old one (the name stays set).
	const U32 crc = DACOM_CRC::GetCRC32(name);
	if (nameCrc != crc)
	{
		if (texture != ITL_INVALID_REF_ID && g_fxTextures != nullptr)
		{
			g_fxTextures->release_texture_ref(texture);
			texture = ITL_INVALID_REF_ID;
		}
		nameCrc = crc;
	}

	if (FAILED(read_type<U32>(file, flagsKey, &flags)))
	{
		flags = 0;
		return GR_GENERIC;
	}
	return GR_OK;
}

void ALTexInfo::create()
{
	if (texture != ITL_INVALID_REF_ID || nameCrc == 0)
	{
		return;
	}

	CRCString key;
	key.pString = "???";
	key.CRC = nameCrc;

	ITL_TEXTURE_ID id;
	if (FAILED(g_fxTextures->get_texture_id2(&key, &id)))
	{
		GENERAL_WARNING("couldnt get effect texture ???");
		return;
	}

	ITL_TEXTURE_REF_ID ref = ITL_INVALID_REF_ID;
	g_fxTextures->add_ref_texture_id(id, &ref);
	g_fxTextures->get_texture_frame_count(id, &frameCount);
	g_fxTextures->release_texture_id(id);

	texture = ref;
	frame.rp_texture_id = 0;
	g_fxTextures->set_texture_ref_play_mode(ref, ITL_PLAY_ONE_TIME);
	g_fxTextures->get_texture_ref_frame(texture, ITL_FRAME_CURRENT, &frame);
}

int ALTexInfo::update(float dt)
{
	if (texture == ITL_INVALID_REF_ID)
	{
		return static_cast<int>(texture);
	}
	g_fxTextures->update_texture_ref(texture, dt);
	return g_fxTextures->get_texture_ref_frame(texture, ITL_FRAME_CURRENT, &frame);
}

int ALTexInfo::get_frame(int frameNumber, ITL_TEXTUREFRAME_IRP* out) const
{
	if (texture == ITL_INVALID_REF_ID)
	{
		return static_cast<int>(texture);
	}
	return g_fxTextures->get_texture_ref_frame(texture, frameNumber, out);
}
