#pragma once

#ifndef LANCER_CMN_SOUNDARCH_H
#define LANCER_CMN_SOUNDARCH_H

#include <Common/ID_String.h>

/*
 * cmn/SoundArch.h
 *
 * The sound archetypes: the [Sound] sections of the sound ini files, kept by
 * nickname. A sound loads its file into the sound manager (DALib::Sound)
 * while it is referenced; the sounds of a persistent class stay loaded while
 * the game is in space or in a base (SoundArch_LoadClasses). A sound may name
 * a replacement for the lower levels of detail (lod1 / lod2; "NONE": no
 * sound), which then takes its references. Archetype::ISound is the
 * interface of these sounds (the unit's Archetype::SoundImpl) and of the
 * voices' lines (cmn/Voice.h).
 */

struct IFileSystem;

namespace Archetype
{
	struct ISound
	{
		// The sound manager's archetype (-1: not loaded).
		virtual int get_handle() = 0;

		// The file of the sound (the sound manager and the streamer open it).
		virtual const char* get_file() const = 0;

		// [Sound] type: 0 sfx, 1 interface, 2 voice, 3 music, 4 ambience.
		virtual int get_type() const = 0;

		// Counts a reference and loads the sound; false if it is not loaded.
		virtual bool AddRef() = 0;

		// Drops a reference (the last frees the sound manager's archetype);
		// the references left.
		virtual int Release() = 0;

		virtual int get_ref_count() = 0;

		// The volume (attenuation, dB).
		virtual int get_attenuation() = 0;

		// The distances of a 3D sound (-1: none).
		virtual float get_min_distance() = 0;
		virtual float get_max_distance() = 0;

		// Played through the streamer (music, ambience, voices of scripts).
		virtual bool is_streamed() = 0;

		virtual bool is_2d_sound() = 0;

		// The pitch to play it at (random within its range).
		virtual float get_pitch() = 0;

		// The sound played for this one: the one of the level of detail (null:
		// none).
		virtual ISound* get_lod_sound()
		{
			return nullptr;
		}

		// The pitch of the playing sound may be bent.
		virtual bool is_pitch_bendable()
		{
			return false;
		}

		// A voice line's priority.
		virtual int get_priority()
		{
			return 0;
		}

		ID_String nickname;
	};
}

// The sound of a nickname (null and a warning: none).
Archetype::ISound* SoundArch_Find(const ID_String& nickname);

// The sounds' level of detail (the options' sound_level_of_detail: 0 - 2).
void SoundArch_SetLodLevel(int level);

// Loads the sounds of the persistent classes of a mask (1 space, 2 base).
void SoundArch_LoadClasses(int mask);

// Releases the sounds of the persistent classes of a mask (LoadClasses'
// references).
void SoundArch_ReleaseClasses(int mask);

// The [Sound] sections of an ini file (a known nickname is redefined, with a
// warning; 'reload' reloads its file even if it did not change); the number
// added.
int SoundArch_Load(const char* file, bool reload);

// Releases every reference and frees the sounds.
void SoundArch_Shutdown();

// The sound manager's archetype of a sound's file, from 'parent' (a voice's
// UTF file) or else from the data; -1 on failure.
int SoundArch_CreateArchetype(Archetype::ISound* sound, IFileSystem* parent);

#endif // LANCER_CMN_SOUNDARCH_H
