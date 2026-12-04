#include <stdlib.h>
#include <string.h>

#include <Common/Common.h>
#include <Common/ID_String.h>

#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Voice.h"
#include "gf/CharacterObject.h"
#include "gf/Script.h"
#include "gf/ScriptSequence.h"
#include "gf/ScriptSound.h"
#include "gf/ShipObject.h"

/*
 * gf/ScriptSound.cpp
 *
 * The sound entities of a script. A sound entity plays a [Sound] archetype,
 * a voice line of its speaker's voice profile (the speaker is an actor of
 * the script, found once every entity is made) or controls the room's
 * background ambience or music; the ambience's attenuation is the volume of
 * all the scripts' sounds. The player's engine sound entity forwards to the
 * engines of the player's ship; a sound reference to the sound entity of its
 * name in the running script sequences.
 */

namespace
{
	// The prefix of Trent's numbered lines: the script names the count, one
	// of them is played at random.
	constexpr char TrentLinePrefix[] = "$BGCS_Trent_";
}

Thorn_Sound::Thorn_Sound(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity), name(nullptr), speaker(nullptr), voice(false), spatial(false), ambient(false),
	music(false), rebuff(false), arch(nullptr), sound(nullptr), sequence_volume(false), attenuation(0), pan(0), dmin(1.0e9f),
	dmax(1.0e9f), ain(360), aout(360), atout(0), rmix(0)
{
	frame.pos = Vector(0.0f, 0.0f, 0.0f);
	frame.orient.set_identity();
}

// The background ambience or music only lets go of its reference: the
// sound plays on after the script.
Thorn_Sound::~Thorn_Sound()
{
	malloc_strfree(&name);
	malloc_strfree(&speaker);
	if (!is_background())
	{
		release();
	}
	else if (sound != nullptr)
	{
		sound->Release();
		sound = nullptr;
	}
}

void Thorn_Sound::init(const char* name, bool voice)
{
	malloc_strcpy(&this->name, name);
	this->voice = voice;
	if (_stricmp(name, BackgroundAmbient) == 0)
	{
		ambient = true;
		Sound_GetAmbient(&sound);
		return;
	}
	if (_stricmp(name, BackgroundMusic) == 0)
	{
		music = true;
		Sound_GetMusic(&sound);
		return;
	}
	if (!this->voice && this->name != nullptr && *this->name != 0)
	{
		arch = SoundArch_Find(ID_String(this->name));
	}
}

// The generic lines become the character's own; one of Trent's numbered
// lines is picked at random.
void Thorn_Sound::load_voice(unsigned int voice_id, CharacterObject* character)
{
	if (!voice || name == nullptr || *name == 0)
	{
		return;
	}

	const char* line = name;
	if (_stricmp(name, CharacterLine5) == 0 || _stricmp(name, CharacterLine6) == 0 || _stricmp(name, CharacterLine1) == 0
		|| _stricmp(name, CharacterLine2) == 0)
	{
		line = character->get_line(name);
		rebuff = false;
	}
	if (_stricmp(name, CharacterLine3) == 0 || _stricmp(name, CharacterLine4) == 0)
	{
		line = character->get_line(name);
		rebuff = true;
	}

	char buffer[256];
	if (_strnicmp(name, TrentLinePrefix, strlen(TrentLinePrefix)) == 0)
	{
		// As shipped: the number replaces the last '_' and the line's name
		// starts two characters in ("$BGCS_Trent_3" -> "GCS_Trent1").
		strcpy(buffer, name);
		char* number = strrchr(buffer, '_');
		const int count = atoi(number + 1);
		const int value = rand() * count / 32768;
		_ltoa(value, number, 10);
		line = buffer + 2;
		rebuff = false;
	}

	const unsigned int id = CreateID(line);
	VoiceProfile* profile = Voice_Find(voice_id);
	if (profile == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Voice profile %u does not exist\n", __FILE__, __LINE__, voice_id);
		return;
	}

	Archetype::ISound* found = profile->find_line(id);
	if (found == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Voice profile %s (%x) does not support message %s", __FILE__, __LINE__,
			profile->get_name(), voice_id, line);
		return;
	}
	arch = found;
}

void Thorn_Sound::set_speaker(const char* speaker)
{
	if (speaker != nullptr)
	{
		malloc_strcpy(&this->speaker, speaker);
	}
}

void Thorn_Sound::set_spatial(bool value)
{
	spatial = value;
}

void Thorn_Sound::link(Thorn_Component** components, int count)
{
	if (!voice)
	{
		return;
	}

	U32 voice_id = 0;
	CharacterObject* character = nullptr;
	bool found = false;
	for (int i = 0; i < count; i++)
	{
		if (components[i] != nullptr && components[i]->get_speaker(speaker, &voice_id, &character))
		{
			found = true;
			break;
		}
	}
	if (!found)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Speaker name %s for sound %s in script %s does not match any entity names, sound cannot play",
			__FILE__, __LINE__, speaker, name, script->name);
		return;
	}
	load_voice(voice_id, character);
}

// Source::is_finished, despite the name the callers give the result
// (ThornScript::get_sound_overrun).
bool Thorn_Sound::is_finished()
{
	return sound != nullptr && rebuff && sound->is_finished();
}

GENRESULT Thorn_Sound::set_position(const Vector& position)
{
	frame.pos = position;
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::set_orientation(const Matrix& orientation)
{
	frame.orient = orientation;
	return GR_OK;
}

GENRESULT Thorn_Sound::set_transform(const Transform& transform)
{
	frame.pos = transform.translation;
	frame.orient = transform;
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::get_position(Vector& position)
{
	position = frame.pos;
	return GR_OK;
}

GENRESULT Thorn_Sound::get_orientation(Matrix& orientation)
{
	orientation = frame.orient;
	return GR_OK;
}

GENRESULT Thorn_Sound::get_transform(Transform& transform)
{
	transform.translation = frame.pos;
	static_cast<Matrix&>(transform) = frame.orient;
	return GR_OK;
}

// A streamed sound (a voice line) was made when the script started; the
// others are made now.
GENRESULT Thorn_Sound::start_sound(const ThornSoundEvent& event, U32 time)
{
	stop_sound(event);
	if (script->finished)
	{
		return GR_OK;
	}

	const int offset = event.start_time - event.event_time + time;
	if (arch != nullptr)
	{
		if (!arch->is_streamed())
		{
			SoundParams params;
			params.streamed = false;
			params.is_3d = spatial;
			params.loop = (event.thorn_flags & THORN_LOOP_SOUND) != 0;
			params.offset = offset;
			Sound_Play(arch, &params, &sound, false);
		}
		else
		{
			sound = script->play_sound(event.event_id, offset);
		}
	}
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::stop_sound(const ThornSoundEvent& event)
{
	if (!is_background())
	{
		release();
	}
	return GR_OK;
}

void Thorn_Sound::update_sound()
{
	float volume = scriptSequences.get_volume();
	if (is_background() || !sequence_volume)
	{
		volume = 0;
	}
	if (sound != nullptr)
	{
		sound->set_volume(volume + attenuation);
		sound->set_pan(static_cast<float>(pan * 100.0));
		sound->set_position(frame.pos);
	}
}

GENRESULT Thorn_Sound::set_attenuation(SINGLE attenuation)
{
	apply_attenuation(attenuation);
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::get_attenuation(SINGLE& attenuation)
{
	attenuation = this->attenuation;
	return GR_OK;
}

GENRESULT Thorn_Sound::set_pan(SINGLE pan)
{
	this->pan = pan;
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::get_pan(SINGLE& pan)
{
	pan = this->pan;
	return GR_OK;
}

GENRESULT Thorn_Sound::set_properties(const ThornAudioProperties& props, U32 property_mask)
{
	if (property_mask & (1 << K_AUDIO_ATTENUATION))
	{
		apply_attenuation(props.attenuation);
	}
	if (property_mask & (1 << K_AUDIO_PAN))
	{
		pan = props.pan;
	}
	if (property_mask & (1 << K_AUDIO_DMIN))
	{
		dmin = props.dmin;
	}
	if (property_mask & (1 << K_AUDIO_DMAX))
	{
		dmax = props.dmax;
	}
	if (property_mask & (1 << K_AUDIO_AIN))
	{
		ain = props.ain;
	}
	if (property_mask & (1 << K_AUDIO_AOUT))
	{
		aout = props.aout;
	}
	if (property_mask & (1 << K_AUDIO_ATOUT))
	{
		atout = props.atout;
	}
	if (property_mask & (1 << K_AUDIO_RMIX))
	{
		rmix = props.rmix;
	}
	update_sound();
	return GR_OK;
}

GENRESULT Thorn_Sound::get_properties(ThornAudioProperties& props, U32 property_mask)
{
	if (property_mask & (1 << K_AUDIO_ATTENUATION))
	{
		props.attenuation = attenuation;
	}
	if (property_mask & (1 << K_AUDIO_PAN))
	{
		props.pan = pan;
	}
	if (property_mask & (1 << K_AUDIO_DMIN))
	{
		props.dmin = dmin;
	}
	if (property_mask & (1 << K_AUDIO_DMAX))
	{
		props.dmax = dmax;
	}
	if (property_mask & (1 << K_AUDIO_AIN))
	{
		props.ain = ain;
	}
	if (property_mask & (1 << K_AUDIO_AOUT))
	{
		props.aout = aout;
	}
	if (property_mask & (1 << K_AUDIO_ATOUT))
	{
		props.atout = atout;
	}
	if (property_mask & (1 << K_AUDIO_RMIX))
	{
		props.rmix = rmix;
	}
	return GR_OK;
}

Thorn_PlayerEngineSound::Thorn_PlayerEngineSound(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	attenuation = 0;
}

Thorn_PlayerEngineSound::~Thorn_PlayerEngineSound() = default;

void Thorn_PlayerEngineSound::stop()
{
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->stop_engine_sounds();
	}
}

GENRESULT Thorn_PlayerEngineSound::start_sound(const ThornSoundEvent& event, U32 time)
{
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->start_engine_sounds();
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEngineSound::stop_sound(const ThornSoundEvent& event)
{
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->stop_engine_sounds();
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEngineSound::set_attenuation(SINGLE attenuation)
{
	this->attenuation = attenuation;
	if (ShipObject* ship = ShipObject_GetPlayer())
	{
		ship->set_engine_sound_volume(attenuation);
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEngineSound::get_attenuation(SINGLE& attenuation)
{
	attenuation = this->attenuation;
	return GR_OK;
}

GENRESULT Thorn_PlayerEngineSound::set_properties(const ThornAudioProperties& props, U32 property_mask)
{
	if (property_mask & (1 << K_AUDIO_ATTENUATION))
	{
		set_attenuation(props.attenuation);
	}
	return GR_OK;
}

GENRESULT Thorn_PlayerEngineSound::get_properties(ThornAudioProperties& props, U32 property_mask)
{
	if (property_mask & (1 << K_AUDIO_ATTENUATION))
	{
		props.attenuation = attenuation;
	}
	return GR_OK;
}

Thorn_SoundReference::Thorn_SoundReference(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	reference = scriptSequences.find(K_ENTITY_SOUND, entity.m_label);
	if (reference == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: invalid sound reference to name %s", __FILE__, __LINE__, entity.m_label);
	}
}

Thorn_SoundReference::~Thorn_SoundReference() = default;

// A reference does not start its sound entity's sound.
GENRESULT Thorn_SoundReference::start_sound(const ThornSoundEvent& event, U32 time)
{
	return GR_OK;
}

GENRESULT Thorn_SoundReference::set_attenuation(SINGLE attenuation)
{
	if (reference != nullptr)
	{
		return reference->set_attenuation(attenuation);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_SoundReference::get_attenuation(SINGLE& attenuation)
{
	if (reference != nullptr)
	{
		return reference->get_attenuation(attenuation);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_SoundReference::set_pan(SINGLE pan)
{
	if (reference != nullptr)
	{
		return reference->set_pan(pan);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_SoundReference::get_pan(SINGLE& pan)
{
	if (reference != nullptr)
	{
		return reference->get_pan(pan);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_SoundReference::set_properties(const ThornAudioProperties& props, U32 property_mask)
{
	if (reference != nullptr)
	{
		return reference->set_properties(props, property_mask);
	}
	return GR_GENERIC;
}

GENRESULT Thorn_SoundReference::get_properties(ThornAudioProperties& props, U32 property_mask)
{
	if (reference != nullptr)
	{
		return reference->get_properties(props, property_mask);
	}
	return GR_GENERIC;
}
