#pragma once

#ifndef SOUND_SOUNDMAN_H
#define SOUND_SOUNDMAN_H

#include <Windows.h>
#include <mmreg.h>
#include <list>
#include <map>
#include <memory>
#include <vector>
#include <DACOM.h>
#include <TSmartPointer.h>
#include <3dMath.h>
#include <Sound/ISoundManager.h>
#include "ISoundCommon.h"

/*
 * SoundMan.h
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * The SoundManager component of Sound.dll: the engine's 3D positional sound
 * effects (ISoundManager, ISoundManagerStatus, ISoundArchetype of
 * <Sound/ISoundManager.h>) on the shared SoundCommon engine (XAudio2 +
 * X3DAudio). It behaves as soundmanager.dll (Code\SoundManager) does; only the
 * backend differs:
 *
 *   - DirectSound device / primary buffer / 3D listener -> the SoundCommon engine
 *     and a SOUND_LISTENER.
 *   - Per-sound DirectSound secondary buffers -> SoundCommon voices that read
 *     sample data straight from the owning archetype.
 *   - DirectSound3D positioning -> ISoundCommon::Apply3D, which follows
 *     DirectSound3D's distance model and cones.
 *   - EAX environmental reverb -> ISoundCommon reverb (the engine acts as a
 *     device with EAX when the application asks for it).
 *   - The DirectSound position-notification looping thread -> native engine
 *     buffer loop regions (no helper thread required).
 *   - There are no hardware buffers: every sound mixes in software.
 *
 * Every archetype keeps the DirectSound buffer flags (DSBCAPS_*) its buffer
 * would have had: they decide how its instances are played (3D, pan,
 * frequency control) and ISoundManagerStatus reports them.
 *
 * No XAudio2 headers are referenced here; all of that lives inside SoundCommon.
 */

/*
 * Reference-counted holder for a SoundCommon voice. Voice handles are not COM
 * objects, so a SoundInstance (which is copied around inside std::list) shares
 * its voice through this holder; the voice is destroyed when the last referencing
 * instance goes away.
 */
struct VoiceHolder
{
	ISoundCommon* common;
	HSOUNDVOICE voice;

	VoiceHolder(ISoundCommon* c, HSOUNDVOICE v) : common(c), voice(v) {}
	~VoiceHolder() { if (common && voice) common->DestroyVoice(voice); }

	VoiceHolder(const VoiceHolder&) = delete;
	VoiceHolder& operator=(const VoiceHolder&) = delete;
};

/*
 * A loaded sound: its samples (a private copy, which the voices of its
 * instances read), their format, the loop region and the DirectSound buffer
 * flags. Made as DAComponent<SoundArchetype>.
 */
struct SoundArchetype : public ISoundArchetype
{
	BEGIN_DACOM_MAP_INBOUND(SoundArchetype)
	DACOM_INTERFACE_ENTRY2(IID_ISoundArchetype, ISoundArchetype)
	END_DACOM_MAP()

	SoundArchetype();

	// Loads a wave file. GR_OK or GR_GENERIC.
	GENRESULT init_from_file(IFileSystem* file, DWORD bufferFlags, bool forceFreqControlToSoftware, U32 options);

	/*
	 * Takes a copy of the samples. 'bufferFlags' are the DSBCAPS_* flags every
	 * archetype starts with (3D or pan control by the ini file's
	 * 3D_SW_Algorithm). GR_OK, or GR_GENERIC for a format DirectSound would
	 * not have taken.
	 */
	GENRESULT init(const SoundFormat* format, U32 length, U32 loop_start, U32 loop_end, const void* samples, DWORD bufferFlags, bool forceFreqControlToSoftware, U32 options);

	// The loop region the instances loop between, in samples: the archetype's
	// loop points with SM_ARCHETYPE_LOOP_REGION, otherwise the whole sound.
	void get_loop_region(U32& start, U32& end) const;

	// *** ISoundArchetype methods ***

	DEFMETHOD_(void, get_sound_format)(SoundFormat* format) override;
	DEFMETHOD_(U32, get_samples)(void* samples) override;
	DEFMETHOD_(U32, get_sample_count)() override;
	DEFMETHOD_(SINGLE, get_base_attenuation)() override;
	DEFMETHOD_(U32, get_num_channels)() override;
	DEFMETHOD_(U32, get_duration)() override;
	DEFMETHOD_(void, set_samples)(void* samples, U32 length) override;
	DEFMETHOD(set_base_attenuation)(SINGLE attenuation) override;
	DEFMETHOD_(bool, is_loopable)() override;
	DEFMETHOD_(void, get_loop_params)(U32* loop_start, U32* loop_end) override;

	SoundFormat				m_format;
	U32						m_loopStart;			// loop points, samples
	U32						m_loopEnd;
	U32						m_numSamples;
	SINGLE					m_baseAttenuation;		// dB, -100 .. 0
	U32						m_msDuration;
	U32						m_bufferFlags;			// SM_ARCHETYPE_OPTIONS
	DWORD					m_dsFlags;				// the DSBCAPS_* flags of its DirectSound buffer
	WAVEFORMATEX			m_waveFormat;
	std::vector<BYTE>		m_samples;
};

typedef DAComponent<SoundArchetype> SOUND_ARCH;

/*
 * One sound that plays: the sound, the archetype its voice plays (both
 * referenced), the voice and what update() caches of the sound. Copies share
 * the voice. The 3D settings persist from one update() to the next, as a
 * DirectSound3D buffer's do, where the sound does not answer for them.
 */
struct SoundInstance
{
	SoundInstance();
	SoundInstance(const SoundInstance& that);
	~SoundInstance();
	SoundInstance& operator=(const SoundInstance& that);

	// Releases the voice (stopping the sound), the archetype and the sound source.
	void free();

	// The voice (may be null).
	HSOUNDVOICE voice() const { return m_voice ? m_voice->voice : nullptr; }

	ISoundSource*					soundSource;
	SOUND_ARCH*						m_archetype;
	std::shared_ptr<VoiceHolder>	m_voice;
	U32								m_submitted_index;		// position of the sound in the active list (its priority)
	U32								m_internal_flags;		// SMI_* (ISoundManager.h); no hardware buffers, so never 0x01 / 0x08
	DWORD							m_DSOUND_buffer_flags;	// DSBCAPS_* of its archetype
	SINGLE							m_cachedDistanceSquared;
	SINGLE							m_cachedMax;
	SINGLE							m_cachedMaxSquared;
	SINGLE							m_cachedMin;
	SINGLE							m_cachedMinSquared;
	Vector							m_cachedPositionV;		// the sound's position (the listener's if it has none)
	Vector							m_cachedSoundPanV;		// position - listener position
	bool							m_is3D;					// is_3D() when the parameters were last applied
	U32								m_startTime;			// the start time last seen

	// The voice's settings.
	SINGLE							m_frequencyRatio;		// pitch shift
	S32								m_volume;				// centibels
	S32								m_pan;					// centibels, a pan buffer's
	bool							m_headRelative;			// 3D processing relative to the listener
	U32								m_coneInsideAngle;		// degrees
	U32								m_coneOutsideAngle;
	Vector							m_coneOrientation;
	S32								m_coneOutsideVolume;	// centibels
	Vector							m_velocity;
	SINGLE							m_reverbMix;			// EAX reverb mix; negative: by distance
};

typedef std::list<SoundInstance> SoundInstanceList;
typedef std::list<ISoundSource*> ActiveSoundList;

/*
 * The master reverb: set_master_reverb's values, and the engine's as the sound
 * manager found them (restored at shutdown).
 */
struct REVERBINFO
{
	U32 baseEnv;
	SINGLE vol;
	SINGLE decay;
	SINGLE damping;
};

typedef std::map<SOUND_ARCH_INDEX, SOUND_ARCH*> SoundArchetypeMap;

/*
 * The sound manager. Made as DAComponentAggregate<SoundManager>; its
 * IAggregateComponent is not in the interface map (as in soundmanager.dll):
 * startup() calls Initialize itself when it has not run.
 */
struct SoundManager : public ISoundManager, public ISoundManagerStatus, public IAggregateComponent
{
	BEGIN_DACOM_MAP_INBOUND(SoundManager)
	DACOM_INTERFACE_ENTRY2(IID_ISoundManager, ISoundManager)
	DACOM_INTERFACE_ENTRY2(IID_ISoundManagerStatus, ISoundManagerStatus)
	END_DACOM_MAP()

	SoundManager();
	~SoundManager();

	// Zero-filled, as the members the constructor does not set expect.
	DA_HEAP_DEFINE_NEW_OPERATOR(SoundManager)

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* desc);

	// *** IAggregateComponent methods ***

	// Takes the profile parser of the component manager (the ini files).
	DEFMETHOD(Initialize)() override;

	// *** ISoundManager methods ***

	DEFMETHOD(set_sound_format)(SoundFormat* soundFormat) override;
	DEFMETHOD(get_sound_format)(SoundFormat* soundFormat) override;
	DEFMETHOD(set_master_attenuation)(const SINGLE attenuation) override;
	DEFMETHOD(set_maximum_channels)(const U32 numChannels) override;
	DEFMETHOD(set_speaker_configuration)(const U32 speakerConfiguration) override;
	DEFMETHOD_(SINGLE, get_master_attenuation)() override;
	DEFMETHOD_(U32, get_maximum_channels)() override;
	DEFMETHOD_(U32, get_speaker_configuration)() override;
	DEFMETHOD(set_master_reverb)(const U32 baseEnv, const SINGLE vol, const SINGLE decay, const SINGLE damping) override;
	DEFMETHOD_(void, get_master_reverb)(U32* baseEnv, SINGLE* vol, SINGLE* decay, SINGLE* damping) override;
	DEFMETHOD(set_ear_orientation)(const Matrix* orientation) override;
	DEFMETHOD(set_ear_orientation)(const Vector* front, const Vector* top) override;
	DEFMETHOD(set_ear_position)(const Vector* position) override;
	DEFMETHOD(set_ear_velocity)(const Vector* velocity) override;
	DEFMETHOD(set_ear_distance_factor)(const SINGLE factor) override;
	DEFMETHOD(set_ear_doppler_factor)(const SINGLE factor) override;
	DEFMETHOD(set_ear_rolloff_factor)(const SINGLE factor) override;
	DEFMETHOD_(void, get_ear_orientation)(Matrix* orientation) override;
	DEFMETHOD_(void, get_ear_orientation)(Vector* front, Vector* top) override;
	DEFMETHOD_(Vector, get_ear_position)() override;
	DEFMETHOD_(Vector, get_ear_velocity)() override;
	DEFMETHOD_(SINGLE, get_ear_distance_factor)() override;
	DEFMETHOD_(SINGLE, get_ear_doppler_factor)() override;
	DEFMETHOD_(SINGLE, get_ear_rolloff_factor)() override;
	DEFMETHOD(get_property)(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten) override;
	DEFMETHOD(set_property)(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData) override;
	DEFMETHOD(get_global_property)(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten) override;
	DEFMETHOD(set_global_property)(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData) override;
	DEFMETHOD_(SOUND_ARCH_INDEX, create_archetype_from_raw_data)(const SoundFormat& format, U32 length, U32 loop_start, U32 loop_end, void* sample_buffer, U32 options) override;
	DEFMETHOD_(SOUND_ARCH_INDEX, create_archetype_from_soundfile)(const SoundFile& sourceData, U32 options) override;
	DEFMETHOD_(SOUND_ARCH_INDEX, create_archetype)(IFileSystem* sourceFile, U32 options) override;
	DEFMETHOD(destroy_archetype)(SOUND_ARCH_INDEX archetype) override;
	DEFMETHOD(get_archetype_interface)(SOUND_ARCH_INDEX archetype, void** archInterface) override;
	DEFMETHOD(add_active_sound)(ISoundSource* sound, U32 index) override;
	DEFMETHOD(remove_active_sound)(ISoundSource* sound) override;
	DEFMETHOD(set_active_sounds)(ISoundSource* sounds[], U32 count) override;
	DEFMETHOD_(U32, get_active_sound_count)() override;
	DEFMETHOD_(U32, get_playing_sound_count)() override;
	DEFMETHOD(startup)(HWND hWnd, U32 options) override;
	DEFMETHOD(shutdown)() override;
	DEFMETHOD(get_directsound_interface)(void** directsound) override;
	U32 get_current_time_ms() override;
	GENRESULT get_device_info(SM_DEVICEINFO* info) override;
	DEFMETHOD_(void, update)(ISoundListener* IEar = nullptr) override;
	DEFMETHOD(pause_sound)(ISoundSource* sound) override;
	DEFMETHOD(resume_sound)(ISoundSource* sound) override;

	// *** ISoundManagerStatus methods ***

	DEFMETHOD(get_playing_sound_status)(int which, SoundStatus& playingStatus) override;

private:
	// The archetype (AddRef'ed); false for SM_INVALID_ARCHETYPE or an unknown
	// index.
	bool query_archetype(SOUND_ARCH_INDEX archetype, SOUND_ARCH*& arch_ptr);

	// Files a new archetype under the next index and returns the index.
	SOUND_ARCH_INDEX add_archetype(SOUND_ARCH* archetype);

	// Takes the instances of an archetype out of the play list.
	void stop_instances_of_archetype(SOUND_ARCH_INDEX archetype);

	// Stops every instance and releases every archetype.
	void destroy_all_archetypes();

	// Starts the engine and settles the options in effect.
	GENRESULT initialize_engine();

	// Reports the options in effect (notices).
	void report_audio_options();

	// Refreshes the instance's cached 3D values from its sound and the ear.
	void update_cached_values(SoundInstance& instance);

	// False for a 3D sound muted at its maximum distance that is beyond it.
	bool in_range(SoundInstance& instance);

	// True if a sound that does not loop has played to its end.
	bool finished(ISoundSource* source);

	// The sound has started and has not run out.
	bool need_to_play(ISoundSource* source);

	// Makes an instance (a voice) of the sound's archetype. GR_OK or GR_GENERIC.
	GENRESULT create_instance(ISoundSource* source, SoundInstance* instance);

	// Reads the application's listener into the stored parameters.
	void update_listener_parameters(ISoundListener* IEar);

	// Decides where the instance starts: false if it must not be (re)started,
	// otherwise 'beginSample' is the sample to start at.
	bool update_position(SoundInstance* instance, U32& beginSample);

	// (Re)starts the instance's voice at 'beginSample', looping its
	// archetype's loop region or playing once; false if it failed.
	bool play_instance(SoundInstance* instance, U32 beginSample, bool looping);

	// Volume, pan, 3D parameters, frequency and reverb mix of one instance,
	// handed to its voice.
	void apply_instance_parameters(SoundInstance* instance, const SOUND_LISTENER& listener);

	bool					profile_ready;			// Initialize has run
	char					m_deviceName[40];		// the ini file's deviceID ("{GUID}")
	GUID					m_deviceGUID;
	SINGLE					m_masterAttenuation;
	U32						m_currentTime;			// update()'s clock
	U32						m_maxChannels;
	REVERBINFO				m_reverb;
	REVERBINFO				m_originalReverb;
	U32						m_requestedOptions;		// SM_DEVICE_OPTIONS asked for
	U32						m_deviceOptions;		// SM_DEVICE_OPTIONS in effect
	U32						m_sampleRate;			// set_sound_format's format (the engine mixes at the device's)
	U32						m_channels;
	U32						m_bitsPerSample;
	S32						m_handedness;			// -1 for right handed application coordinates
	Vector					m_earFront;				// the listener in DirectSound3D's coordinates
	Vector					m_earTop;
	Vector					m_earPosition;
	Vector					m_earVelocity;
	SINGLE					m_distanceFactor;
	SINGLE					m_dopplerFactor;
	SINGLE					m_rolloffFactor;
	SINGLE					m_maxPan;				// pan of a sound at the listener's right (pan buffers)
	HWND					m_hWnd;

	// The ini file's [SoundManager] switches (read by startup).
	DWORD					m_bufferFlags;			// DSBCAPS_* every archetype starts with (3D_SW_Algorithm)
	bool					m_forceFreqControl;		// FORCE_FREQ_CONTROL_TO_SW: frequency controlled archetypes are software buffers
	bool					m_neverSetStartPos;		// NEVER_SET_START_POS: late sounds start at their beginning
	bool					m_displayExtraDebugInfo;// DISPLAY_EXTRA_DEBUG_INFO

	SoundArchetypeMap		m_archetypes;
	ActiveSoundList			m_activeSounds;			// the application's list (AddRef'ed)
	SoundInstanceList		m_playList;				// the sounds that play
	S32						m_nextArchetype;
	ISoundCommon*			m_common;				// the shared audio engine, from startup to shutdown
	COMPTR<IProfileParser>	m_lpProfile;
};

/*
 * Component registration hooks, invoked from the DLL's entry point
 * (DllMain.cpp). SOUND_DEC is the host module's export/import decoration.
 */
extern "C"
{
	SOUND_DEC void Register_SoundManager();
	SOUND_DEC void Shutdown_SoundManager();
}

#endif // SOUND_SOUNDMAN_H
