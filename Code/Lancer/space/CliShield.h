#pragma once

#ifndef LANCER_SPACE_CLISHIELD_H
#define LANCER_SPACE_CLISHIELD_H

#include <Common/CEShield.h>

#include "cmn/CliArch.h"
#include "space/ClientEquip.h"
#include "space/GameObject.h"

/*
 * space/CliShield.h
 *
 * The shield of a ship on the client (Common.dll's CEShield) and its shield
 * generator: the player's voice lines, the collapse and rebuilt effects and
 * sounds, the hit effects. The client object of the generator's archetype is
 * a CliEQShieldGenerator (shield_collapse_particle, shield_collapse_sound,
 * shield_rebuilt_sound).
 */

struct CliShield : public ClientEquip
{
	CliShield(CEquip* equip, GameObject* owner);
	virtual ~CliShield();

	// The player's voice lines, the collapse and rebuilt effects.
	void notify(Event event, void* data) override;

	// The shield generator's sounds.
	virtual void load_sounds();
	virtual void release_sounds();

	// A collision.
	virtual void hit(const CollisionInfo& info, GameObject* other, unsigned short subObj);
	virtual void hit_by_munition(const CollisionInfo& info, GameObject* munition);

	// The client object of the shield generator's archetype (null once
	// disconnected or without a generator).
	const Archetype::CliEQShieldGenerator* cliarch()
	{
		if (!equip)
		{
			return nullptr;
		}
		const Archetype::ShieldGenerator* generator = static_cast<CEShield*>(equip)->ShieldGenArch();
		return generator ? static_cast<const Archetype::CliEQShieldGenerator*>(generator->cliObj) : nullptr;
	}

	Archetype::ISound* collapseSound;		// shield_collapse_sound
	Archetype::ISound* rebuiltSound;		// shield_rebuilt_sound
};

struct CliShieldGenerator : public ClientEquip
{
	CliShieldGenerator(CEquip* equip, GameObject* owner);

	// (EQUIP_DISCONNECTING) the player's voice line.
	void notify(Event event, void* data) override;
};

#endif // LANCER_SPACE_CLISHIELD_H
