#include <Common/CAttachedEquip.h>
#include <Common/CEAttachedFX.h>
#include <Common/CECloakingDevice.h>
#include <Common/CELightEquip.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <EngBase/IHardpoint.h>
#include <x86math/3dMath.h>

#include "cmn/SoundArch.h"
#include "nn/NN_Messaging.h"
#include "space/CliEquip.h"
#include "space/ClientEquip.h"
#include "space/CreateEffect.h"
#include "space/Explosion.h"
#include "space/FLAppearance.h"
#include "space/FlashLight.h"
#include "space/GameObject.h"
#include "space/Space.h"

/*
 * space/Equip.cpp
 *
 * The client side of a piece of equipment (ClientEquip: connected to its
 * Common.dll equipment, the separation explosion of an attached equipment's
 * archetype kept) and of the simpler equipment of a ship: a light's blinking
 * flare, the effects of a cloaking device and the object's own look given
 * back afterwards (the engine's IFLAppearance), an effect equipment's
 * particles (as strong as the ship's throttle), an internal effect
 * equipment's sound, and a repair droid's effect and the player's voice
 * lines.
 */

namespace
{
	// The repair droid's voice lines.
	const unsigned int REPAIR_DROID_ACTIVATED = CreateID("repair_droid_activated");
	const unsigned int REPAIR_DROID_DEACTIVATED = CreateID("repair_droid_deactivated");
	const unsigned int REPAIR_DROID_EXHAUSTED = CreateID("repair_droid_exhausted");
}

//----------------------------------------------------------------------------
// ClientEquip
//----------------------------------------------------------------------------

ClientEquip::ClientEquip(CEquip* equip, GameObject* owner) : equip(equip), owner(owner), explosion(nullptr)
{
	equip->ConnectClientEquip(this);
	CAttachedEquip* attached = CAttachedEquip::cast(equip);
	if (attached && !attached->AttachedEquipArch()->separationExplosion.IsEmpty())
	{
		explosion = Archetype::GetExplosion(attached->AttachedEquipArch()->separationExplosion);
		if (explosion)
		{
			Explosion_AddRef(explosion);
		}
	}
}

ClientEquip::~ClientEquip()
{
	if (equip)
	{
		equip->NotifyDisconnecting(this);
	}
	if (explosion)
	{
		Explosion_Release(explosion);
	}
}

void ClientEquip::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING)
	{
		equip->NotifyDisconnecting(this);
		equip = nullptr;
	}
}

bool ClientEquip::update(float dt)
{
	return equip != nullptr;
}

bool ClientEquip::owner_is_living_player() const
{
	return owner == Space_GetPlayer() && !owner->is_vanished() && CShip::cast(owner)->get_hit_pts() > 0.0f;
}

//----------------------------------------------------------------------------
// CliRunningLight
//----------------------------------------------------------------------------

CliRunningLight::CliRunningLight(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
	if (equip->IsActive())
	{
		create_light();
	}
}

void CliRunningLight::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DEACTIVATED:
		if (light.alive())
		{
			owner->effects.remove(light);
		}
		break;

	case EQUIP_ACTIVATED:
		if (!light.alive())
		{
			create_light();
		}
		break;

	case EQUIP_DISCONNECTING:
		owner->effects.remove(light);
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}

// The flare (a headlight on the player's own ship) attached at the light's
// hardpoint, shown on the owner and kept.
bool CliRunningLight::create_light()
{
	CELightEquip* lightEquip = static_cast<CELightEquip*>(equip);
	FlashLight* flash = new FlashLight(owner == Space_GetPlayer());
	HardpointInfo info;
	bool ok = false;
	if (lightEquip->GetHardPointInfo(info))
	{
		flash->attach(owner, lightEquip->GetParentConnector(false), Transform(info.orientation, info.point));
		ok = flash->init(cliarch());
		if (ok)
		{
			light = EffectInstance(flash);
			owner->effects.add(light);
		}
	}
	flash->release();
	return ok;
}

//----------------------------------------------------------------------------
// CliCloakingDevice
//----------------------------------------------------------------------------

CliCloakingDevice::CliCloakingDevice(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
}

CliCloakingDevice::~CliCloakingDevice()
{
	Appearance_Restore(owner->get_index());
}

// Switched off: the object's own look back, cloakin_fx where it is. On:
// cloakout_fx on it.
void CliCloakingDevice::notify(Event event, void* data)
{
	CECloakingDevice* cloak = static_cast<CECloakingDevice*>(equip);
	switch (event)
	{
	case EQUIP_DEACTIVATED:
		Appearance_Restore(owner->get_index());
		basicEffectFactory.create(cloak->CloakArch()->cloakinFx, owner->get_transform(), owner->get_velocity(),
			nullptr);
		break;

	case EQUIP_ACTIVATED:
		basicEffectFactory.create(cloak->CloakArch()->cloakoutFx, owner, cloak->GetRootIndex(), Transform(), nullptr);
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}

//----------------------------------------------------------------------------
// CliAttachedFX
//----------------------------------------------------------------------------

// The particles at the hardpoint (none when the hardpoint is not found).
CliAttachedFX::CliAttachedFX(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
	if (!cliarch()->particles.IsEmpty())
	{
		CEAttachedFX* fx = static_cast<CEAttachedFX*>(this->equip);
		HardpointInfo info;
		if (fx->GetHardPointInfo(info))
		{
			basicEffectFactory.create(cliarch()->particles, this->owner, fx->GetParentConnector(false),
				Transform(info.orientation, info.point), &effect);
		}
	}
}

void CliAttachedFX::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING)
	{
		owner->effects.remove(effect);
	}

	ClientEquip::notify(event, data);
}

// (use_throttle) the effect as strong as the ship's throttle.
bool CliAttachedFX::update(float dt)
{
	if (equip && !equip->IsDestroyed() && effect.effect && cliarch()->useThrottle && CShip::cast(owner))
	{
		effect.effect->set_strength(CShip::cast(owner)->get_throttle());
	}
	return ClientEquip::update(dt);
}

//----------------------------------------------------------------------------
// CliInternalFX
//----------------------------------------------------------------------------

// The sound at the object's instance.
CliInternalFX::CliInternalFX(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), sound(nullptr)
{
	if (!cliarch()->useSound.IsEmpty())
	{
		Archetype::ISound* arch = SoundArch_Find(cliarch()->useSound);
		if (arch)
		{
			sound = new Sound::Source3D;
			sound->set_loop(true);
			sound->attach(owner->get_index(), Transform());
			sound->play(arch, 0);
		}
	}
}

CliInternalFX::~CliInternalFX()
{
	if (sound)
	{
		sound->stop();
		sound->Release();
		sound = nullptr;
	}
}

void CliInternalFX::notify(Event event, void* data)
{
	if (event == EQUIP_DISCONNECTING && sound)
	{
		sound->stop();
	}

	ClientEquip::notify(event, data);
}

//----------------------------------------------------------------------------
// CliRepairDroid
//----------------------------------------------------------------------------

CliRepairDroid::CliRepairDroid(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner)
{
}

CliRepairDroid::~CliRepairDroid()
{
}

// Switched off: the effect taken off; on the player's living ship
// "deactivated", or "exhausted" without hit points. On: active_effect anew;
// the player's "activated".
void CliRepairDroid::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DEACTIVATED:
		owner->effects.remove(effect);
		if (Space_GetPlayer() == owner && !owner->is_vanished())
		{
			Messaging_Say(equip->GetHitPoints() > 0.0f ? REPAIR_DROID_DEACTIVATED : REPAIR_DROID_EXHAUSTED, false);
		}
		break;

	case EQUIP_ACTIVATED:
		effect.stop();
		basicEffectFactory.create(cliarch()->activeEffect, owner, owner->get_index(), Transform(), &effect);
		if (Space_GetPlayer() == owner && !owner->is_vanished())
		{
			Messaging_Say(REPAIR_DROID_ACTIVATED, false);
		}
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}
