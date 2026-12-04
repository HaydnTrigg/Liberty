#include <Common/CETractor.h>
#include <Common/CLoot.h>
#include <Common/Common.h>
#include <Common/TractorArm.h>
#include <x86math/3dMath.h>

#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "nn/NN_Messaging.h"
#include "space/CliTractor.h"
#include "space/CreateEffect.h"
#include "space/GameObject.h"
#include "space/Space.h"
#include "space/TractorEffect.h"

/*
 * space/CliTractor.cpp
 *
 * The client side of a ship's tractor beam (space/CliTractor.h): while it is
 * on, the beam's effect (TractorEffect) and the archetype's operating
 * effect; when it is done, the tractor_complete_snd at the beam's source;
 * the ship computer's voice lines when a target is refused or an arm fails
 * on the player's own ship; and an arm let go once its loot has arrived
 * (ITEMTRACTORED).
 */

namespace
{
	// The ship computer's voice lines.
	const unsigned int NNV_TRACTOR_FAILURE = CreateID("nnv_tractor_failure");
	const unsigned int TARGET_OUT_OF_RANGE = CreateID("target_out_of_range");

	// The voice line of a failure (none for the others).
	void SayFailure(TractorFailureCode code)
	{
		switch (code)
		{
		case TRACTOR_OUT_OF_RANGE:
			Messaging_Say(TARGET_OUT_OF_RANGE, false);
			break;

		case TRACTOR_NO_CARGO_ROOM:
		case TRACTOR_NO_BATTERY_ROOM:
		case TRACTOR_NO_REPAIR_KIT_ROOM:
		case TRACTOR_NO_AMMO_ROOM:
			Messaging_Say(NNV_TRACTOR_FAILURE, false);
			break;

		default:
			break;
		}
	}
}

CliTractor::CliTractor(CEquip* equip, GameObject* owner) : ClientEquip(equip, owner), operatingEffect(nullptr),
	completeSound(nullptr)
{
	if (!cliarch()->operatingEffect.IsEmpty())
	{
		operatingEffect = EffectArch_Find(cliarch()->operatingEffect.id);
		if (operatingEffect)
		{
			operatingEffect->AddRef(1);
		}
	}
	if (!cliarch()->tractorCompleteSnd.IsEmpty())
	{
		completeSound = SoundArch_Find(cliarch()->tractorCompleteSnd);
		if (completeSound)
		{
			completeSound->AddRef();
		}
	}
}

CliTractor::~CliTractor()
{
	if (operatingEffect)
	{
		operatingEffect->Release();
	}
	if (completeSound)
	{
		completeSound->Release();
	}
}

void CliTractor::notify(Event event, void* data)
{
	switch (event)
	{
	case EQUIP_DISCONNECTING:
		owner->effects.remove(beam);
		owner->effects.remove(operating);
		break;

	case EQUIP_ACTIVATED:
		start_beam();
		if (operatingEffect)
		{
			Transform transform;
			basicEffectFactory.create(operatingEffect, owner, owner->get_index(), &transform, &operating);
		}
		break;

	case EQUIP_DEACTIVATED:
		{
			SoundParams params;
			params.position = tractor()->GetSourcePos();
			params.is_3d = true;
			Sound_Play(completeSound, &params, nullptr, false);
		}
		owner->effects.remove(beam);
		owner->effects.remove(operating);
		break;

	case TRACTOR_REFUSED:
		if (owner == Space_GetPlayer() && tractor()->CountActiveArms() == 0)
		{
			SayFailure(*static_cast<TractorFailureCode*>(data));
		}
		break;

	case TRACTOR_ARM_FAILED:
		if (owner == Space_GetPlayer() && tractor()->CountActiveArms() == 1)
		{
			SayFailure(static_cast<TractorArm*>(data)->GetErrorCode());
		}
		break;

	default:
		break;
	}

	ClientEquip::notify(event, data);
}

// The arm let go once all of the loot has arrived (on the player's own ship,
// or in multiplayer).
void CliTractor::item_tractored(unsigned int item, unsigned int count)
{
	if (!equip || equip->IsDestroyed())
	{
		return;
	}

	CETractor* equipment = tractor();
	const TractorArm* arm = equipment->GetTractorArm(item);
	if (arm)
	{
		CLoot* loot = arm->GetTarget();
		int left = loot ? loot->get_units() - count : 0;
		if (left > 0)
		{
			return;
		}
		if (owner == Space_GetPlayer() || !SinglePlayer())
		{
			equipment->RemoveTarget(item);
		}
	}
}

bool CliTractor::start_beam()
{
	TractorEffect* effect = new TractorEffect;
	bool started = effect->init(this);
	if (started)
	{
		owner->effects.add(EffectInstance(effect));
		beam = EffectInstance(effect);
	}
	effect->release();
	return started;
}
