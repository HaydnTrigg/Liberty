#pragma once

#ifndef CPHYSCONTROLLEREQUIP_H
#define CPHYSCONTROLLEREQUIP_H

#include "Common.h"
#include "PhySys.h"

/*
 * CPhysControllerEquip.h
 *
 * A PhySys::Controller that can be switched on and off: the base of
 * CSteering, CNudgeEngine and CStrafeEngine and of the controller parts of
 * CEEngine and CEThruster. ControlObject sets 'enabled' and registers the
 * controller; DisableController clears it and unregisters.
 */

struct CObject;

class COMMON_DEC CPhysControllerEquip : protected PhySys::Controller
{
public:
	virtual bool EnableController() = 0;
	virtual bool DisableController();

	virtual bool IsControllerEnabled() const
	{
		return enabled;
	}

protected:
	virtual bool ControlObject(CObject* object);

public:
	CPhysControllerEquip() : enabled(false)
	{
	}

	virtual ~CPhysControllerEquip()
	{
		if (IsControllerEnabled())
		{
			DisableController();
		}
	}

	bool enabled;
};

#endif // CPHYSCONTROLLEREQUIP_H
