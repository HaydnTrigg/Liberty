#pragma once

#ifndef CNUDGEENGINE_H
#define CNUDGEENGINE_H

#include <x86math/3dMath.h>

#include "CPhysControllerEquip.h"
#include "Common.h"

/*
 * CNudgeEngine.h
 *
 * A ship's nudge controller (part of CShip): it pushes the ship along the
 * nudge vector.
 */

struct CShip;

class COMMON_DEC CNudgeEngine : public CPhysControllerEquip
{
public:
	CNudgeEngine();

	virtual ~CNudgeEngine()
	{
	}

	bool Activate(bool on);
	virtual bool EnableController();

	Vector GetNudgeVec() const
	{
		return nudgeVec;
	}

	bool IsActive() const
	{
		return IsControllerEnabled() && active;
	}

	void SetNudgeVec(const Vector& nudge);
	void SetOwner(CShip* ship);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

	static const float NUDGE_CHANGE_THRESHOLD;

public:
	CShip* owner;							// SetOwner
	bool active;							// Activate
	Vector nudgeVec;
};

#endif // CNUDGEENGINE_H
