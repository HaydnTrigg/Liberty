#pragma once

#ifndef CEARMOR_H
#define CEARMOR_H

#include "CInternalEquip.h"
#include "Common.h"

/*
 * CEArmor.h
 *
 * Armor: it scales the hit points of its owner's hull (Archetype::Armor).
 */

namespace Archetype
{
	struct Armor;
}

class COMMON_DEC CEArmor : public CInternalEquip
{
public:
	CEArmor(CEqObj* owner, unsigned short id, const Archetype::Armor* archetype, bool temporary);
	virtual ~CEArmor();

	const Archetype::Armor* ArmorArch() const;

	static CEArmor* cast(CEquip* equip);
	static const CEArmor* cast(const CEquip* equip);
};

#endif // CEARMOR_H
