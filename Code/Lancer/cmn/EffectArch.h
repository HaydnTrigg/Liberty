#pragma once

#ifndef LANCER_CMN_EFFECTARCH_H
#define LANCER_CMN_EFFECTARCH_H

#include <windows.h>

#include <Common/CacheString.h>
#include <Common/ID_String.h>
#include <Common/TString.h>

/*
 * cmn/EffectArch.h
 *
 * The effect archetypes: the [Effect] sections of the effects ini files
 * ("effect archetype" in the messages). An effect names its type
 * (space/EffectTypes.h), a visual effect, a generic one or a beam
 * (cmn/VisEffectArch.h), a sound (cmn/SoundArch.h) and a light. The same
 * files carry [EffectLOD], [EffectType], [VisEffect] and [BeamSpear] /
 * [BeamBolt] sections, which EffectArch_Load hands to their owners. The
 * archetypes are kept by nickname id; a second definition is dropped or, when
 * the loader is told to redefine, its changed parts are taken over (with a
 * warning for each). Members are named after the ini keys and the names the
 * redefine warnings print.
 */

class INI_Reader;
struct VisBeamArch;
struct VisEffectArch;

namespace Archetype
{
	struct ISound;
}

struct EffectArch
{
	EffectArch();

	// Drops the references still held (with a warning).
	~EffectArch();

	// One value of an [Effect] section (false: not one of its keys).
	bool read(INI_Reader& ini);

	// A second definition of the effect: takes over its changed parts.
	void redefine(const EffectArch& other);

	// A reference to the effect (its visual effect and sound are referenced
	// too); the references after it. 'param' is not used.
	int AddRef(bool param);

	int Release();

	// The light of the effect.
	struct LightEffect
	{
		TString<32> name;			// lgt_effect
		float range_scale;			// lgt_range_scale (1)
		float time_scale;			// lgt_time_scale (1)
	};

	int effect_type;				// effect_type (space/EffectTypes.h; EFT_NUMTYPES: unknown)
	ID_String nickname;				// nickname
	VisEffectArch* vis_effect;		// vis_effect
	CacheString vis_effect_name;	// the visual effect's nickname
	VisEffectArch* vis_generic;		// vis_generic
	VisBeamArch* vis_beam;			// vis_beam
	Archetype::ISound* snd_effect;	// snd_effect
	LightEffect lgt_effect;
	float lgt_radius;				// lgt_radius
	union
	{
		struct
		{
			BYTE r, g, b, a;
		} lgt_color;				// lgt_color = r, g, b (white, alpha 255)
		DWORD lgt_color_value;
	};
	union
	{
		struct
		{
			bool looping : 1;		// the effect type's run_time is negative
		};
		DWORD flags;
	};
	int refs;
};

// The [Effect] sections of an effects file (and the other sections it
// carries; the visual effects are started first); the number of new effects.
int EffectArch_Load(const char* file, bool redefine);

// Destroys every effect, then shuts the visual effects down.
void EffectArch_Shutdown();

// The effect of a nickname id (null: none).
EffectArch* EffectArch_Find(const unsigned int& id);

#endif // LANCER_CMN_EFFECTARCH_H
