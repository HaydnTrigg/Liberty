#include <math.h>

#include <Common/CEThruster.h>
#include <Common/Common.h>
#include <Common/ThrusterEquipConsts.h>
#include <EngBase/IHardpoint.h>
#include <x86math/3dMath.h>

#include "nn/NN_Messaging.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/CliThruster.h"
#include "space/CreateEffect.h"
#include "space/Space.h"

/*
 * space/CliThruster.cpp
 *
 * The client side of a ship's thrusters: each thruster's flame (the
 * archetype's particles at its hardpoint hp_particles), lit and put out with
 * the thruster, and the ship computer's voice line when a thruster of the
 * player's living ship is destroyed; and the ship's one thruster sound
 * (CliThrusterSound), placed at the middle of the thrusters that thrust and
 * as loud as their force, heard through the exterior sound (a cone behind
 * the ship) or, in the player's own ship seen from inside, the interior
 * sound.
 */

namespace
{
	const unsigned int THRUSTER_DESTROYED = CreateID("thruster_destroyed");
}

CliThruster::CliThruster(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
	CEThruster* thruster = static_cast<CEThruster*>(this->equip);
	const Archetype::CliEQThruster* cli =
		static_cast<const Archetype::CliEQThruster*>(thruster->EquipArch()->cliObj);
	if (*cli->hpParticles.value && !cli->particles.IsEmpty())
	{
		INSTANCE_INDEX index;
		HardpointInfo info;
		if (FindHardpoint_PS(thruster->GetRootIndex(), cli->hpParticles, index, info))
		{
			basicEffectFactory.create(cli->particles, this->owner, index, Transform(info.orientation, info.point),
				&flame);
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Thruster hardpoint not found: %s\n",
				__FILE__, __LINE__, cli->hpParticles.value);
		}
	}
}

// Disconnected: the voice line (while the player's ship lives) and the flame
// taken off. Switched on / off: the flame at full strength / none. Not
// enough power: the owner's thrusters switched off by the client that
// controls it.
void CliThruster::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DISCONNECTING:
		if (owner_is_living_player())
		{
			Messaging_Say(THRUSTER_DESTROYED, false);
		}
		owner->effects.remove(flame);
		break;

	case EQUIP_ACTIVATED:
		if (flame.effect)
		{
			flame.effect->set_strength(1.0f);
		}
		break;

	case EQUIP_DEACTIVATED:
		if (flame.effect)
		{
			flame.effect->set_strength(0.0f);
		}
		break;

	case NOT_ENOUGH_POWER:
		if (owner->owner_player() == clientID)
		{
			owner->toggle_thrusters(false, clientID);
		}
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}

//----------------------------------------------------------------------------
// CliThrusterSound
//----------------------------------------------------------------------------

// The exterior sound, and the interior one for the player's own ship.
CliThrusterSound::CliThrusterSound(Ship* ship) : Sound::Source(1), ship(ship), position(0.0f, 0.0f, 0.0f),
	unknown40(0.0f), exterior(true), interiorSound(nullptr), exteriorSound(nullptr)
{
	exteriorSound = SoundArch_Find(ThrusterEquipConsts::EXTERIOR_SOUND_NAME);
	if (exteriorSound)
	{
		exteriorSound->AddRef();
	}

	if (this->ship->owner_player() == clientID)
	{
		interiorSound = SoundArch_Find(ThrusterEquipConsts::INTERIOR_SOUND_NAME);
		if (interiorSound)
		{
			interiorSound->AddRef();
		}
	}

	looping = true;
}

CliThrusterSound::~CliThrusterSound()
{
	if (exteriorSound)
	{
		exteriorSound->Release();
	}
	if (interiorSound)
	{
		interiorSound->Release();
	}
}

// At the middle of the thrusters that thrust, as loud as their force (from
// MIN_VOLUME_FORCE to MAX_VOLUME_FORCE), stopped when none thrusts; the
// interior sound while the player's ship is seen from inside, else the
// exterior one.
void CliThrusterSound::update(float dt)
{
	if (!sound())
	{
		return;
	}

	Vector sum(0.0f, 0.0f, 0.0f);
	float force = 0.0f;
	int count = 0;
	for (ClientEquip* equip : ship->equipment)
	{
		CEThruster* thruster = static_cast<CEThruster*>(equip->equip);
		if (thruster->GetType() == CEquip::THRUSTER_TYPE && thruster->IsFunctioning() && thruster->CouldThrust())
		{
			const float thrust = thruster->GetThrust();
			Vector point;
			thruster->GetConnectionPosition(&point, nullptr);
			count++;
			sum += point;
			force += thrust;
		}
	}

	if (count != 0 && force > 0.0f)
	{
		sum /= static_cast<float>(count);
		position = sum;
		if (!is_on())
		{
			play(sound(), 0);
		}

		float level;
		if (force < ThrusterEquipConsts::MIN_VOLUME_FORCE)
		{
			level = 0.0f;
		}
		else if (force > ThrusterEquipConsts::MAX_VOLUME_FORCE)
		{
			level = 1.0f;
		}
		else
		{
			level = (force - ThrusterEquipConsts::MIN_VOLUME_FORCE) /
				(ThrusterEquipConsts::MAX_VOLUME_FORCE - ThrusterEquipConsts::MIN_VOLUME_FORCE);
		}
		set_volume(static_cast<float>(log10(level * 0.8 + 0.2) * 10.0));

		set_exterior(!(ship->get_id() == playerShip && Space_IsInside()));
	}
	else if (is_on())
	{
		stop();
	}
}

bool DACOM_API CliThrusterSound::is_3D()
{
	return exterior;
}

GENRESULT DACOM_API CliThrusterSound::get_position(Vector* position)
{
	*position = this->position;
	return GR_OK;
}

GENRESULT DACOM_API CliThrusterSound::get_velocity(Vector* velocity)
{
	*velocity = ship->get_velocity();
	return GR_OK;
}

GENRESULT DACOM_API CliThrusterSound::get_cone_angles(DWORD* inner, DWORD* outer)
{
	*inner = ThrusterEquipConsts::INSIDE_CONE_ANGLE;
	*outer = ThrusterEquipConsts::OUTSIDE_CONE_ANGLE;
	return GR_OK;
}

GENRESULT DACOM_API CliThrusterSound::get_cone_orientation(Vector* orientation)
{
	*orientation = ship->get_orientation().get_k();
	return GR_OK;
}

GENRESULT DACOM_API CliThrusterSound::get_cone_outside_attenuation(SINGLE* attenuation)
{
	*attenuation = ThrusterEquipConsts::OUTSIDE_CONE_ATTENUATION;
	return GR_OK;
}
