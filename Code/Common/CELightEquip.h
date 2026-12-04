#pragma once

#ifndef CELIGHTEQUIP_H
#define CELIGHTEQUIP_H

#include "CExternalEquip.h"
#include "Common.h"

/*
 * CELightEquip.h
 *
 * A light on a hardpoint (running lights, docking lights).
 */

namespace Archetype
{
	struct Light;
}

class COMMON_DEC CELightEquip : public CExternalEquip
{
public:
	CELightEquip(CEqObj* owner, unsigned short id, const Archetype::Light* archetype, bool temporary);
	virtual ~CELightEquip();

	const Archetype::Light* LightArch() const;
	virtual void NotifyArchGroupDestroyed(unsigned short group);

	static CELightEquip* cast(CEquip* equip);
	static const CELightEquip* cast(const CEquip* equip);
};

#endif // CELIGHTEQUIP_H
