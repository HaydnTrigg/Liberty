#pragma once

#ifndef CEATTACHEDFX_H
#define CEATTACHEDFX_H

#include "Archetype.h"
#include "CExternalEquip.h"
#include "Common.h"

/*
 * CEAttachedFX.h
 *
 * An effect on a hardpoint (Archetype::AttachedFXEquip).
 */

class COMMON_DEC CEAttachedFX : public CExternalEquip
{
public:
	CEAttachedFX(CEqObj* owner, unsigned short id, const Archetype::AttachedFXEquip* archetype, bool temporary)
		: CExternalEquip(2, owner, id, archetype, temporary)
	{
	}

	virtual ~CEAttachedFX();

	const Archetype::AttachedFXEquip* FXArch() const;
	virtual void NotifyArchGroupDestroyed(unsigned short group);

	static CEAttachedFX* cast(CEquip* equip);
	static const CEAttachedFX* cast(const CEquip* equip);
};

#endif // CEATTACHEDFX_H
