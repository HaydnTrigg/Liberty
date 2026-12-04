#pragma once

#ifndef CINTERNALEQUIP_H
#define CINTERNALEQUIP_H

#include "CEquip.h"
#include "Common.h"

/*
 * CInternalEquip.h
 *
 * Equipment inside its owner, without a hardpoint (cargo, armor, engine,
 * power, scanner ...). It adds no virtual functions.
 */

class COMMON_DEC CInternalEquip : public CEquip
{
public:
	CInternalEquip(unsigned int type, CEqObj* owner, unsigned short id, const Archetype::Equipment* archetype, bool temporary);
	virtual ~CInternalEquip();

	virtual bool GetEquipDesc(EquipDesc& desc) const;

	static CInternalEquip* cast(CEquip* equip);
	static const CInternalEquip* cast(const CEquip* equip);
};

#endif // CINTERNALEQUIP_H
