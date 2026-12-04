#pragma once

#ifndef SOUND_ISOUNDMANAGER_H
#define SOUND_ISOUNDMANAGER_H

#include <DACOM.h>
#include "ISoundListener.h"
#include "ISound.h"
#include "WavLib.h"

/*
 * ISoundManager.h
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * Public interfaces of the Digital Anvil Sound Manager (soundmanager.dll, the
 * DACOM component "SoundManager"): ISoundManager and ISoundManagerStatus on
 * the component, ISoundArchetype on the archetypes it loads.
 *
 * Usage: the application implements ISoundSource for every sound (ISound.h)
 * and, if it likes, ISoundListener for the ear (ISoundListener.h), hands the
 * list of sounds that should play to the sound manager and calls update()
 * regularly. The sound manager loads sounds as archetypes (a DirectSound
 * buffer each), plays an instance of an archetype (a duplicate of its buffer)
 * for every listed sound that should be heard, and keeps the instances
 * positioned, pitched, attenuated and looped through DirectSound3D and EAX.
 *
 * The interfaces are the ones of the shipped DLL (version 1.11 of the
 * library): vtable order, calling conventions and the interface names
 * "1.11_ISoundManager", "1.11_ISoundManagerStatus" and "1.11_ISoundArchetype".
 * Differences from the Conquest header: ISoundArchetype has get_loop_params;
 * ISoundManager has set_property before get_global_property, and
 * pause_sound / resume_sound at its end; the archetype options from 0x08 on
 * mean what the Freelancer build reads them as (see SM_ARCHETYPE_OPTIONS).
 */

class Vector;
class Matrix;

/*
 * Device options: what startup() is asked for and what get_device_info()
 * reports the device has.
 */
enum SM_DEVICE_OPTIONS
{
	SM_USE_2D_HARDWARE = 1,					// app wants / device has 2D hardware mixing
	SM_USE_3D_HARDWARE = 2,					// app wants / device has 3D hardware buffers
	SM_USE_EAX = 4,							// app wants / device supports EAX
	SM_USE_A3D = 8,							// app wants / device supports A3D (not supported)
	SM_USE_RIGHT_HANDED_SYSTEM = 16,		// the application's coordinates are right handed
	SM_CREATE_ALL_2D_IN_SOFTWARE = 32,		// no hardware buffers for sounds that are not 3D
	SM_USE_3D_SOFTWARE_USER_DEFINED = 64,	// DirectSound3D's default algorithm for software 3D buffers
	SM_USE_3D_SOFTWARE_BASIC = 128,			// software 3D: pan and volume only
	SM_USE_3D_SOFTWARE_LIGHT = 256,			// software 3D: light HRTF (decent results, less CPU)
	SM_USE_3D_SOFTWARE_FULL = 512,			// software 3D: full HRTF (best results, more CPU)
	SM_USE_3D_SOFTWARE_NONE = 1024,			// no DirectSound3D for software buffers
	SM_USE_NO_HW = 2048,					// no hardware buffers at all

	SM_DEFAULT_SETTINGS = SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE | SM_USE_EAX | SM_USE_A3D | SM_USE_RIGHT_HANDED_SYSTEM | SM_USE_3D_SOFTWARE_LIGHT
};

/*
 * Archetype options (create_archetype*'s 'options'). The Conquest header ends
 * at the sticky focus flags; the Freelancer build reads bit 0x08 as "3D" and
 * adds the bits after it, so SM_ARCHETYPE_DEFAULT asks for a 3D sound.
 */
enum SM_ARCHETYPE_OPTIONS
{
	SM_MUTE_3D_AT_MAX_DISTANCE = 1,			// a 3D sound is silent beyond its maximum distance
	SM_ENABLE_FREQUENCY_CONTROL = 2,		// the instances can be pitch shifted (ISoundSource::get_frequency)
	SM_ENABLE_STICKY_FOCUS = 4,				// (not read)
	SM_DISABLE_STICKY_FOCUS = 8,			// Conquest's name of SM_ARCHETYPE_3D
	SM_ARCHETYPE_3D = 8,					// a DirectSound3D buffer (takes precedence over SM_ARCHETYPE_PAN)
	SM_ARCHETYPE_PAN = 0x10,				// a buffer with pan control (a sound that is not 3D)
	SM_ARCHETYPE_SOFTWARE = 0x20,			// a software buffer (set by itself for frequency control, see FORCE_FREQ_CONTROL_TO_SW)
	SM_ARCHETYPE_LOOP_REGION = 0x40,		// loop between the loop points rather than over the whole sound

	SM_ARCHETYPE_DEFAULT = SM_MUTE_3D_AT_MAX_DISTANCE | SM_DISABLE_STICKY_FOCUS
};

/*
 * 3D processing modes (Conquest's; ISoundSource::get_sound_mode reports 0
 * normal or 1 listener relative).
 */
enum SM_3D_PROCESSING_MODES
{
	SM_INGNORE_3D_PROECESSING = 0,			// no 3D calculations
	SM_NORMAL_3D_PROCESSING,				// the parameters of the sound are absolute
	SM_LISTENER_RELATIVE_3D_PROCESSING,		// the parameters of the sound are relative to the listener
	SM_NUM_3D_PROCESSING_MODES
};

/*
 * Speaker configurations (set_speaker_configuration, get_speaker_configuration,
 * the ini file's speakerConfiguration).
 */
enum SM_SPEAKER_CONFIG
{
	SM_SPEAKER_MONO = 0,
	SM_SPEAKER_HEADPHONE,
	SM_SPEAKER_STEREO,
	SM_SPEAKER_STEREO_MIN,		//   5 deg arc
	SM_SPEAKER_STEREO_NARROW,	//  10 deg arc
	SM_SPEAKER_STEREO_WIDE,		//  20 deg arc
	SM_SPEAKER_STEREO_MAX,		// 180 deg arc
	SM_SPEAKER_QUAD,			// 4
	SM_SPEAKER_SURROUND,		// 2 w/surround
	SM_SPEAKER_5POINT1,			// 5.1
	SM_SPEAKER_NUM_SETTINGS
};

/*
 * What get_device_info() reports (0x28 bytes). 'size' is not written. As
 * shipped, numHWChannelsFree receives the free 3D hardware buffers and
 * numHW3DBuffersFree the free hardware mixing buffers, and both and the GUID
 * are written only after startup.
 */
struct SM_DEVICEINFO
{
	U32 size;
	U32 deviceOptionsUsed;		// SM_DEVICE_OPTIONS the device has
	U32 numHWChannels;			// the maximum number of channels
	U32 numHW3DBuffers;			// free 3D hardware buffers at startup
	U32 numHWChannelsFree;
	U32 numHW3DBuffersFree;
	GUID deviceGUID;			// the DirectSound device (the ini file's deviceID)
};

#define IID_ISoundArchetype DACOM_MAKE_IID("ISoundArchetype")

/*
 * ISoundArchetype
 *
 * A loaded sound: its samples in a DirectSound buffer, their format and the
 * loop region every instance shares.
 */
struct ISoundArchetype : public IDAComponent
{
	// The format of the samples.
	virtual void DACOM_API get_sound_format(SoundFormat* format) = 0;

	// Not supported: reports an error and returns 0.
	virtual U32 DACOM_API get_samples(void* samples) = 0;

	// The number of samples.
	virtual U32 DACOM_API get_sample_count() = 0;

	// The attenuation of every instance, in decibels.
	virtual SINGLE DACOM_API get_base_attenuation() = 0;

	// The number of channels.
	virtual U32 DACOM_API get_num_channels() = 0;

	// The length of the sound in milliseconds.
	virtual U32 DACOM_API get_duration() = 0;

	// Not supported: reports an error.
	virtual void DACOM_API set_samples(void* samples, U32 length) = 0;

	// Sets the attenuation of every instance (clamped to -100.0 .. 0.0 dB).
	virtual GENRESULT DACOM_API set_base_attenuation(SINGLE attenuation) = 0;

	// True (every archetype can loop).
	virtual bool DACOM_API is_loopable() = 0;

	// The loop region, in samples.
	virtual void DACOM_API get_loop_params(U32* loop_start, U32* loop_end) = 0;
};

#define IID_ISoundManager DACOM_MAKE_IID("ISoundManager")

/*
 * ISoundManager
 *
 * Note on overloads: the compiler groups overloaded virtual functions and
 * lays them out in reverse order of declaration, so set_ear_orientation(Matrix)
 * follows set_ear_orientation(Vector, Vector) in the vtable (and the same for
 * get_ear_orientation), as in the shipped DLL.
 */
struct ISoundManager : public IDAComponent
{
	// --- The primary buffer ---

	// The format of the primary buffer, applied at startup().
	virtual GENRESULT DACOM_API set_sound_format(SoundFormat* soundFormat) = 0;
	virtual GENRESULT DACOM_API get_sound_format(SoundFormat* soundFormat) = 0;

	// Attenuation of every instance, in decibels (-100.0 .. 0.0); added to
	// the archetype's and the sound's own.
	virtual GENRESULT DACOM_API set_master_attenuation(const SINGLE attenuation) = 0;

	// The number of sounds played at once; the rest of the listed sounds are
	// not played. Without one, startup() takes the number of hardware buffers
	// (at least 8) or the ini file's maxSoundChannels.
	virtual GENRESULT DACOM_API set_maximum_channels(const U32 numChannels) = 0;

	// An SM_SPEAKER_* value (not SM_SPEAKER_MONO); fails before startup().
	virtual GENRESULT DACOM_API set_speaker_configuration(const U32 speakerConfiguration) = 0;

	virtual SINGLE DACOM_API get_master_attenuation() = 0;
	virtual U32 DACOM_API get_maximum_channels() = 0;

	// The SM_SPEAKER_* value of DirectSound's configuration; 12 before
	// startup() or for a configuration without one.
	virtual U32 DACOM_API get_speaker_configuration() = 0;

	// --- EAX ---

	/*
	 * The reverb of every sound: 'baseEnv' an EAX environment (EAX.h, 0 .. 25),
	 * 'vol' the reverb volume (0 .. 1), 'decay' the decay time in seconds
	 * (0.1 .. 100) and 'damping' (0 .. 2). The values are kept after startup()
	 * even without EAX; GR_OK only if they reached the EAX listener.
	 */
	virtual GENRESULT DACOM_API set_master_reverb(const U32 baseEnv, const SINGLE vol, const SINGLE decay, const SINGLE damping) = 0;
	virtual void DACOM_API get_master_reverb(U32* baseEnv, SINGLE* vol, SINGLE* decay, SINGLE* damping) = 0;

	// --- The listener ---
	// Set directly or read on every update() from an ISoundListener. The
	// "front" of the orientation is the direction behind the listener (the
	// matrix form takes the matrix's k axis), "top" its up direction.

	virtual GENRESULT DACOM_API set_ear_orientation(const Matrix* orientation) = 0;
	virtual GENRESULT DACOM_API set_ear_orientation(const Vector* front, const Vector* top) = 0;
	virtual GENRESULT DACOM_API set_ear_position(const Vector* position) = 0;
	virtual GENRESULT DACOM_API set_ear_velocity(const Vector* velocity) = 0;
	virtual GENRESULT DACOM_API set_ear_distance_factor(const SINGLE factor) = 0;
	virtual GENRESULT DACOM_API set_ear_doppler_factor(const SINGLE factor) = 0;
	virtual GENRESULT DACOM_API set_ear_rolloff_factor(const SINGLE factor) = 0;
	virtual void DACOM_API get_ear_orientation(Matrix* orientation) = 0;
	virtual void DACOM_API get_ear_orientation(Vector* front, Vector* top) = 0;
	virtual Vector DACOM_API get_ear_position() = 0;
	virtual Vector DACOM_API get_ear_velocity() = 0;
	virtual SINGLE DACOM_API get_ear_distance_factor() = 0;
	virtual SINGLE DACOM_API get_ear_doppler_factor() = 0;
	virtual SINGLE DACOM_API get_ear_rolloff_factor() = 0;

	// --- Property sets (EAX and others, through IKsPropertySet) ---
	// The per sound forms act on the sound's playing instance; GR_GENERIC if
	// the sound does not play or the property is not supported.

	virtual GENRESULT DACOM_API get_property(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten) = 0;
	virtual GENRESULT DACOM_API set_property(ISoundSource* sound, REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData) = 0;
	virtual GENRESULT DACOM_API get_global_property(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData, U32* sizeOfDataWritten) = 0;
	virtual GENRESULT DACOM_API set_global_property(REFGUID propGUID, const U32 propID, void* propData, const U32 sizeOfPropData) = 0;

	// --- Archetypes ---
	// The create forms return the new archetype's index, or
	// SM_INVALID_ARCHETYPE (also before startup()). 'options' are
	// SM_ARCHETYPE_OPTIONS. The samples are copied.

	virtual SOUND_ARCH_INDEX DACOM_API create_archetype_from_raw_data(const SoundFormat& format, U32 length, U32 loop_start, U32 loop_end, void* sample_buffer, U32 options) = 0;
	virtual SOUND_ARCH_INDEX DACOM_API create_archetype_from_soundfile(const SoundFile& sourceData, U32 options) = 0;

	// Loads a wave file (WavLib.h); the loop region is the whole sound.
	virtual SOUND_ARCH_INDEX DACOM_API create_archetype(IFileSystem* sourceFile, U32 options) = 0;

	// Destroys an archetype and stops its instances. GR_GENERIC if there is
	// no such archetype.
	virtual GENRESULT DACOM_API destroy_archetype(SOUND_ARCH_INDEX archetype) = 0;

	// The archetype's ISoundArchetype (AddRef'ed), or null and GR_GENERIC.
	virtual GENRESULT DACOM_API get_archetype_interface(SOUND_ARCH_INDEX archetype, void** archInterface) = 0;

	// --- The list of sounds to play ---
	// The list is in order of priority: when there are more sounds than
	// channels, those at the end are not played, and hardware buffers go to
	// the first ones. The sound manager holds a reference to every listed
	// sound and to every playing one.

	// Inserts a sound at 'index' (at the end if 'index' is past it).
	virtual GENRESULT DACOM_API add_active_sound(ISoundSource* sound, U32 index) = 0;

	// Stops the sound at once and takes it out of the list.
	virtual GENRESULT DACOM_API remove_active_sound(ISoundSource* sound) = 0;

	// Replaces the list. The sounds that are no longer listed stop at the
	// next update(); an empty list stops every sound at once.
	virtual GENRESULT DACOM_API set_active_sounds(ISoundSource* sounds[], U32 count) = 0;

	virtual U32 DACOM_API get_active_sound_count() = 0;
	virtual U32 DACOM_API get_playing_sound_count() = 0;

	// --- Lifetime ---

	// Opens the DirectSound device (the ini file's [SoundManager] deviceID)
	// with the SM_DEVICE_OPTIONS asked for, which the ini file's
	// [AudioProperties] and [SoundManager] sections can override.
	virtual GENRESULT DACOM_API startup(HWND hWnd, U32 options) = 0;

	// Stops every sound, destroys the archetypes and closes the device.
	virtual GENRESULT DACOM_API shutdown() = 0;

	// The IDirectSound of the device (AddRef'ed), or null and GR_GENERIC.
	virtual GENRESULT DACOM_API get_directsound_interface(void** directsound) = 0;

	// The sound manager's clock, in milliseconds (thiscall, as shipped).
	virtual U32 get_current_time_ms() = 0;

	// Fills 'info' (thiscall, as shipped).
	virtual GENRESULT get_device_info(SM_DEVICEINFO* info) = 0;

	// Brings the playing sounds in line with the list: stops what is no
	// longer listed or should not play, starts what should, and updates the
	// parameters of everything that plays. With a listener, reads it first.
	virtual void DACOM_API update(ISoundListener* IEar = nullptr) = 0;

	// Stops / restarts the buffer of a playing sound (the sound stays in the
	// lists). Always GR_OK.
	virtual GENRESULT DACOM_API pause_sound(ISoundSource* sound) = 0;
	virtual GENRESULT DACOM_API resume_sound(ISoundSource* sound) = 0;
};

/*
 * The sound manager's flags of a playing sound (SoundStatus::internalFlags).
 */
const U32 SMI_BUFFER_IN_HARDWARE = 0x01;			// started in a hardware buffer
const U32 SMI_BUFFER_USING_NOTIFICATION = 0x02;		// loops between its archetype's loop points
const U32 SMI_BUFFER_IN_SOFTWARE = 0x04;			// a software buffer, or hardware failed: stays in software
const U32 SMI_BUFFER_USE_HW_BUFFER = 0x08;			// should be played in hardware
const U32 SMI_BUFFER_HAS_3D = 0x10;					// a 3D buffer (DSBCAPS_CTRL3D)
const U32 SMI_FREQUENCY_CONTROL = 0x20;				// pitch shifted (DSBCAPS_CTRLFREQUENCY is the same bit)
const U32 SMI_PLAYING = 0x40;						// started

/*
 * One playing sound, as ISoundManagerStatus reports it.
 */
struct SoundStatus
{
	const ISoundSource* soundSource;	// the sound (not AddRef'ed)
	U32 internalFlags;					// the sound manager's flags of the instance (SMI_*)
	DWORD dsoundBufferFlags;			// the DirectSound buffer flags (DSBCAPS_*) of the instance
};

#define IID_ISoundManagerStatus DACOM_MAKE_IID("ISoundManagerStatus")

/*
 * ISoundManagerStatus
 *
 * Diagnostic access to the sounds that play.
 */
struct ISoundManagerStatus : public IDAComponent
{
	// Fills 'playingStatus' for the playing sound 'which' (0 ..
	// ISoundManager::get_playing_sound_count() - 1). GR_OK, or GR_GENERIC
	// when 'which' is out of range.
	virtual GENRESULT DACOM_API get_playing_sound_status(int which, SoundStatus& playingStatus) = 0;
};

#endif // SOUND_ISOUNDMANAGER_H
