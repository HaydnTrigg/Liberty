#pragma once

#ifndef LANCER_SPACE_CLITRADELANEEQUIP_H
#define LANCER_SPACE_CLITRADELANEEQUIP_H

#include <Common/AnimDB.h>

#include "space/ClientEquip.h"

/*
 * space/CliTradeLaneEquip.h
 *
 * A trade lane ring's equipment on the client (Common.dll's
 * CETradeLaneEquip). The ring's two halves ("TLR_Left" / "TLR_Right", child
 * parts of the ring's model) turn as AnimDB channels: the speed rises to the
 * lane's spin_max by spin_accel each second (or falls to 0 while the ring is
 * disabled), the angle goes round. The ring's tube effects at "HpLeftLane" /
 * "HpRightLane" and its shield effect at "HpShield01" are made with it, and
 * the lane's ring effects (Archetype::CliEQTradeLane::load_effects) are held
 * while it lives.
 */

struct CliTradeLaneEquip : public ClientEquip
{
	// A half of the ring turning: an AnimDB channel of the ring's child part.
	struct RingAnimation : public AnimDB::VChannel
	{
		void Update(float dt) override;

		INSTANCE_INDEX GetInstance() const override
		{
			return instance;
		}

		INSTANCE_INDEX instance;					// the part's engine instance (-1: none)
		CliTradeLaneEquip* equip;
	};

	CliTradeLaneEquip(CEquip* equip, GameObject* owner);
	virtual ~CliTradeLaneEquip();

	// The halves turned.
	bool update(float dt) override;

	// The halves' parts.
	void find_rings();

	// The tube and shield effects.
	void create_effects();

	RingAnimation left;				// "TLR_Left"
	RingAnimation right;			// "TLR_Right"
	float angle;					// degrees, 0 - 360
	float speed;					// degrees a second
	int disabled;					// the ring's state events: off - one more, on - one less; above 0 the
									// halves slow down and the ring's effects are cleared
};

#endif // LANCER_SPACE_CLITRADELANEEQUIP_H
