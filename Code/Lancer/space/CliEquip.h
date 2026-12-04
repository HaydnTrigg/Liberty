#pragma once

#ifndef LANCER_SPACE_CLIEQUIP_H
#define LANCER_SPACE_CLIEQUIP_H

#include "cmn/CliArch.h"
#include "cmn/Sound.h"
#include "space/ClientEquip.h"
#include "space/Effect.h"

/*
 * space/CliEquip.h
 *
 * The client objects of a ship's simpler equipment: the lights (Common.dll's
 * CELightEquip), the cloaking device (CECloakingDevice), the effect equipment
 * (CEAttachedFX), the internal effect equipment (CEInternalFX) and the repair
 * droid (CERepairDroid). Their archetypes' client objects are CliEQLight,
 * CliEQAttachedFX, CliEQInternalFX and CliEQRepairDroid. EQUIP_ACTIVATED /
 * EQUIP_DEACTIVATED: the equipment was switched on / off.
 */

// A light (the running lights, the headlights): its blinking flare
// (FlashLight) at the light's hardpoint while it is on.
struct CliRunningLight : public ClientEquip
{
	// Lit if the light is on.
	CliRunningLight(CEquip* equip, GameObject* owner);

	// On (lit again unless it still shines), off, disconnected.
	void notify(Event event, void* data) override;

	// The flare made, attached and kept (false: no hardpoint, or it could not
	// be set up).
	bool create_light();

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQLight* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQLight*>(equip->EquipArch()->cliObj) : nullptr;
	}

	EffectInstance light;			// the FlashLight
};

// A cloaking device: cloakout_fx when it is switched on (attached to the
// object), cloakin_fx when it is switched off (where the object is), and the
// object's own look given back.
struct CliCloakingDevice : public ClientEquip
{
	CliCloakingDevice(CEquip* equip, GameObject* owner);

	// The object's own look given back.
	virtual ~CliCloakingDevice();

	void notify(Event event, void* data) override;
};

// An effect equipment: its particles at the hardpoint, as strong as the
// ship's throttle with use_throttle.
struct CliAttachedFX : public ClientEquip
{
	CliAttachedFX(CEquip* equip, GameObject* owner);

	// (EQUIP_DISCONNECTING) the effect taken off.
	void notify(Event event, void* data) override;

	// The strength by the throttle.
	bool update(float dt) override;

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQAttachedFX* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQAttachedFX*>(equip->EquipArch()->cliObj) : nullptr;
	}

	EffectInstance effect;			// particles
};

// An internal effect equipment: its use_sound at the object's instance.
struct CliInternalFX : public ClientEquip
{
	CliInternalFX(CEquip* equip, GameObject* owner);

	// The sound stopped and let go.
	virtual ~CliInternalFX();

	// (EQUIP_DISCONNECTING) the sound stopped.
	void notify(Event event, void* data) override;

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQInternalFX* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQInternalFX*>(equip->EquipArch()->cliObj) : nullptr;
	}

	Sound::Source* sound;			// a Sound::Source3D, looping (null without use_sound)
};

// A repair droid: its active_effect while it works, and the player's voice
// lines.
struct CliRepairDroid : public ClientEquip
{
	CliRepairDroid(CEquip* equip, GameObject* owner);
	virtual ~CliRepairDroid();

	void notify(Event event, void* data) override;

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQRepairDroid* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQRepairDroid*>(equip->EquipArch()->cliObj) : nullptr;
	}

	EffectInstance effect;			// active_effect
};

#endif // LANCER_SPACE_CLIEQUIP_H
