#pragma once

#ifndef LANCER_GF_SCRIPTSOUND_H
#define LANCER_GF_SCRIPTSOUND_H

#include "cmn/Sound.h"
#include "gf/Script.h"
#include "gf/ScriptSequence.h"
#include "gf/ThornComponent.h"

/*
 * gf/ScriptSound.h
 *
 * The sound entities of a script (gf/ScriptSound.cpp): a sound of the [Sound]
 * archetypes, a voice line of a character's voice profile (the speaker is an
 * entity of the script, found when every entity is made) or the room's
 * background ambience / music, whose attenuation is the volume of the
 * scripts' sounds (scriptSequences); the engines' sounds of the player's ship
 * (gf/ShipObject.h); a reference to a sound entity of the running script
 * sequences.
 */

class CharacterObject;

namespace Archetype
{
	struct ISound;
}

struct Thorn_Sound : Thorn_Component
{
	Thorn_Sound(const Csys& csys, ThornScript* script, const ThornEntity& entity);
	~Thorn_Sound() override;

	// The [Sound] of that nickname, or a voice line.
	void init(const char* name, bool voice);

	// The voice line of the speaker's voice.
	void load_voice(unsigned int voice_id, CharacterObject* character);

	void set_speaker(const char* speaker);
	// Played as a 3D sound (the entity's THORN_3D_SOUND).
	void set_spatial(bool value);

	// A faction rebuff line whose sound has finished.
	bool is_finished();

	// The speaker's voice found among the entities.
	void link(Thorn_Component** components, int count) override;

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	// The volume, the pan and the position to the sound.
	void update_sound() override;

	// The room's background ambience or music.
	bool is_background() override
	{
		return music || ambient;
	}

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override;
	DEFMETHOD(get_transform)(Transform& transform) override;

	// ISoundControl
	DEFMETHOD(start_sound)(const ThornSoundEvent& event, U32 time) override;
	DEFMETHOD(stop_sound)(const ThornSoundEvent& event) override;
	DEFMETHOD(set_attenuation)(SINGLE attenuation) override;
	DEFMETHOD(set_pan)(SINGLE pan) override;
	DEFMETHOD(get_attenuation)(SINGLE& attenuation) override;
	DEFMETHOD(get_pan)(SINGLE& pan) override;
	DEFMETHOD(set_properties)(const ThornAudioProperties& props, U32 property_mask) override;
	DEFMETHOD(get_properties)(ThornAudioProperties& props, U32 property_mask) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override;
	DEFMETHOD(set_orientation)(const Matrix& orientation) override;
	DEFMETHOD(get_position)(Vector& position) override;
	DEFMETHOD(get_orientation)(Matrix& orientation) override;

	// The attenuation, and for the background ambience the volume of the
	// scripts' sounds.
	void apply_attenuation(float value)
	{
		attenuation = value;
		if (ambient)
		{
			scriptSequences.set_volume(value);
		}
	}

	// The sound stopped and out of the script's sounds.
	void release()
	{
		script->remove_sound(sound);
		if (sound != nullptr)
		{
			sound->stop();
			sound->Release();
			sound = nullptr;
		}
	}

	char*					name;
	char*					speaker;
	bool					voice;
	bool					spatial;		// a 3D sound
	bool					ambient;		// BackgroundAmbient
	bool					music;			// BackgroundMusic
	bool					rebuff;			// the voice line is a faction rebuff
	Archetype::ISound*		arch;
	Sound::Source*			sound;
	bool					sequence_volume;	// the scripts' volume applies (the script's sequence_volume)
	float					attenuation;
	float					pan;
	float					dmin;
	float					dmax;
	U32						ain;
	U32						aout;
	float					atout;
	float					rmix;
	Csys					frame;
};

// The engines' sounds of the player's ship.
struct Thorn_PlayerEngineSound : Thorn_Component
{
	Thorn_PlayerEngineSound(const Csys& csys, ThornScript* script, const ThornEntity& entity);
	~Thorn_PlayerEngineSound() override;

	// The engines' sounds stopped.
	void stop() override;

	INSTANCE_INDEX get_instance() override
	{
		return -1;
	}

	// ISoundControl
	DEFMETHOD(start_sound)(const ThornSoundEvent& event, U32 time) override;
	DEFMETHOD(stop_sound)(const ThornSoundEvent& event) override;
	DEFMETHOD(set_attenuation)(SINGLE attenuation) override;
	DEFMETHOD(get_attenuation)(SINGLE& attenuation) override;
	DEFMETHOD(set_properties)(const ThornAudioProperties& props, U32 property_mask) override;
	DEFMETHOD(get_properties)(ThornAudioProperties& props, U32 property_mask) override;

	float					attenuation;
};

struct Thorn_SoundReference : Thorn_Component
{
	// The sound entity of the label in the running scripts.
	Thorn_SoundReference(const Csys& csys, ThornScript* script, const ThornEntity& entity);
	~Thorn_SoundReference() override;

	void stop() override
	{
		reference = nullptr;
	}

	INSTANCE_INDEX get_instance() override
	{
		if (reference != nullptr)
		{
			return reference->get_instance();
		}
		return -1;
	}

	// ICompoundControl
	DEFMETHOD(set_transform)(const Transform& transform) override
	{
		if (reference != nullptr)
		{
			return reference->set_transform(transform);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_transform)(Transform& transform) override
	{
		if (reference != nullptr)
		{
			return reference->get_transform(transform);
		}
		return GR_GENERIC;
	}

	// ISoundControl
	DEFMETHOD(start_sound)(const ThornSoundEvent& event, U32 time) override;

	DEFMETHOD(stop_sound)(const ThornSoundEvent& event) override
	{
		return GR_OK;
	}

	DEFMETHOD(set_attenuation)(SINGLE attenuation) override;
	DEFMETHOD(set_pan)(SINGLE pan) override;
	DEFMETHOD(get_attenuation)(SINGLE& attenuation) override;
	DEFMETHOD(get_pan)(SINGLE& pan) override;
	DEFMETHOD(set_properties)(const ThornAudioProperties& props, U32 property_mask) override;
	DEFMETHOD(get_properties)(ThornAudioProperties& props, U32 property_mask) override;

	// IGeoTransformControl
	DEFMETHOD(set_position)(const Vector& position) override
	{
		if (reference != nullptr)
		{
			return reference->set_position(position);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(set_orientation)(const Matrix& orientation) override
	{
		if (reference != nullptr)
		{
			return reference->set_orientation(orientation);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_position)(Vector& position) override
	{
		if (reference != nullptr)
		{
			return reference->get_position(position);
		}
		return GR_GENERIC;
	}

	DEFMETHOD(get_orientation)(Matrix& orientation) override
	{
		if (reference != nullptr)
		{
			return reference->get_orientation(orientation);
		}
		return GR_GENERIC;
	}

	Thorn_Component*		reference;
};

#endif // LANCER_GF_SCRIPTSOUND_H
