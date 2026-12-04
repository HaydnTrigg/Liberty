#pragma once

#ifndef SOUND_ISOUNDLISTENER_H
#define SOUND_ISOUNDLISTENER_H

#include <DACOM.h>

/*
 * ISoundListener.h
 *
 * COPYRIGHT (C) 1999 BY DIGITAL ANVIL, INC.
 *
 * The listener ("ear") interface of the Digital Anvil Sound Manager
 * (soundmanager.dll). An application that implements it passes it to
 * ISoundManager::update(); the sound manager then reads the listener's
 * orientation, position, velocity and 3D factors before it updates the
 * sounds. Without one, the values set through ISoundManager's set_ear_*
 * methods stay in effect.
 *
 * The getters return GR_OK when they supply a value; any failure code (the
 * original used GR_NOT_IMPLEMENTED) leaves the sound manager's current value
 * in place. The vtable is the one the shipped soundmanager.dll calls; the
 * method order and signatures must not change.
 */

class Vector;

#define IID_ISoundListener DACOM_MAKE_IID("ISoundListener")

struct ISoundListener : public IDAComponent
{
	// The listener's orientation: 'back' is the direction behind the listener
	// (minus its front), 'up' its up direction.
	virtual GENRESULT DACOM_API get_ear_orientation(Vector* back, Vector* up) = 0;

	// The listener's position.
	virtual GENRESULT DACOM_API get_ear_position(Vector* position) = 0;

	// The listener's velocity (for the Doppler shift).
	virtual GENRESULT DACOM_API get_ear_velocity(Vector* velocity) = 0;

	// The number of application units in one meter. DirectSound default 1.0.
	virtual GENRESULT DACOM_API get_ear_distance_factor(SINGLE* distance) = 0;

	// How much Doppler shift is applied, 0.0 .. 10.0 (1.0 is normal).
	virtual GENRESULT DACOM_API get_ear_doppler_factor(SINGLE* doppler) = 0;

	// How fast sounds fade with distance, 0.0 .. 10.0 (1.0 is normal).
	virtual GENRESULT DACOM_API get_ear_rolloff_factor(SINGLE* rolloff) = 0;
};

#endif // SOUND_ISOUNDLISTENER_H
