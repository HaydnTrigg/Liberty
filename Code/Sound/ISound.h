#pragma once

#ifndef SOUND_ISOUND_H
#define SOUND_ISOUND_H

#include <DACOM.h>

/*
 * ISound.h
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * The sound source interface of the Digital Anvil Sound Manager
 * (soundmanager.dll). The application implements ISoundSource for every sound
 * it wants played and hands the list to the sound manager
 * (ISoundManager::set_active_sounds / add_active_sound), which asks these
 * methods on every update() to start, position, pitch, attenuate and loop the
 * sound.
 *
 * The getters return GR_OK when they supply a value; any failure code (the
 * original used GR_NOT_IMPLEMENTED) leaves the sound manager's default noted
 * on each method. Attenuations are in decibels (0.0 is full volume, -100.0
 * silence).
 *
 * The vtable is the one the shipped soundmanager.dll calls (22 slots); the
 * method order and signatures must not change.
 */

class Vector;

typedef S32 SOUND_ARCH_INDEX;
const SOUND_ARCH_INDEX SM_INVALID_ARCHETYPE = -1;

#define IID_ISoundSource DACOM_MAKE_IID("ISoundSource")

struct ISoundSource : public IDAComponent
{
	// Starts the sound: the sound manager calls it when it starts an instance
	// of the sound for the first time, and then reads get_start_time.
	virtual void DACOM_API start() = 0;

	// The start time of the sound, in sound manager milliseconds (take it from
	// ISoundManager::get_current_time_ms so that the clocks agree). A sound
	// that starts late is started at the matching offset into its samples.
	virtual U32 DACOM_API get_start_time() = 0;

	// True while the sound should play.
	virtual bool DACOM_API is_on() = 0;

	// True for a positioned sound. A 3D sound may return false for as long as
	// its 3D processing is to be skipped (then only pan and volume apply).
	virtual bool DACOM_API is_3D() = 0;

	// True if the sound loops.
	virtual bool DACOM_API is_looping() = 0;

	// The archetype the sound is an instance of. (Not DACOM_API: the shipped
	// interface declares it without the calling convention.)
	virtual SOUND_ARCH_INDEX get_archetype() = 0;

	// Attenuation in decibels. Default 0.0.
	virtual GENRESULT DACOM_API get_attenuation(SINGLE* attenuation) = 0;

	// Pitch shift in hundredths of an octave, -100.0 .. 100.0: the sample rate
	// of the archetype is multiplied by 2 ^ (frequency / 100). Only archetypes
	// made with SM_ENABLE_FREQUENCY_CONTROL are shifted. Default 0.0.
	virtual GENRESULT DACOM_API get_frequency(SINGLE* frequency) = 0;

	// Pan of a sound that is not 3D, in DirectSound units: -10000 (full left)
	// .. 10000 (full right). Only archetypes with pan control are panned.
	// Default: centred.
	virtual GENRESULT DACOM_API get_pan(S32* pan) = 0;

	// Position of the sound. Default: the listener's position.
	virtual GENRESULT DACOM_API get_position(Vector* position) = 0;

	// The sound is at full volume within the minimum distance. Default 10.0.
	virtual GENRESULT DACOM_API get_min_distance(SINGLE* distance) = 0;

	// The sound gets no quieter beyond the maximum distance; an archetype made
	// with SM_MUTE_3D_AT_MAX_DISTANCE is silent there. Default 500.0.
	virtual GENRESULT DACOM_API get_max_distance(SINGLE* distance) = 0;

	// Inner and outer cone angles in degrees (at most 360). Between the cones
	// the volume fades to the outside attenuation. Default 360 for both.
	virtual GENRESULT DACOM_API get_cone_angles(DWORD* insideAngle, DWORD* outsideAngle) = 0;

	// The direction of the sound cone. Read only when get_cone_angles answers.
	virtual GENRESULT DACOM_API get_cone_orientation(Vector* orientation) = 0;

	// Attenuation outside the outer cone, in decibels. Read only when
	// get_cone_angles answers. Default 0.0.
	virtual GENRESULT DACOM_API get_cone_outside_attenuation(SINGLE* attenuation) = 0;

	// Velocity of the sound (for the Doppler shift). Default: unchanged.
	virtual GENRESULT DACOM_API get_velocity(Vector* velocity) = 0;

	// Amount of the master reverb applied to the sound (EAX reverb mix).
	// Default: unchanged.
	virtual GENRESULT DACOM_API get_reverb_mix(SINGLE* mix) = 0;

	// 3D processing mode: 0 normal (absolute coordinates), 1 relative to the
	// listener. Default 0.
	virtual GENRESULT DACOM_API get_sound_mode(S32* mode) = 0;

	// 0: the 3D settings are deferred until the end of update(); 1: they apply
	// at once. Default 0.
	virtual GENRESULT DACOM_API get_apply_mode(S32* mode) = 0;
};

#endif // SOUND_ISOUND_H
