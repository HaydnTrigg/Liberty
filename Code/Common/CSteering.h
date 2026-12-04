#pragma once

#ifndef CSTEERING_H
#define CSTEERING_H

#include <x86math/3dMath.h>

#include "CPhysControllerEquip.h"
#include "Common.h"

/*
 * CSteering.h
 *
 * A ship's steering controller (part of CShip): it turns the ship by the
 * axis throttle, a turn rate per axis.
 */

struct CShip;

class COMMON_DEC CSteering : public CPhysControllerEquip
{
public:
	CSteering();

	virtual ~CSteering()
	{
	}

	bool Activate(bool on);
	virtual bool EnableController();
	float GetAxisSteeringTorque(unsigned int axis, float throttle) const;

	const Vector& GetAxisThrottle() const
	{
		return axisThrottle;
	}

	bool IsActive() const
	{
		return IsControllerEnabled() && active;
	}

	void SetAxisThrottle(const Vector& throttle);
	void SetOwner(CShip* ship);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);

	static const float AXIS_CHANGE_THRESHOLD;

public:
	CShip* owner;							// SetOwner
	bool active;							// Activate
	Vector axisThrottle;
};

#endif // CSTEERING_H
