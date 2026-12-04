#pragma once

#ifndef CECLOAKINGDEVICE_H
#define CECLOAKINGDEVICE_H

#include "CAttachedEquip.h"
#include "Common.h"

/*
 * CECloakingDevice.h
 *
 * A cloaking device. cloak_percent is 1 or 0 while 'cloaking' equals
 * 'cloaked', else the timer over the archetype's cloak-in time, or 1 less it
 * over the cloak-out time.
 */

namespace Archetype
{
	struct CloakingDevice;
}

class COMMON_DEC CECloakingDevice : public CAttachedEquip
{
public:
	CECloakingDevice(CEqObj* owner, unsigned short id, const Archetype::CloakingDevice* archetype, bool temporary);
	virtual ~CECloakingDevice();

	virtual bool Activate(bool on);
	const Archetype::CloakingDevice* CloakArch() const;
	virtual bool Update(float delta, unsigned int flags);

	static CECloakingDevice* cast(CEquip* equip);
	static const CECloakingDevice* cast(const CEquip* equip);

	float cloak_percent() const;

	float timer;
	bool cloaking;
	bool cloaked;
};

#endif // CECLOAKINGDEVICE_H
