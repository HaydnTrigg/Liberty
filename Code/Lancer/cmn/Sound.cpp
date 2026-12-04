#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <algorithm>
#include <limits>

#include <Common/CObject.h>
#include <Common/FastInvSqrt.h>
#include <Common/Heap.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <Sound/ISoundManager.h>
#include <Sound/IStreamer.h>
#include <x86math/3dMath.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/EngineCamera.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"

/*
 * cmn/Sound.cpp
 *
 * The client's sounds: the list of the sounds playing, each a Sound::Source
 * (through the sound manager, DALib::Sound) or a Sound::StreamedSource
 * (through the streamer, DALib::Streamer). Every frame Sound_Update gives
 * the sound manager the loudest of them (their attenuation from the ear, the
 * volume of their class, the view and the ducking of the dialogue) and stops
 * the finished ones. The music and the ambience are streamed sources of
 * their own that cross-fade when they are replaced.
 */

// The [CFG] values the comm reads too.
float duckingCommDownBy = -6.0f;
float duckingCommDownTime = 0.25f;
float duckingCommUpTime = 0.25f;
float spaceflightDialoguePanRange = 90.0f;
float spaceflightDialoguePanFactor = 20.0f;

namespace
{
	// The quietest level, dB.
	const float SILENCE = -96.0f;

	// The attenuation of a sound that is not heard at all (the inside / the
	// interface sounds from the wrong view).
	const float INAUDIBLE = -1e10f;

	// The most sounds handed to the sound manager, and the fewest the
	// options may ask for.
	const unsigned int MAX_ACTIVE_SOUNDS = 128;
	const int MIN_ACTIVE_SOUNDS = 8;

	// A fade parameter above this means the view's ducking value.
	const float DEFAULT_FADE = 1e8f;

	// The priority (the attenuation heard) of an inaudible source, and of a
	// source heard that has no position.
	constexpr float maxPriority = (std::numeric_limits<float>::max)();
	const float flatPriority = 100.0f;

	// The views (Sound_SetViewMode).
	const int VIEW_OUTSIDE = 1;
	const int VIEW_COCKPIT = 2;
	const int VIEW_CUT_SCENE = 3;

	// The [CFG] values of the sound configuration.
	float musicFadeTime = 3.0f;
	float crossFadeSilence = -96.0f;
	float duckingRtcDownBy = -10.0f;
	float duckingRtcDownTime = 0.25f;
	float duckingRtcUpTime = 1.0f;
	float duckingSpaceflightDownBy = -6.0f;
	float duckingSpaceflightDownTime = 0.2f;
	float duckingSpaceflightUpTime = 0.75f;
	float cockpitAttenuation = 0.0f;

	// The ducking of the dialogue: its fade's time left (-1: none), its
	// target, its level, the dialogues ducking.
	float duckTime = -1.0f;
	float duckTarget = 0.0f;
	float duckLevel = 0.0f;
	int duckCount = 0;

	int viewMode = 0;
	Sound::StreamedSource* music = nullptr;
	Sound::StreamedSource* ambience = nullptr;

	// The sources made and not destroyed.
	int sourceCount = 0;

	// The volumes of the classes (dB).
	float musicVolume;
	float ambienceVolume;
	float sfxVolume;
	float interfaceVolume;
	float voiceVolume;

	// The sounds playing.
	Sound::SourceList sounds;

	// The sounds handed to the sound manager, the loudest first.
	Sound::Source* activeSounds[MAX_ACTIVE_SOUNDS];
	U32 activeCount = 0;

	// The heaps of the sources, by their size.
	Heap sourceHeap(sizeof(Sound::Source), -1);
	Heap source3DHeap(sizeof(Sound::Source3D), -1);
	Heap streamedSourceHeap(sizeof(Sound::StreamedSource), -1);

	// A volume of 0 - 1 in dB (2^-9.6 and below: SILENCE).
	float VolumeToLevel(float volume)
	{
		float level = SILENCE;
		if (volume > 0.0012886f)
		{
			level = logf(volume) * 14.42695f;
		}

		return level;
	}

	// -96 - 0 dB.
	float ClampVolume(float volume)
	{
		return volume < -96.0 ? -96.0f : (volume > 0.0 ? 0.0f : volume);
	}

	// The attenuation of a source's class and of the view, the ducking
	// included (dB).
	float ClassAttenuation(Sound::Source* source)
	{
		float view = 0.0f;
		float level = 0.0f;
		switch (source->type)
		{
		case SOUND_SFX:
			view = source->get_view_attenuation(viewMode);
			level = duckLevel + sfxVolume;
			break;

		case SOUND_DUCKED_VOICE:
			level = voiceVolume + duckLevel;
			break;

		case SOUND_INTERFACE:
			if (viewMode == VIEW_OUTSIDE)
			{
				view = INAUDIBLE;
			}
			else
			{
				level = interfaceVolume;
			}
			break;

		case SOUND_VOICE:
			level = voiceVolume;
			break;

		case SOUND_MUSIC:
			level = musicVolume + duckLevel;
			break;

		case SOUND_AMBIENCE:
			view = source->get_view_attenuation(viewMode);
			level = ambienceVolume + duckLevel;
			break;
		}

		return level + view;
	}

	// A source playing leaves the list, with the references to its
	// archetype, of the sound manager and of the list.
	void RemoveSource(Sound::Source* source)
	{
		if (!source->is_on())
		{
			return;
		}

		if (source->managed)
		{
			source->arch->Release();
			DALib::Sound->remove_active_sound(source);
		}

		sounds.erase(*source->node);
		source->node.reset();
		source->Release();
	}

	// A source playing joins the list (with a reference).
	void AddSource(Sound::Source* source)
	{
		source->AddRef();
		source->node = sounds.insert(sounds.end(), source);
	}

	// The music or the ambience (the stream) cross-faded to another sound (an
	// empty nickname: none); the default fade time unless one is given.
	bool CrossFade(Sound::StreamedSource*& stream, int type, const ID_String& nickname, bool loop, float fade_time)
	{
		const float silence = crossFadeSilence;
		float time = musicFadeTime;
		if (fade_time >= 0.0)
		{
			time = fade_time;
		}

		if (stream)
		{
			if (!nickname.IsEmpty() && stream->arch == SoundArch_Find(nickname))
			{
				return true;
			}

			stream->fade(silence, time);
			stream->stop_when_faded = true;
			stream->Release();
			stream = nullptr;
		}

		if (nickname.IsEmpty())
		{
			return false;
		}

		SoundParams params;
		params.loop = loop;
		params.streamed = true;
		params.volume = silence;
		Sound::Source* source = nullptr;
		if (!Sound_Play(SoundArch_Find(nickname), &params, &source, false))
		{
			return false;
		}

		// Streamed: a StreamedSource.
		stream = static_cast<Sound::StreamedSource*>(source);
		stream->type = type;
		stream->fade(0.0f, time);
		return true;
	}

	// A streamed sound faded to a level in a time; above DEFAULT_FADE the
	// level / the time of the view's ducking.
	void FadeStream(Sound::StreamedSource* source, float level, float time)
	{
		if (!source)
		{
			return;
		}

		if (level > DEFAULT_FADE)
		{
			level = viewMode == VIEW_CUT_SCENE ? duckingRtcDownBy : duckingSpaceflightDownBy;
		}

		if (time > DEFAULT_FADE)
		{
			time = viewMode == VIEW_CUT_SCENE ? duckingRtcDownTime : duckingSpaceflightDownTime;
		}

		source->fade(level, time);
	}

	// The time of a source that does not loop is over: no archetype, no
	// sound manager for a managed one, its handle lost, or its length past
	// since it started.
	bool HasEnded(Sound::Source* source)
	{
		if (source->arch == nullptr || (DALib::Sound == nullptr && source->managed))
		{
			return true;
		}

		if (!source->started || !source->managed)
		{
			return false;
		}

		if (source->arch->get_handle() == -1)
		{
			return true;
		}

		const U32 now = DALib::Sound->get_current_time_ms();
		const U32 length = source->get_length();
		return source->start_time + length < now;
	}

	bool IsOpen(HSTREAM stream)
	{
		return stream != nullptr && stream != reinterpret_cast<HSTREAM>(-1);
	}
}

bool Sound_Fade(float level, float target, float dt, float* time_left, float* result)
{
	if (*time_left < 0.0f)
	{
		return false;
	}

	*time_left -= dt;
	if (*time_left <= 0.0f)
	{
		*time_left = -1.0f;
		*result = target;
		return true;
	}

	// Linear in power: 10^(dB / 10).
	const float from = expf(level * 0.23025851f);
	const float to = expf(target * 0.23025851f);
	const float power = from + (to - from) * (dt / (*time_left + dt));
	if (power <= 2.51189e-10f)
	{
		*result = SILENCE;
		return true;
	}

	*result = static_cast<float>(10.0 * log10(power));
	return true;
}

bool Sound_AddRef(const ID_String& nickname, int unused)
{
	bool loaded = false;
	if (!nickname.IsEmpty())
	{
		if (Archetype::ISound* sound = SoundArch_Find(nickname))
		{
			loaded = sound->AddRef();
		}
	}

	return loaded;
}

void Sound_Release(const ID_String& nickname)
{
	if (!nickname.IsEmpty())
	{
		if (Archetype::ISound* sound = SoundArch_Find(nickname))
		{
			sound->Release();
		}
	}
}

int Sound_ReadConfig(const char* file)
{
	int result = -1;
	INI_Reader ini;
	if (!ini.open(file, false))
	{
		return result;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("CFG"))
		{
			continue;
		}

		result = 0;
		while (ini.read_value())
		{
			if (ini.is_value("COCKPIT_ATTENUATION"))
			{
				cockpitAttenuation = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_rtc_down_by"))
			{
				duckingRtcDownBy = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_rtc_down_time"))
			{
				duckingRtcDownTime = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_rtc_up_time"))
			{
				duckingRtcUpTime = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_spaceflight_down_by"))
			{
				duckingSpaceflightDownBy = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_spaceflight_down_time"))
			{
				duckingSpaceflightDownTime = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_spaceflight_up_time"))
			{
				duckingSpaceflightUpTime = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_comm_down_by"))
			{
				duckingCommDownBy = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_comm_down_time"))
			{
				duckingCommDownTime = ini.get_value_float(0);
			}
			else if (ini.is_value("ducking_comm_up_time"))
			{
				duckingCommUpTime = ini.get_value_float(0);
			}
			else if (ini.is_value("music_fade_time"))
			{
				musicFadeTime = ini.get_value_float(0);
			}
			else if (ini.is_value("cross_fade_silence"))
			{
				crossFadeSilence = ini.get_value_float(0);
			}
			else if (ini.is_value("spaceflight_dialogue_pan_range"))
			{
				spaceflightDialoguePanRange = ini.get_value_float(0);
			}
			else if (ini.is_value("spaceflight_dialogue_pan_factor"))
			{
				spaceflightDialoguePanFactor = ini.get_value_float(0);
			}
			else if (ini.is_value("ear_doppler_factor"))
			{
				if (DALib::Sound)
				{
					DALib::Sound->set_ear_doppler_factor(ini.get_value_float(0));
				}
			}
			else if (ini.is_value("ear_rolloff_factor"))
			{
				if (DALib::Sound)
				{
					DALib::Sound->set_ear_rolloff_factor(ini.get_value_float(0));
				}
			}
		}
	}

	return result;
}

int Sound_CountPlaying(Archetype::ISound* sound)
{
	int count = 0;
	for (Sound::Source* source : sounds)
	{
		if (source->arch == sound)
		{
			count++;
		}
	}

	return count;
}

void Sound_SetViewMode(int mode)
{
	viewMode = mode;
}

void Sound_Update(ICamera* camera, float dt)
{
	activeCount = 0;
	Sound_Fade(duckLevel, duckTarget, dt, &duckTime, &duckLevel);

	// The ear follows the camera, else the sound manager's.
	static Vector ear(0.0f, 0.0f, 0.0f);
	if (camera)
	{
		ear = camera->get_position();
		if (DALib::Sound)
		{
			DALib::Sound->set_ear_orientation(&camera->get_orientation());
			DALib::Sound->set_ear_position(&ear);
			if (EngineCamera* current = static_cast<EngineCamera*>(GetCurrentCamera()))
			{
				const Vector velocity = current->get_look_pos();
				DALib::Sound->set_ear_velocity(&velocity);
			}
		}
	}
	else if (DALib::Sound)
	{
		ear = DALib::Sound->get_ear_position();
	}

	int max_sounds = MAX_ACTIVE_SOUNDS;
	if (GetConfigOption(CONFIG_AUDIO))
	{
		const int count = PerfOptions::GetMaxSubmittedSounds();
		max_sounds = count < static_cast<int>(MAX_ACTIVE_SOUNDS) ? count : MAX_ACTIVE_SOUNDS;
		if (max_sounds < MIN_ACTIVE_SOUNDS)
		{
			max_sounds = MIN_ACTIVE_SOUNDS;
		}
	}

	// The newest first. A managed sound that is heard is a candidate; one
	// that is not (or past the array) starts its time anyway.
	for (auto it = sounds.rbegin(); it != sounds.rend(); )
	{
		Sound::Source* source = *it;
		++it;
		if (!source->is_paused() && source->update(ear, dt) && source->managed)
		{
			if (source->priority != maxPriority && activeCount < MAX_ACTIVE_SOUNDS)
			{
				activeSounds[activeCount++] = source;
			}
			else if (!source->started)
			{
				source->start();
			}
		}
	}

	if (DALib::Sound)
	{
		std::sort(activeSounds, activeSounds + activeCount, [](Sound::Source* a, Sound::Source* b)
		{
			return a->get_priority() > b->get_priority();
		});

		if (activeCount > static_cast<U32>(max_sounds))
		{
			activeCount = max_sounds;
		}

		ISoundSource* active[MAX_ACTIVE_SOUNDS];
		for (U32 i = 0; i < activeCount; i++)
		{
			if (!activeSounds[i]->started)
			{
				activeSounds[i]->start();
			}

			active[i] = activeSounds[i];
		}

		DALib::Sound->set_active_sounds(active, activeCount);
		DALib::Sound->update();
	}

	for (auto it = sounds.begin(); it != sounds.end(); )
	{
		Sound::Source* source = *it;
		++it;
		if (!source->is_paused() && source->is_finished())
		{
			source->stop();
		}
	}
}

void Sound_StopAllBut(Archetype::ISound* sound)
{
	if (music)
	{
		music->stop();
		music->Release();
		music = nullptr;
	}

	if (ambience)
	{
		ambience->stop();
		ambience->Release();
		ambience = nullptr;
	}

	for (auto it = sounds.begin(); it != sounds.end(); )
	{
		Sound::Source* source = *it;
		++it;
		if (sound != source->arch)
		{
			source->stop();
		}
	}

	if (DALib::Sound)
	{
		DALib::Sound->update();
	}

	duckTarget = 0.0f;
	duckLevel = 0.0f;
	duckCount = 0;
	duckTime = -1.0f;
}

void Sound_Shutdown()
{
	Sound_StopAllBut(nullptr);
	if (sourceCount)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: sound reference count leaks detected: %d sounds", __FILE__, __LINE__, sourceCount);
	}

	sourceHeap.Shrink();
	source3DHeap.Shrink();
	streamedSourceHeap.Shrink();
}

void Sound_PauseAll()
{
	for (Sound::Source* source : sounds)
	{
		source->pause();
	}
}

void Sound_ResumeAll()
{
	for (Sound::Source* source : sounds)
	{
		if (source->is_paused())
		{
			source->resume();
		}
	}
}

void Sound_StopAll(Archetype::ISound* sound)
{
	for (auto it = sounds.begin(); it != sounds.end(); )
	{
		Sound::Source* source = *it;
		++it;
		if (source->arch == sound)
		{
			source->stop();
		}
	}
}

bool Sound_PlayOnce(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance)
{
	if (Sound_CountPlaying(sound))
	{
		return false;
	}

	return Sound_Play(sound, params, instance, false);
}

void Sound_PlayOrRestart(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance)
{
	for (Sound::Source* source : sounds)
	{
		if (source->arch == sound)
		{
			source->set_offset(0);
			return;
		}
	}

	Sound_Play(sound, params, instance, false);
}

bool Sound_Play(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance, bool preload)
{
	if (!sound)
	{
		return false;
	}

	Sound::Source* source;
	if (!sound->is_streamed() && !(params && params->streamed))
	{
		if (params && params->is_3d)
		{
			source = new Sound::Source3D;
		}
		else
		{
			source = new Sound::Source(1);
		}
	}
	else
	{
		source = new Sound::StreamedSource;
	}

	if (params)
	{
		source->inside = params->inside;
		source->looping = params->loop;
		source->volume = params->volume;
		source->set_position(params->position);
	}

	source->pitch = sound->get_pitch();

	const int offset = params ? params->offset : 0;
	bool played;
	if (!preload)
	{
		played = source->play(sound, offset);
	}
	else
	{
		played = source->preload(sound);
	}

	if (played && instance)
	{
		source->AddRef();
		*instance = source;
	}

	source->Release();
	return played;
}

bool Sound_PlayMusic(const ID_String& nickname, bool loop, float fade_time)
{
	return CrossFade(music, SOUND_MUSIC, nickname, loop, fade_time);
}

bool Sound_PlayAmbience(const ID_String& nickname, bool loop, float fade_time)
{
	return CrossFade(ambience, SOUND_AMBIENCE, nickname, loop, fade_time);
}

bool Sound_GetMusic(Sound::Source** instance)
{
	if (!music)
	{
		return false;
	}

	*instance = music;
	music->AddRef();
	return true;
}

bool Sound_GetAmbient(Sound::Source** instance)
{
	if (!ambience)
	{
		return false;
	}

	*instance = ambience;
	ambience->AddRef();
	return true;
}

void Sound_GetDefaults(float* level, float* fade_time, float* music_fade_time)
{
	const bool cutScene = viewMode == VIEW_CUT_SCENE;
	if (level)
	{
		*level = cutScene ? duckingRtcDownBy : duckingSpaceflightDownBy;
	}

	if (fade_time)
	{
		*fade_time = cutScene ? duckingRtcDownTime : duckingSpaceflightDownTime;
	}

	if (music_fade_time)
	{
		*music_fade_time = musicFadeTime;
	}
}

void Sound_FadeMusic(int unused, float level, float time)
{
	FadeStream(music, level, time);
}

void Sound_FadeAmbience(int unused, float level, float time)
{
	FadeStream(ambience, level, time);
}

void Sound_DuckBegin()
{
	if (duckCount == 0)
	{
		duckTime = duckingSpaceflightDownTime;
		duckTarget = duckingSpaceflightDownBy;
	}

	duckCount++;
}

void Sound_DuckEnd()
{
	if (--duckCount == 0)
	{
		duckTarget = 0.0f;
		duckTime = duckingSpaceflightUpTime;
	}
}

void Sound_SetMusicVolume(float volume)
{
	musicVolume = VolumeToLevel(volume);
}

void Sound_SetAmbientVolume(float volume)
{
	ambienceVolume = VolumeToLevel(volume);
}

void Sound_SetSfxVolume(float volume)
{
	sfxVolume = VolumeToLevel(volume);
}

void Sound_SetInterfaceVolume(float volume)
{
	interfaceVolume = VolumeToLevel(volume);
}

void Sound_SetVoiceVolume(float volume)
{
	voiceVolume = VolumeToLevel(volume);
}

//-----------------------------------------------------------------------------
// Sound::Source
//-----------------------------------------------------------------------------

void* Sound::Source::operator new(size_t size)
{
	switch (size)
	{
	case sizeof(Sound::Source):
		return sourceHeap.Malloc();

	case sizeof(Sound::StreamedSource):
		return streamedSourceHeap.Malloc();

	case sizeof(Sound::Source3D):
		return source3DHeap.Malloc();
	}

	return malloc(size);
}

void Sound::Source::operator delete(void* p, size_t size)
{
	switch (size)
	{
	case sizeof(Sound::Source):
		sourceHeap.Free(p);
		return;

	case sizeof(Sound::StreamedSource):
		streamedSourceHeap.Free(p);
		return;

	case sizeof(Sound::Source3D):
		source3DHeap.Free(p);
		return;
	}

	free(p);
}

Sound::Source::Source(int managed) : type(0), paused(0), looping(false), inside(false), managed(managed != 0), started(false), timed(false),
	pitch(0.0f), start_time(0), arch(nullptr), volume(0.0f), pan(0.0f), refs(1), priority(maxPriority)
{
	sourceCount++;
}

Sound::Source::~Source()
{
	RemoveSource(this);
	sourceCount--;
}

U32 Sound::Source::AddRef()
{
	return ++refs;
}

U32 Sound::Source::Release()
{
	const U32 count = --refs;
	if (count == 0)
	{
		delete this;
	}

	return count;
}

void Sound::Source::start()
{
	if (started)
	{
		return;
	}

	// The time runs from the offset.
	if (managed && !timed)
	{
		U32 time = DALib::Sound->get_current_time_ms();
		if (start_time)
		{
			time -= start_time;
		}

		start_time = time;
		timed = true;
	}

	started = true;
}

U32 Sound::Source::get_start_time()
{
	if (!timed)
	{
		start();
	}

	return start_time;
}

bool Sound::Source::is_on()
{
	return node.has_value();
}

bool Sound::Source::is_looping()
{
	return looping;
}

SOUND_ARCH_INDEX Sound::Source::get_archetype()
{
	return arch->get_handle();
}

GENRESULT Sound::Source::get_attenuation(SINGLE* attenuation)
{
	if (!arch)
	{
		*attenuation = 0.0f;
		return GR_NOT_IMPLEMENTED;
	}

	float total = ClassAttenuation(this) + (arch->get_attenuation() + volume);
	if (total > 0.0f)
	{
		total = 0.0f;
	}
	else if (total < SILENCE)
	{
		total = SILENCE;
	}

	*attenuation = total;
	return GR_OK;
}

GENRESULT Sound::Source::get_frequency(SINGLE* frequency)
{
	if (arch && arch->is_pitch_bendable() && pitch != 0.0f)
	{
		*frequency = pitch;
		return GR_OK;
	}

	*frequency = 0.0f;
	return GR_NOT_IMPLEMENTED;
}

GENRESULT Sound::Source::get_pan(S32* pan)
{
	*pan = static_cast<S32>(this->pan);
	return GR_OK;
}

GENRESULT Sound::Source::get_min_distance(SINGLE* distance)
{
	if (!arch)
	{
		return GR_NOT_IMPLEMENTED;
	}

	*distance = arch->get_min_distance();
	return GR_OK;
}

// The archetype's, scaled by the option.
GENRESULT Sound::Source::get_max_distance(SINGLE* distance)
{
	if (!arch)
	{
		return GR_NOT_IMPLEMENTED;
	}

	const float scale = PerfOptions::GetEnumOption(PerfOptions::SOUND_MAX_DIST_SCALE);
	*distance = arch->get_max_distance() * scale;
	return GR_OK;
}

bool Sound::Source::play(Archetype::ISound* sound, int offset)
{
	if (sound == nullptr)
	{
		return false;
	}

	// The same sound playing is moved to the offset.
	if (is_on())
	{
		if (sound->nickname.id == arch->nickname.id)
		{
			set_offset(offset);
			return true;
		}

		stop();
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: attempted to re-play active sound (%s)", __FILE__, __LINE__, sound->get_file());
	}

	arch = sound->get_lod_sound();
	if (arch == nullptr)
	{
		return false;
	}

	type = arch->get_type();
	start_time = offset;
	started = false;
	timed = false;
	if (!managed)
	{
		AddSource(this);
		return true;
	}

	if (DALib::Sound == nullptr || !arch->AddRef())
	{
		return false;
	}

	AddSource(this);
	return true;
}

void Sound::Source::stop()
{
	RemoveSource(this);
}

void Sound::Source::set_offset(int offset)
{
	if (timed)
	{
		start_time = DALib::Sound->get_current_time_ms() - offset;
	}
	else
	{
		start_time = offset;
	}
}

void Sound::Source::pause()
{
	if (DALib::Sound)
	{
		paused = DALib::Sound->get_current_time_ms();
		DALib::Sound->pause_sound(this);
	}
}

void Sound::Source::resume()
{
	if (DALib::Sound)
	{
		if (timed)
		{
			start_time += DALib::Sound->get_current_time_ms() - paused;
		}

		DALib::Sound->resume_sound(this);
		paused = 0;
	}
}

// A sound that does not loop is finished after its length.
bool Sound::Source::is_finished()
{
	if (looping)
	{
		return false;
	}

	return HasEnded(this);
}

// The length of the sound (ms) at its pitch.
int Sound::Source::get_length()
{
	U32 length = 0;
	if (!arch)
	{
		return length;
	}

	const int handle = arch->get_handle();
	if (handle == -1)
	{
		return length;
	}

	COMPTR<ISoundArchetype> archetype;
	DALib::Sound->get_archetype_interface(handle, archetype);
	if (archetype)
	{
		length = archetype->get_duration();
		float frequency;
		if (get_frequency(&frequency) == GR_OK)
		{
			// The pitch (-100 - 100) is the power of two of a hundredth.
			if (frequency < -100.0f)
			{
				frequency = -100.0f;
			}
			else if (frequency > 100.0f)
			{
				frequency = 100.0f;
			}

			const double scale = pow(2.0, frequency * 0.01f);
			length = static_cast<U32>(length / scale);
		}
	}

	return length;
}

// The attenuation heard at the ear (inaudible: maxPriority).
void Sound::Source::update_priority(const Vector& ear)
{
	float total;
	if (Source::get_attenuation(&total) == GR_OK && total <= SILENCE)
	{
		priority = maxPriority;
		return;
	}

	if (!is_3D())
	{
		priority = volume <= SILENCE ? maxPriority : flatPriority;
		return;
	}

	Vector position;
	get_position(&position);
	const float distance2 = (ear - position).magnitude_squared();

	float max_distance;
	if (get_max_distance(&max_distance) == GR_OK && max_distance * max_distance < distance2)
	{
		priority = maxPriority;
		return;
	}

	float min_distance;
	const float distance = get_min_distance(&min_distance) != GR_OK ? 1.0f : min_distance;
	priority = static_cast<float>(10.0 * log10(distance * fast_inv_sqrt(distance2)));
}

void Sound::Source::set_volume(float volume)
{
	if (volume < -96.0)
	{
		this->volume = SILENCE;
	}
	else if (volume > 0.0)
	{
		this->volume = 0.0f;
	}
	else
	{
		this->volume = volume;
	}
}

void Sound::Source::set_pan(float pan)
{
	if (pan < -10000.0f)
	{
		this->pan = -10000.0f;
	}
	else if (pan > 10000.0f)
	{
		this->pan = 10000.0f;
	}
	else
	{
		this->pan = pan;
	}
}

void Sound::Source::set_pitch(float pitch)
{
	if (pitch > 100.0f)
	{
		this->pitch = 100.0f;
	}
	else if (pitch < -100.0f)
	{
		this->pitch = -100.0f;
	}
	else
	{
		this->pitch = pitch;
	}
}

bool Sound::Source::update(const Vector& ear, float dt)
{
	update_priority(ear);
	return !is_finished();
}

float Sound::Source::get_view_attenuation(int view)
{
	if (view == VIEW_COCKPIT)
	{
		if (!inside)
		{
			return cockpitAttenuation;
		}
	}
	else if (view == VIEW_OUTSIDE)
	{
		if (inside)
		{
			return INAUDIBLE;
		}
	}

	return 0.0f;
}

//-----------------------------------------------------------------------------
// Sound::Source3D
//-----------------------------------------------------------------------------

// Attached: in the instance's frame.
void Sound::Source3D::set_position(const Vector& position)
{
	if (instance != INVALID_INSTANCE_INDEX)
	{
		this->position = DALib::Engine->get_transform(instance).inverse_rotate_translate(position);
	}
	else
	{
		this->position = position;
	}
}

GENRESULT Sound::Source3D::get_position(Vector* position)
{
	if (instance != INVALID_INSTANCE_INDEX)
	{
		*position = DALib::Engine->get_transform(instance).rotate_translate(this->position);
	}
	else
	{
		*position = this->position;
	}

	return GR_OK;
}

void Sound::Source3D::set_velocity(const Vector& velocity)
{
	this->velocity = velocity;
}

// Attached: the object's.
GENRESULT Sound::Source3D::get_velocity(Vector* velocity)
{
	if (instance != INVALID_INSTANCE_INDEX)
	{
		const CObject* object = reinterpret_cast<const CObject*>(DALib::Engine->get_user_data(instance));
		if (object)
		{
			*velocity = object->get_velocity();
		}
		else
		{
			velocity->zero();
		}
	}
	else
	{
		*velocity = this->velocity;
	}

	return GR_OK;
}

void Sound::Source3D::attach(INSTANCE_INDEX instance, const Transform& offset)
{
	this->instance = instance;
	position = offset.translation;
}

void Sound::Source3D::set_cone_angles(float inner, float outer)
{
	cone_inner = inner;
	cone_outer = outer;
}

GENRESULT Sound::Source3D::get_cone_angles(DWORD* inside, DWORD* outside)
{
	if (!has_cone())
	{
		return GR_NOT_IMPLEMENTED;
	}

	*inside = static_cast<DWORD>(cone_inner);
	*outside = static_cast<DWORD>(cone_outer);
	return GR_OK;
}

void Sound::Source3D::set_cone_outside_volume(float volume)
{
	cone_outside_volume = volume;
}

GENRESULT Sound::Source3D::get_cone_outside_attenuation(SINGLE* attenuation)
{
	if (!has_cone())
	{
		return GR_NOT_IMPLEMENTED;
	}

	*attenuation = cone_outside_volume;
	return GR_OK;
}

GENRESULT Sound::Source3D::get_cone_orientation(Vector* orientation)
{
	if (!has_cone())
	{
		return GR_NOT_IMPLEMENTED;
	}

	if (instance != INVALID_INSTANCE_INDEX)
	{
		*orientation = DALib::Engine->get_orientation(instance) * cone_orientation;
	}
	else
	{
		*orientation = cone_orientation;
	}

	return GR_OK;
}

bool Sound::Source3D::update(const Vector& ear, float dt)
{
	if (instance != INVALID_INSTANCE_INDEX)
	{
		position = position + velocity * dt;
	}

	update_priority(ear);
	return !is_finished();
}

//-----------------------------------------------------------------------------
// Sound::StreamedSource
//-----------------------------------------------------------------------------

bool Sound::StreamedSource::play(Archetype::ISound* sound, int offset)
{
	preload(sound);
	start(sound, offset);
	return IsOpen(stream);
}

// The stream opened.
bool Sound::StreamedSource::preload(Archetype::ISound* sound)
{
	if (DALib::Streamer)
	{
		stream = DALib::Streamer->Open(sound->get_file(), DALib::Data, is_looping() ? STRMFL_LOOPING : 0);
		if (!IsOpen(stream))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to start streamer sound %s", __FILE__, __LINE__, sound->get_file());
			return false;
		}
	}

	return true;
}

void Sound::StreamedSource::stop()
{
	if (stream)
	{
		DALib::Streamer->Stop(stream);
		DALib::Streamer->CloseHandle(stream);
		stream = nullptr;
	}

	target = 0.0f;
	fade_time = -1.0f;
	Source::stop();
}

// The music keeps playing while the game is paused.
void Sound::StreamedSource::pause()
{
	if (this != music && DALib::Streamer && IsOpen(stream))
	{
		paused = 1;
		DALib::Streamer->Stop(stream);
	}
}

void Sound::StreamedSource::resume()
{
	if (this != music && DALib::Streamer && IsOpen(stream))
	{
		DALib::Streamer->Restart(stream);
		paused = 0;
	}
}

bool Sound::StreamedSource::is_finished()
{
	if (IsOpen(stream) && !is_faded_out())
	{
		const IStreamer::STATUS status = DALib::Streamer->GetStatus(stream);
		if (status != IStreamer::COMPLETED && status != IStreamer::INVALID)
		{
			return Source::is_finished();
		}
	}

	return true;
}

// No fade.
void Sound::StreamedSource::set_volume(float volume)
{
	this->volume = ClampVolume(volume);
	fade(this->volume, 0.0f);
	update_volume();
}

void Sound::StreamedSource::set_pan(float pan)
{
	this->pan = pan < -10000.0f ? -10000.0f : (pan > 10000.0f ? 10000.0f : pan);
	if (stream)
	{
		S32 value = 0;
		get_pan(&value);
		if (value < -10000)
		{
			value = -10000;
		}
		else if (value > 10000)
		{
			value = 10000;
		}

		DALib::Streamer->SetPan(stream, value);
	}
}

// Not once the stream started.
void Sound::StreamedSource::set_loop(bool loop)
{
	if (loop == is_looping())
	{
		return;
	}

	if (is_on() && loop)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: streamed source %s attributes changing _after_ the stream was started", __FILE__, __LINE__, arch->get_file());
	}

	looping = loop;
}

bool Sound::StreamedSource::is_faded_out()
{
	return stop_when_faded && volume <= target;
}

// The fade goes on.
bool Sound::StreamedSource::update(const Vector& ear, float dt)
{
	update_priority(ear);
	if (is_finished())
	{
		return false;
	}

	float level = volume;
	if (Sound_Fade(level, target, dt, &fade_time, &level))
	{
		volume = ClampVolume(level);
	}

	update_volume();
	return true;
}

bool Sound::StreamedSource::start(Archetype::ISound* sound, int offset)
{
	if (DALib::Streamer && IsOpen(stream) && Source::play(sound, offset))
	{
		update_volume();
		DALib::Streamer->Restart(stream);
		if (DALib::Streamer->GetStatus(stream) == IStreamer::INVALID)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Bad streamer status upon starting sound %s", __FILE__, __LINE__, sound->get_file());
		}
	}

	return IsOpen(stream);
}

// The stream's volume, hundredths of dB.
void Sound::StreamedSource::update_volume()
{
	if (!stream || !arch)
	{
		return;
	}

	const float total = (ClassAttenuation(this) + arch->get_attenuation() + volume) * 100.0f;
	S32 value;
	if (total < -9600.0f)
	{
		value = -9999;
	}
	else if (total > 0.0f)
	{
		value = 0;
	}
	else
	{
		value = static_cast<S32>(total);
	}

	DALib::Streamer->SetVolume(stream, value);
}
