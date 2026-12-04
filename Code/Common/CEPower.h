#pragma once

#ifndef CEPOWER_H
#define CEPOWER_H

#include "Archetype.h"
#include "CInternalEquip.h"
#include "Common.h"

/*
 * CEPower.h
 *
 * A power plant: the capacity and charge rate of its owner's power and
 * thrust energy, read straight from the archetype (0 once it is destroyed).
 */

class COMMON_DEC CEPower : public CInternalEquip
{
public:
	CEPower(CEqObj* owner, unsigned short id, const Archetype::Power* archetype, bool temporary);
	virtual ~CEPower();

	float GetChargeRate() const
	{
		return IsDestroyed() ? 0.0f : PowerArch()->chargeRate;
	}

	float GetCapacity() const
	{
		return IsDestroyed() ? 0.0f : PowerArch()->capacity;
	}

	float GetThrustChargeRate() const
	{
		return IsDestroyed() ? 0.0f : PowerArch()->thrustChargeRate;
	}

	float GetThrustCapacity() const
	{
		return IsDestroyed() ? 0.0f : PowerArch()->thrustCapacity;
	}

	virtual bool Update(float delta, unsigned int flags);

	static CEPower* cast(CEquip* equip);
	static const CEPower* cast(const CEquip* equip);

protected:
	const Archetype::Power* PowerArch() const
	{
		return static_cast<const Archetype::Power*>(archetype);
	}
};

#endif // CEPOWER_H
