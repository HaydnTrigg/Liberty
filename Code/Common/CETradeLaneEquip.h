#pragma once

#ifndef CETRADELANEEQUIP_H
#define CETRADELANEEQUIP_H

#include "Archetype.h"
#include "CInternalEquip.h"
#include "Common.h"

/*
 * CETradeLaneEquip.h
 *
 * The trade lane equipment of a ship (Archetype::TradeLaneEquip).
 */

class COMMON_DEC CETradeLaneEquip : public CInternalEquip
{
public:
	CETradeLaneEquip(CEqObj* owner, unsigned short id, const Archetype::TradeLaneEquip* archetype, bool temporary)
		: CInternalEquip(0x800000, owner, id, archetype, temporary)
	{
	}

	virtual ~CETradeLaneEquip()
	{
		Destroy();
	}

	const Archetype::TradeLaneEquip* TradeLaneArch() const;

	static CETradeLaneEquip* cast(CEquip* equip);
	static const CETradeLaneEquip* cast(const CEquip* equip);
};

#endif // CETRADELANEEQUIP_H
