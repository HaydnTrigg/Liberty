#include "Archetype.h"
#include "CEArmor.h"
#include "CEPower.h"

/*
 * CEArmor.cpp
 *
 * Armor, and the cast of the power plant.
 */

// Armor is switched on from the start.
CEArmor::CEArmor(CEqObj* owner, unsigned short id, const Archetype::Armor* archetype, bool temporary) :
	CInternalEquip(ARMOR_TYPE, owner, id, archetype, temporary)
{
	Activate(true);
}

CEArmor::~CEArmor()
{
	Destroy();
}

const Archetype::Armor* CEArmor::ArmorArch() const
{
	return static_cast<const Archetype::Armor*>(archetype);
}

CEArmor* CEArmor::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == ARMOR_TYPE)
	{
		return static_cast<CEArmor*>(equip);
	}
	return nullptr;
}

const CEArmor* CEArmor::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}

CEPower* CEPower::cast(CEquip* equip)
{
	if (equip != nullptr && equip->GetType() == POWER_TYPE)
	{
		return static_cast<CEPower*>(equip);
	}
	return nullptr;
}

const CEPower* CEPower::cast(const CEquip* equip)
{
	return cast(const_cast<CEquip*>(equip));
}
