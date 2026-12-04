#pragma once

#ifndef CEINTERNALFX_H
#define CEINTERNALFX_H

#include "CInternalEquip.h"
#include "Common.h"
#include "ContinualAnimHandle.h"

/*
 * CEInternalFX.h
 *
 * An effect inside its owner (Archetype::InternalFXEquip) with the
 * animation it runs.
 */

namespace Archetype
{
	struct InternalFXEquip;
}

class COMMON_DEC CEInternalFX : public CInternalEquip
{
public:
	CEInternalFX(CEqObj* owner, unsigned short id, const Archetype::InternalFXEquip* archetype, bool temporary);
	virtual ~CEInternalFX();

	virtual void Destroy();
	const Archetype::InternalFXEquip* InternalFXArch() const;

	static CEInternalFX* cast(CEquip* equip);
	static const CEInternalFX* cast(const CEquip* equip);

protected:
	ContinualAnimHandle effect;
};

#endif // CEINTERNALFX_H
