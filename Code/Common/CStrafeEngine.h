#pragma once

#ifndef CSTRAFEENGINE_H
#define CSTRAFEENGINE_H

#include "CPhysControllerEquip.h"
#include "Common.h"
#include "IObjInspect.h"

/*
 * CStrafeEngine.h
 *
 * A ship's strafe controller (part of CShip): it pushes the ship sideways in
 * the strafe direction.
 */

struct CShip;

class COMMON_DEC CStrafeEngine : public CPhysControllerEquip
{
public:
	CStrafeEngine();

	virtual ~CStrafeEngine()
	{
	}

	virtual bool EnableController();

	StrafeDir GetStrafe() const
	{
		return strafe;
	}

	void SetOwner(CShip* ship)
	{
		owner = ship;
	}

	void SetStrafe(StrafeDir direction);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

public:
	CShip* owner;							// SetOwner
	StrafeDir strafe;						// GetStrafe
};

#endif // CSTRAFEENGINE_H
