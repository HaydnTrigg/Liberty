#pragma once

#ifndef LANCER_SPACE_CLITHRUSTER_H
#define LANCER_SPACE_CLITHRUSTER_H

#include <Common/ThrusterEquipConsts.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "space/ClientEquip.h"
#include "space/Effect.h"

/*
 * space/CliThruster.h
 *
 * A thruster of a ship on the client (Common.dll's CEThruster): its flame at
 * the hardpoint hp_particles (the archetype's client object, a CliEQThruster:
 * particles, hp_particles). And the sound of a ship's thrusters together:
 * placed at the middle of the thrusters that thrust, its volume by their
 * force - outside the ship the exterior sound in a cone behind the ship,
 * inside the interior sound.
 */

struct Ship;

struct CliThruster : public ClientEquip
{
	// The flame at the hardpoint hp_particles.
	CliThruster(CEquip* equip, GameObject* owner);

	void notify(Event event, void* data) override;

	EffectInstance flame;			// particles (at hp_particles)
};

class CliThrusterSound : public Sound::Source
{
public:
	CliThrusterSound(Ship* ship);
	~CliThrusterSound();

	// Each frame (dt is not used).
	void update(float dt);

	// Placed in space while heard from outside.
	bool DACOM_API is_3D() override;

	GENRESULT DACOM_API get_position(Vector* position) override;

	// The ship's.
	GENRESULT DACOM_API get_velocity(Vector* velocity) override;

	// INSIDE_CONE_ANGLE, OUTSIDE_CONE_ANGLE.
	GENRESULT DACOM_API get_cone_angles(DWORD* inner, DWORD* outer) override;

	// The ship's z axis.
	GENRESULT DACOM_API get_cone_orientation(Vector* orientation) override;

	// OUTSIDE_CONE_ATTENUATION.
	GENRESULT DACOM_API get_cone_outside_attenuation(SINGLE* attenuation) override;

	// The sound for the side it is heard from (else the other one).
	Archetype::ISound* sound()
	{
		if (exterior)
		{
			return exteriorSound ? exteriorSound : interiorSound;
		}
		return interiorSound ? interiorSound : exteriorSound;
	}

	// Heard from outside or from inside: switched over (the interior sound
	// found when it is first needed) and stopped, to start again with the
	// other sound.
	void set_exterior(bool value)
	{
		if (exterior != value)
		{
			if (!exterior)
			{
				exterior = true;
			}
			else
			{
				exterior = false;
				if (!interiorSound)
				{
					interiorSound = SoundArch_Find(ThrusterEquipConsts::INTERIOR_SOUND_NAME);
					if (interiorSound)
					{
						interiorSound->AddRef();
					}
				}
			}
			stop();
		}
	}

	Ship* ship;
	Vector position;				// the middle of the thrusters that thrust
	float unknown40;
	bool exterior;					// heard from outside (the exterior sound, placed in space)
	Archetype::ISound* interiorSound;	// ThrusterEquipConsts::INTERIOR_SOUND_NAME (the player's own ship's)
	Archetype::ISound* exteriorSound;	// ThrusterEquipConsts::EXTERIOR_SOUND_NAME
};

#endif // LANCER_SPACE_CLITHRUSTER_H
