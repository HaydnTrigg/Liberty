#include <math.h>

#include <EngBase/IHardpoint.h>

#include "Archetype.h"
#include "CETractor.h"
#include "CLoot.h"
#include "CShip.h"
#include "Common.h"
#include "TractorArm.h"

/*
 * CETractor.cpp
 *
 * A tractor beam and its arms. Each arm reaches out to its loot at the
 * archetype's reach speed, holds it for ACQUIRE_DELAY and then reports it as
 * arrived; the stages are reported to the equipment's listeners.
 */

// How long an arm holds its loot before it reports it; the grab tolerance is
// read by nobody.
const float TractorArm::ACQUIRE_DELAY = 1.0f;
const float TractorArm::GRAB_TOLERANCE_SQUARED = 1.0f;

TractorArm::TractorArm(CETractor* owner) : tractor(owner), mode(MODE_OFF), reach(0.0f, 0.0f, 0.0f), holdTime(0.0f),
	errorCode(TRACTOR_OK)
{
}

TractorArm::~TractorArm()
{
	TurnOff();
}

TractorArm::Mode TractorArm::GetMode() const
{
	return mode;
}

// An arm whose target is no longer valid is turned off (the failure in
// errorCode). One that reaches out grows towards the loot at the reach speed
// and holds it once it is there; a holding arm reports the loot arrived once
// ACQUIRE_DELAY has passed (and on every update after that).
void TractorArm::Update(float delta)
{
	if (mode == MODE_OFF)
	{
		return;
	}
	const TractorFailureCode code = tractor->VerifyTarget(GetTarget());
	if (code != TRACTOR_OK)
	{
		errorCode = code;
		tractor->Notify(INotify::TRACTOR_ARM_FAILED, this);
		TurnOff();
		return;
	}

	switch (mode)
	{
	case MODE_REACHING:
	{
		const Vector source = tractor->GetSourcePos();
		const Vector target_position = GetTarget()->get_position();
		Vector step_vector = target_position - (source + reach);
		const float step = delta * tractor->TractorArch()->reachSpeed;
		const float distance = step_vector.magnitude_squared();
		if (distance > step * step)
		{
			step_vector *= step / static_cast<float>(sqrt(distance));
			reach += step_vector;
		}
		else
		{
			reach = target_position - source;
			tractor->Notify(INotify::TRACTOR_ARM_HOLDING, this);
			mode = MODE_HOLDING;
			holdTime = ACQUIRE_DELAY;
		}
		break;
	}
	case MODE_HOLDING:
		holdTime -= delta;
		if (holdTime < 0.0f)
		{
			tractor->Notify(INotify::TRACTORED_LOOT_ARRIVED, this);
		}
		break;
	default:
		break;
	}
}

void TractorArm::TurnOff()
{
	target.set(nullptr);
	mode = MODE_OFF;
	reach.zero();
	holdTime = 0.0f;
	errorCode = TRACTOR_OK;
}

// The arm reaches out for the loot.
void TractorArm::SetTarget(CLoot* loot)
{
	target.set(loot);
	reach.zero();
	holdTime = 0.0f;
	mode = MODE_REACHING;
	errorCode = TRACTOR_OK;
}

// Where the beam ends: the source plus the reach while reaching out, the
// loot while holding it, else the source.
Vector TractorArm::GetTipPos() const
{
	switch (mode)
	{
	case MODE_REACHING:
		return tractor->GetSourcePos() + reach;
	case MODE_HOLDING:
		if (GetTarget() != nullptr)
		{
			return GetTarget()->get_position();
		}
		return tractor->GetSourcePos();
	default:
		return tractor->GetSourcePos();
	}
}

// The beam's source is the ship's HP_tractor_source hardpoint (the identity
// when there is none).
CETractor::CETractor(CShip* ship, unsigned short id, const Archetype::Tractor* archetype, bool temporary) :
	CInternalEquip(TRACTOR_TYPE, ship, id, archetype, temporary)
{
	if (CShip::cast(ship) != nullptr)
	{
		INSTANCE_INDEX hardpoint;
		HardpointInfo info;
		if (FindHardpoint_PS(ship->get_index(), ship->shiparch()->hpTractorSource.value, hardpoint, info))
		{
			static_cast<Matrix&>(source) = info.orientation;
			source.translation = info.point;
		}
		else
		{
			source.set_identity();
		}
	}
}

CETractor::~CETractor()
{
	Destroy();
}

CETractor* CETractor::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == TRACTOR_TYPE)
	{
		return static_cast<CETractor*>(equip);
	}
	return nullptr;
}

const CETractor* CETractor::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

int CETractor::CountActiveArms() const
{
	int count = 0;
	for (const TractorArm& arm : arms)
	{
		if (arm.IsOn())
		{
			count++;
		}
	}
	return count;
}

// An arm that is off (a new one when all are busy) reaches out for the loot;
// a target that cannot be tractored is refused (announced with the
// failure). The tractor switches itself on.
TractorFailureCode CETractor::AddTarget(CLoot* loot)
{
	TractorFailureCode code = VerifyTarget(loot);
	if (code != TRACTOR_OK)
	{
		Notify(INotify::TRACTOR_REFUSED, &code);
		return code;
	}

	TractorArm* arm = nullptr;
	for (TractorArm& candidate : arms)
	{
		if (!candidate.IsOn())
		{
			arm = &candidate;
			break;
		}
	}
	if (arm == nullptr)
	{
		arms.push_back(TractorArm(this));
		arm = &arms.back();
	}
	arm->SetTarget(loot);

	if (!IsActive())
	{
		Activate(true);
	}
	return code;
}

// The arm that holds the loot with that id lets go; without busy arms the
// tractor switches off.
void CETractor::RemoveTarget(unsigned int id)
{
	int count = 0;
	for (TractorArm& arm : arms)
	{
		if (arm.IsOn())
		{
			const CLoot* const loot = arm.GetTarget();
			if (loot != nullptr && loot->get_id() == id)
			{
				arm.TurnOff();
			}
			else
			{
				count++;
			}
		}
	}
	if (count == 0)
	{
		Activate(false);
	}
}

// The arms are updated; without busy arms the tractor switches off.
bool CETractor::Update(float delta, unsigned int flags)
{
	if (IsFunctioning())
	{
		int count = 0;
		for (TractorArm& arm : arms)
		{
			arm.Update(delta);
			if (arm.IsOn())
			{
				count++;
			}
		}
		if (count == 0)
		{
			Activate(false);
		}
	}
	return CInternalEquip::Update(delta, flags);
}

// Why the loot cannot be tractored (TRACTOR_OK: it can).
TractorFailureCode CETractor::VerifyTarget(const CLoot* loot) const
{
	if (loot == nullptr || loot->get_units() == 0)
	{
		return TRACTOR_NO_TARGET;
	}
	if (!CanSeeTarget(loot))
	{
		return TRACTOR_OUT_OF_RANGE;
	}

	const CShip* const ship = CShip::cast(owner);
	const float volume = loot->contents_arch()->volume;
	if (volume > 0.0f && ship->get_cargo_hold_remaining() < volume)
	{
		return TRACTOR_NO_CARGO_ROOM;
	}

	switch (loot->contents_arch()->get_class_type())
	{
	case Archetype::REPAIR_KIT:
		if (ship->get_repair_kit_capacity_remaining() == 0)
		{
			return TRACTOR_NO_REPAIR_KIT_ROOM;
		}
		break;
	case Archetype::SHIELD_BATTERY:
		if (ship->get_shield_battery_capacity_remaining() == 0)
		{
			return TRACTOR_NO_BATTERY_ROOM;
		}
		break;
	case Archetype::MUNITION:
	case Archetype::MINE:
	case Archetype::COUNTER_MEASURE:
		if (ship->get_ammo_capacity_remaining(loot->contents_arch()) == 0)
		{
			return TRACTOR_NO_AMMO_ROOM;
		}
		break;
	default:
		break;
	}
	return TRACTOR_OK;
}

// Within the beam's length (any distance when the archetype gives none).
bool CETractor::CanSeeTarget(const CLoot* loot) const
{
	const Vector reach = loot->get_position() - GetSourcePos();
	const float max_length = TractorArch()->maxLength;
	return !(max_length != 0.0f && reach.magnitude_squared() > max_length * max_length);
}

// The beam's source in the world.
Vector CETractor::GetSourcePos() const
{
	return (owner->get_transform() * source).translation;
}

float CETractor::GetRange() const
{
	return TractorArch()->maxLength;
}

// The arm that pulls the loot with that id (null for none).
const TractorArm* CETractor::GetTractorArm(unsigned int id) const
{
	for (const TractorArm& arm : arms)
	{
		const CLoot* const loot = arm.GetTarget();
		if (loot != nullptr && loot->get_id() == id)
		{
			return &arm;
		}
	}
	return nullptr;
}
