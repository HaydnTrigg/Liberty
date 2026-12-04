#include <Common/CEShield.h>
#include <Common/CMunition.h>
#include <Common/CObject.h>
#include <Common/CProjectile.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/ShieldEquipConsts.h>
#include <DALib/DALib.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "nn/NN_Messaging.h"
#include "space/ClientHandlers.h"
#include "space/CliShield.h"
#include "space/CreateEffect.h"
#include "space/Space.h"

/*
 * space/CliShield.cpp
 *
 * The client side of a ship's shield and of its shield generator: the
 * player's voice lines when the shield goes up, down, fails or comes back
 * and when the generator is destroyed, the collapse particle and sound, the
 * rebuilt sound, and the hit effects of the shield generator's archetype
 * for collisions and munitions.
 */

namespace
{
	// The player's voice lines.
	const unsigned int SHIELD_ACTIVATED = CreateID("shield_activated");
	const unsigned int SHIELD_DEACTIVATED = CreateID("shield_deactivated");
	const unsigned int NNV_SHIELD_FAILED = CreateID("nnv_shield_failed");
	const unsigned int SHIELD_RESTORED = CreateID("shield_restored");
	const unsigned int SHIELD_DESTROYED = CreateID("shield_destroyed");

	// The sound placed in space at the transform's position.
	void PlaySoundAt(Archetype::ISound* sound, const Transform& transform)
	{
		SoundParams params;
		params.position = transform.translation;
		params.is_3d = true;
		Sound_Play(sound, &params, nullptr, false);
	}
}

CliShield::CliShield(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), collapseSound(nullptr),
	rebuiltSound(nullptr)
{
	load_sounds();
}

CliShield::~CliShield()
{
	release_sounds();
}

// The shield generator's sounds (the archetypes are expected to be there:
// SoundArch_Find's result is not tested).
void CliShield::load_sounds()
{
	const Archetype::CliEQShieldGenerator* cli = cliarch();
	if (cli)
	{
		if (!cli->shieldCollapseSound.IsEmpty())
		{
			collapseSound = SoundArch_Find(cli->shieldCollapseSound);
			collapseSound->AddRef();
		}
		if (!cli->shieldRebuiltSound.IsEmpty())
		{
			rebuiltSound = SoundArch_Find(cli->shieldRebuiltSound);
			rebuiltSound->AddRef();
		}
	}
}

void CliShield::release_sounds()
{
	if (collapseSound)
	{
		collapseSound->Release();
		collapseSound = nullptr;
	}
	if (rebuiltSound)
	{
		rebuiltSound->Release();
		rebuiltSound = nullptr;
	}
}

// The shield goes up or down, fails (the collapse particle and sound) or comes
// back, its internal state is set (the rebuilt sound; passed on to the
// owner), its generator changes (the sounds again). The voice lines are the
// player's ship's.
//
// As shipped: ClientEquip hears the event without its data.
void CliShield::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_ACTIVATED:
		if (owner == Space_GetPlayer())
		{
			Messaging_Say(SHIELD_ACTIVATED, false);
		}
		break;

	case EQUIP_DEACTIVATED:
		if (owner == Space_GetPlayer() && !CShip::cast(owner)->is_launching())
		{
			Messaging_Say(SHIELD_DEACTIVATED, false);
		}
		break;

	case SHIELD_OFFLINE:
		if (!owner->is_fused())
		{
			if (owner_is_living_player())
			{
				Messaging_Say(NNV_SHIELD_FAILED, false);
			}

			const Transform& transform = DALib::Engine->get_transform(CEShield::cast(equip)->GetRootIndex());
			if (cliarch())
			{
				basicEffectFactory.create(cliarch()->shieldCollapseParticle, transform, equip->GetOwner()->get_velocity(),
					nullptr);
			}
			if (collapseSound)
			{
				PlaySoundAt(collapseSound, transform);
			}
		}
		break;

	case UPDATE_SHIELD_HEALTH:
		if (owner_is_living_player())
		{
			Messaging_Say(SHIELD_RESTORED, false);
		}
		break;

	case SET_SHIELD_INTERNAL:
		if (*static_cast<bool*>(data) && rebuiltSound)
		{
			PlaySoundAt(rebuiltSound, DALib::Engine->get_transform(CEShield::cast(equip)->GetRootIndex()));
		}
		static_cast<EquippedObj*>(owner)->notify(event, data);
		break;

	case REMOVE_SHIELD_GENERATOR:
		release_sounds();
		load_sounds();
		break;

	default:
		break;
	}

	ClientEquip::notify(event, nullptr);
}

// A collision: the generator's hit effect for the damage (the speed between
// the two and the other's mass), its strength the shield's health.
void CliShield::hit(const CollisionInfo& info, GameObject* other, unsigned short subObj)
{
	if (cliarch())
	{
		const float speed = (other->get_velocity() - owner->get_velocity()).magnitude();
		const float damage = other->get_mass() * COLLISION_DAMAGE_FACTOR * speed;
		EffectArch* effect = cliarch()->GetHitEffect(damage);

		EffectInstance instance;
		owner->add_hit_effect(other->get_id(), effect, info.position, info.normal, &instance);
		if (instance.effect)
		{
			instance.effect->set_strength(equip->GetRelativeHealth());
		}
	}
}

// Hit by a munition: the generator's hit effect for its damage (as the
// server counts it: the hull damage by the shields' factor and the energy
// damage), for the munition's owner; then the munition's own impact effect
// turned by its velocity.
void CliShield::hit_by_munition(const CollisionInfo& info, GameObject* munition)
{
	if (cliarch())
	{
		const Archetype::Munition* arch =
			static_cast<const Archetype::Munition*>(CProjectile::cast(munition->cobj)->projarch());
		const float damage = arch->hullDamage * ShieldEquipConsts::HULL_DAMAGE_FACTOR + arch->energyDamage;
		EffectArch* effect = cliarch()->GetHitEffect(damage);

		EffectInstance instance;
		owner->add_hit_effect(CMunition::cast(munition)->get_owner(), effect, info.position, info.normal, &instance);
		if (instance.effect)
		{
			instance.effect->set_strength(equip->GetRelativeHealth());
		}

		const Archetype::CliMunition* cli = static_cast<const Archetype::CliMunition*>(arch->cliObj);
		owner->add_impact_effect(cli->GetHitEffect(), info.position, info.normal, CObject::cast(munition)->get_velocity(),
			nullptr);
	}
}

//----------------------------------------------------------------------------
// CliShieldGenerator
//----------------------------------------------------------------------------

CliShieldGenerator::CliShieldGenerator(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
}

// Destroyed while the player's ship is still alive: the voice line.
void CliShieldGenerator::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING && owner_is_living_player())
	{
		Messaging_Say(SHIELD_DESTROYED, false);
	}

	ClientEquip::notify(event, data);
}
