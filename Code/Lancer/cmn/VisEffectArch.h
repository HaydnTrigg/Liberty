#pragma once

#ifndef LANCER_CMN_VISEFFECTARCH_H
#define LANCER_CMN_VISEFFECTARCH_H

#include <vector>

#include <Common/CacheString.h>
#include <x86math/3dMath.h>

#include "cmn/ALELib.h"
#include "cmn/MaterialLib.h"

/*
 * cmn/VisEffectArch.h
 *
 * The visual effects ([VisEffect]: an Alchemy effect of an .ale library and
 * its texture libraries), the screen sizes of the effects' levels of detail
 * ([EffectLOD]) and the beams ([BeamSpear] / [BeamBolt]), kept by nickname.
 * The effects files carry their sections (cmn/EffectArch.h). Members are
 * named after the ini keys.
 */

class INI_Reader;
struct ICamera;

struct VisEffectArch
{
	VisEffectArch() : flags(0), references(0), library(-1)
	{
	}

	// Releases the textures and the library if the effect is referenced.
	~VisEffectArch();

	// One value of the section (false: not one of its keys).
	bool read(INI_Reader& ini);

	// A reference; the first loads the textures and the .ale library (true
	// only then, if the library loaded).
	bool AddRef();

	// A reference less; true when the last one was dropped (the effect is
	// unloaded).
	bool Release();

	// The texture libraries (one that fails to load leaves the list); false
	// if the last one failed.
	bool load_textures();

	void release_textures()
	{
		for (MaterialLibEntry*& material : materials)
		{
			MaterialLib_Release(&material);
		}
		materials.clear();
	}

	void unload()
	{
		release_textures();
		ALELib::Release(library);
		library = -1;
	}

	CacheString nickname;
	int effect_crc;							// effect_crc
	UniqueCacheString alchemy;				// alchemy (the .ale file)
	std::vector<UniqueCacheString> textures;	// textures (texture library files)
	union
	{
		bool has_alpha : 1;					// has_alpha
		unsigned int flags;
	};
	int references;
	int library;							// ALELib's id (-1: not loaded)
	std::vector<MaterialLibEntry*> materials;	// the loaded texture libraries
};

// [BeamSpear] / [BeamBolt]: a weapon's beam. The colours are read as 0 - 255
// and kept as 0 - 1.
struct VisBeamArch
{
	VisBeamArch();

	// One value of the section (false: not one of its keys).
	bool read(INI_Reader& ini);

	// The lengths at least the widths, the brightnesses 0.01 - 1.
	void validate();

	CacheString nickname;
	int type;								// 0: [BeamSpear], 1: [BeamBolt]
	int head_texture;						// head_texture: 0 star, 1 ball
	int trail_texture;						// trail_texture: 0 wide, 1 thin
	Vector tip_color;						// tip_color
	Vector tail_color;						// tail_color
	Vector core_color;						// core_color
	Vector sec_core_color;					// sec_core_color
	Vector outter_color;					// outter_color
	Vector sec_outter_color;				// sec_outter_color
	float head_brightness;					// head_brightness
	float trail_brightness;					// trail_brightness
	float tip_length;						// tip_length
	float tail_length;						// tail_length
	float core_length;						// core_length
	float core_width;						// core_width
	float sec_core_width;					// sec_core_width
	float head_width;						// head_width
	float flash_size;						// flash_size
	float unknown7C;						// (1; not read)
};

// The effect / beam of a nickname (null: none).
VisEffectArch* VisEffectArch_Find(const CacheString& nickname);
VisBeamArch* VisBeamArch_Find(const CacheString& nickname);

// An [EffectLOD] section (its type first).
bool VisEffectArch_ReadLod(INI_Reader& ini);

// A [VisEffect] section.
bool VisEffectArch_Read(INI_Reader& ini);

// A [BeamSpear] / [BeamBolt] section.
bool VisBeamArch_Read(INI_Reader& ini);

// Hands Alchemy and the effect library to the Fx runtime (once).
void VisEffectArch_Startup();

void VisEffectArch_Shutdown();

// The scale (0 - 1) of an effect of a type at a distance by the screen sizes
// of its LOD type (1 when the type has none); false when it is smaller than
// the type's min_screen_size.
bool VisEffectArch_GetLodScale(int effect_type, ICamera* camera, float distance, float* scale);

#endif // LANCER_CMN_VISEFFECTARCH_H
