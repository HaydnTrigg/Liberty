#pragma once

#ifndef LANCER_SPACE_CLITRACTOR_H
#define LANCER_SPACE_CLITRACTOR_H

#include <Common/CETractor.h>

#include "cmn/CliArch.h"
#include "space/ClientEquip.h"
#include "space/Effect.h"

/*
 * space/CliTractor.h
 *
 * The tractor beam of a ship on the client (Common.dll's CETractor): the
 * beam's effect (TractorEffect) to the loot its arms pull, the operating
 * effect while it works and the sound when an item arrives. The archetype's
 * client object is a CliEQTractor (operating_effect, tractor_complete_snd).
 */

struct EffectArch;

struct CliTractor : public ClientEquip
{
	CliTractor(CEquip* equip, GameObject* owner);
	virtual ~CliTractor();

	void notify(Event event, void* data) override;

	// (ITEMTRACTORED) an item pulled in.
	void item_tractored(unsigned int item, unsigned int count);

	// The beam's effect (TractorEffect).
	bool start_beam();

	// The Common.dll equipment.
	CETractor* tractor()
	{
		return static_cast<CETractor*>(equip);
	}

	// The archetype's client object (null once disconnected).
	const Archetype::CliEQTractor* cliarch()
	{
		return equip ? static_cast<const Archetype::CliEQTractor*>(equip->EquipArch()->cliObj) : nullptr;
	}

	EffectInstance beam;				// the beam (TractorEffect)
	EffectInstance operating;			// operating_effect
	EffectArch* operatingEffect;		// (AddRef / Release)
	Archetype::ISound* completeSound;	// tractor_complete_snd (AddRef / Release)
};

#endif // LANCER_SPACE_CLITRACTOR_H
