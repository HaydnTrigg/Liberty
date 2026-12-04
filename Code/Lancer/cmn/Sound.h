#pragma once

#ifndef LANCER_CMN_SOUND_H
#define LANCER_CMN_SOUND_H

#include <list>
#include <optional>

#include <Common/ID_String.h>
#include <DACOM/DACOM.h>
#include <EngBase/IEngine.h>
#include <Sound/ISoundManager.h>
#include <Sound/IStreamer.h>
#include <x86math/3dMath.h>

/*
 * cmn/Sound.h
 *
 * The client's sounds. Every playing sound is a Sound::Source in one list:
 * played through the sound manager (DALib::Sound, which asks the sources for
 * their state through ISoundSource of <Sound/ISound.h>) or streamed from its
 * file (Sound::StreamedSource, DALib::Streamer: music, ambience, the voices
 * of scripts). Every frame Sound_Update gives the sound manager the loudest of
 * them - their attenuation from the ear, the volume of their class (the
 * options' audio_*), the view and the ducking of the dialogue - and stops the
 * finished ones. The music and the ambience are streamed sources of their own
 * that cross-fade when they are replaced. The [CFG] section of the sound
 * configuration sets the ducking, fade and cockpit attenuation values.
 * Sound_Play hands out the source it made (with a reference) to the callers
 * that want to control it. The sources come from three heaps by their size
 * (Source's operator new / delete). The class names are the original ones.
 */

struct ICamera;

namespace Archetype
{
	struct ISound;
}

// A source's sound class (Sound::Source::type): the archetype's [Sound]
// type, or the neural net's voice lines (set by NN_Messaging), heard at the
// voice volume and ducked like the effects.
enum
{
	SOUND_SFX,
	SOUND_INTERFACE,
	SOUND_VOICE,
	SOUND_MUSIC,
	SOUND_AMBIENCE,
	SOUND_DUCKED_VOICE
};

namespace Sound
{
	struct Source;

	typedef std::list<Source*> SourceList;

	// A sound played through the sound manager. Made with a reference; the
	// list of playing sounds keeps one more while it plays.
	struct Source : public ISoundSource
	{
		// From the heap of the size (a plain allocation for any other size).
		static void* operator new(size_t size);
		static void operator delete(void* p, size_t size);

		// managed: played through the sound manager (not streamed).
		Source(int managed);

		// IDAComponent
		DEFMETHOD(QueryInterface)(const C8* name, void** instance) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		DEFMETHOD_(U32, AddRef)() override;
		DEFMETHOD_(U32, Release)() override;

		// ISoundSource. start begins the sound (its time runs from the
		// offset).
		void DACOM_API start() override;
		U32 DACOM_API get_start_time() override;
		bool DACOM_API is_on() override;

		bool DACOM_API is_3D() override
		{
			return false;
		}

		bool DACOM_API is_looping() override;
		SOUND_ARCH_INDEX get_archetype() override;

		// The attenuation (dB): the sound's volume, its class's, the view's,
		// the ducking.
		GENRESULT DACOM_API get_attenuation(SINGLE* attenuation) override;

		GENRESULT DACOM_API get_frequency(SINGLE* frequency) override;
		GENRESULT DACOM_API get_pan(S32* pan) override;

		GENRESULT DACOM_API get_position(Vector* position) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_min_distance(SINGLE* distance) override;
		GENRESULT DACOM_API get_max_distance(SINGLE* distance) override;

		GENRESULT DACOM_API get_cone_angles(DWORD* inside, DWORD* outside) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_cone_orientation(Vector* orientation) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_cone_outside_attenuation(SINGLE* attenuation) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_velocity(Vector* velocity) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_reverb_mix(SINGLE* mix) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_sound_mode(S32* mode) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		GENRESULT DACOM_API get_apply_mode(S32* mode) override
		{
			return GR_NOT_IMPLEMENTED;
		}

		// Plays the sound from an offset (ms); false if it cannot play.
		virtual bool play(Archetype::ISound* sound, int offset);

		// Only loads the sound (a streamed one, started later).
		virtual bool preload(Archetype::ISound* sound)
		{
			return false;
		}

		virtual void stop();

		// Restarts the sound at an offset (ms).
		virtual void set_offset(int offset);

		virtual void pause();
		virtual void resume();

		virtual bool is_paused()
		{
			return paused != 0;
		}

		virtual bool is_finished();

		// The length of the sound (ms).
		virtual int get_length();

		// The priority (the attenuation heard) from the ear.
		virtual void update_priority(const Vector& ear);

		// The volume (dB).
		virtual void set_volume(float volume);

		virtual void set_pan(float pan);

		virtual void set_loop(bool loop)
		{
			looping = loop;
		}

		virtual void set_position(const Vector& position)
		{
		}

		virtual void set_velocity(const Vector& velocity)
		{
		}

		// Attaches the sound to an instance at an offset.
		virtual void attach(INSTANCE_INDEX instance, const Transform& offset)
		{
		}

		// -100 - 100.
		virtual void set_pitch(float pitch);

		virtual INSTANCE_INDEX get_instance()
		{
			return INVALID_INSTANCE_INDEX;
		}

		virtual bool is_faded_out()
		{
			return false;
		}

		virtual ~Source();

		// The frame's update; false when the sound is finished.
		virtual bool update(const Vector& ear, float dt);

		float get_priority() const
		{
			return priority;
		}

		// The attenuation of the view: outside (1) the cockpit's sounds are
		// not heard, in the cockpit (2) the others are attenuated.
		float get_view_attenuation(int view);

		int type;						// SOUND_* (the archetype's, or SOUND_DUCKED_VOICE)
		U32 paused;						// the sound manager's time it was paused (StreamedSource: 1)
		unsigned char looping : 1;
		unsigned char inside : 1;		// heard in the cockpit only
		unsigned char managed : 1;		// played through the sound manager (not streamed)
		unsigned char started : 1;
		unsigned char timed : 1;		// start_time is the time it started
		float pitch;					// -100 - 100
		U32 start_time;					// the offset (ms); the time it started once timed
		Archetype::ISound* arch;
		float volume;					// dB, -96 - 0
		float pan;						// -10000 - 10000
		U32 refs;
		float priority;					// the attenuation heard (the largest float: inaudible)
		std::optional<SourceList::iterator> node;	// in the list of playing sounds (is_on)
	};

	// A sound with a position.
	struct Source3D : public Source
	{
		Source3D() : Source(1), position(0.0f, 0.0f, 0.0f), cone_orientation(0.0f, 0.0f, 1.0f), velocity(0.0f, 0.0f, 0.0f),
			cone_inner(0.0f), cone_outer(360.0f), cone_outside_volume(0.0f), instance(-1)
		{
		}

		bool DACOM_API is_3D() override
		{
			return true;
		}

		GENRESULT DACOM_API get_position(Vector* position) override;
		GENRESULT DACOM_API get_cone_angles(DWORD* inside, DWORD* outside) override;
		GENRESULT DACOM_API get_cone_orientation(Vector* orientation) override;
		GENRESULT DACOM_API get_cone_outside_attenuation(SINGLE* attenuation) override;
		GENRESULT DACOM_API get_velocity(Vector* velocity) override;
		void set_position(const Vector& position) override;
		void set_velocity(const Vector& velocity) override;
		void attach(INSTANCE_INDEX instance, const Transform& offset) override;

		INSTANCE_INDEX get_instance() override
		{
			return instance;
		}

		bool update(const Vector& ear, float dt) override;

		// A sound cone is set (not all around).
		bool has_cone()
		{
			return cone_inner > 0.0f || cone_outer < 360.0f;
		}

		void set_cone_angles(float inner, float outer);
		void set_cone_outside_volume(float volume);

		Vector position;				// attached: in the instance's frame
		Vector cone_orientation;		// (0, 0, 1)
		Vector velocity;
		float cone_inner;
		float cone_outer;				// (360)
		float cone_outside_volume;
		INSTANCE_INDEX instance;		// attached to (-1)
	};

	// A sound streamed from its file. It fades to a level; the music and the
	// ambience fade out when they are replaced.
	struct StreamedSource : public Source
	{
		StreamedSource() : Source(0), stream(nullptr), target(0.0f), fade_time(-1.0f), stop_when_faded(false)
		{
		}

		bool play(Archetype::ISound* sound, int offset) override;
		bool preload(Archetype::ISound* sound) override;
		void stop() override;

		// A stream cannot be restarted.
		void set_offset(int offset) override
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, "Tried to restart streaming sound");
		}

		void pause() override;
		void resume() override;
		bool is_finished() override;
		void set_volume(float volume) override;
		void set_pan(float pan) override;
		void set_loop(bool loop) override;
		bool is_faded_out() override;
		bool update(const Vector& ear, float dt) override;

		// Starts a stream loaded by preload (Sound_Play) from an offset (ms).
		bool start(Archetype::ISound* sound, int offset);

		void update_volume();

		// A fade to a level (dB) in a time (s).
		void fade(float level, float time)
		{
			target = level;
			fade_time = time;
		}

		HSTREAM stream;					// null or -1: none
		float target;					// the level it fades to (dB)
		float fade_time;				// s (-1: not fading)
		bool stop_when_faded;
	};
}

// How a sound is played.
struct SoundParams
{
	// (As shipped 'inside' was left unset.)
	SoundParams() : offset(0), loop(false), is_3d(false), streamed(false), inside(false), position(0.0f, 0.0f, 0.0f), volume(0.0f)
	{
	}

	int offset;						// ms
	unsigned char loop : 1;
	unsigned char is_3d : 1;		// a Sound::Source3D
	unsigned char streamed : 1;		// a Sound::StreamedSource whatever the archetype says
	unsigned char inside : 1;		// heard in the cockpit only
	Vector position;
	float volume;					// dB
};

// The sounds playing of an archetype.
int Sound_CountPlaying(Archetype::ISound* sound);

void Sound_StopAll(Archetype::ISound* sound);

// Plays the sound unless one of it plays already.
bool Sound_PlayOnce(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance);

// Restarts the first of the sound's playing, else plays it.
void Sound_PlayOrRestart(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance);

// Makes a source for the sound (streamed, 3D or not) and plays it, or only
// loads it ('preload': a streamed sound, started later with
// StreamedSource::start). *instance (if not null) gets the source with a
// reference.
bool Sound_Play(Archetype::ISound* sound, const SoundParams* params, Sound::Source** instance, bool preload);

// The music / the ambience (with a reference); false if none plays.
bool Sound_GetMusic(Sound::Source** instance);
bool Sound_GetAmbient(Sound::Source** instance);

// One step of a fade of a level towards a target (dB, linear in power) in
// the time left (s): the level after dt into *result; *time_left is -1 once
// the target is reached. False when no fade runs (*time_left below 0).
bool Sound_Fade(float level, float target, float dt, float* time_left, float* result);

// A reference to a sound archetype (it is loaded) by its nickname. 'unused'
// is not read.
bool Sound_AddRef(const ID_String& nickname, int unused);

void Sound_Release(const ID_String& nickname);

// The [CFG] section of the sound configuration; -1 without one.
int Sound_ReadConfig(const char* file);

// The view the sounds are heard from: 1 outside, 2 the cockpit, 3 a cut
// scene.
void Sound_SetViewMode(int mode);

// The frame's update ('camera': the ear; null: the sound manager's).
void Sound_Update(ICamera* camera, float dt);

// Stops every sound but those of an archetype, the music and the ambience
// too; ends the ducking.
void Sound_StopAllBut(Archetype::ISound* sound);

// Stops every sound (warns of the sources still referenced), frees the heaps.
void Sound_Shutdown();

// Pauses every sound / resumes the paused ones (the game's pause).
void Sound_PauseAll();
void Sound_ResumeAll();

// Cross-fades the music / the ambience to a sound (an empty nickname: none);
// fade_time below 0: music_fade_time.
bool Sound_PlayMusic(const ID_String& nickname, bool loop, float fade_time);
bool Sound_PlayAmbience(const ID_String& nickname, bool loop, float fade_time);

// The ducking of the view (a cut scene's or space's): its level, its time;
// the music's fade time. Any pointer may be null.
void Sound_GetDefaults(float* level, float* fade_time, float* music_fade_time);

// Fades the music / the ambience to a level (dB) in a time (s); above 1e8 the
// level or the time of the view's ducking. 'unused' is not read.
void Sound_FadeMusic(int unused, float level, float time);
void Sound_FadeAmbience(int unused, float level, float time);

// The dialogue ducks the other sounds (counted).
void Sound_DuckBegin();
void Sound_DuckEnd();

// The volumes of the sound classes, 0 - 1 (the options' audio_*).
void Sound_SetMusicVolume(float volume);
void Sound_SetAmbientVolume(float volume);
void Sound_SetSfxVolume(float volume);
void Sound_SetInterfaceVolume(float volume);
void Sound_SetVoiceVolume(float volume);

// The [CFG] values the comm (space/HUD_Comm) reads too.
extern float duckingCommDownBy;				// ducking_comm_down_by
extern float duckingCommDownTime;			// ducking_comm_down_time
extern float duckingCommUpTime;				// ducking_comm_up_time
extern float spaceflightDialoguePanRange;	// spaceflight_dialogue_pan_range
extern float spaceflightDialoguePanFactor;	// spaceflight_dialogue_pan_factor

#endif // LANCER_CMN_SOUND_H
