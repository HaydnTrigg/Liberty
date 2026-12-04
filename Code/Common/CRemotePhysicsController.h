#pragma once

#ifndef CREMOTEPHYSICSCONTROLLER_H
#define CREMOTEPHYSICSCONTROLLER_H

#include <x86math/3dMath.h>

#include <ivp_physics.hxx>
#include <ivp_controller_golem.hxx>

#include "CRemotePhysicsSimulation.h"

/*
 * CRemotePhysicsController.h
 *
 * The physics controller of a ship whose movement a client simulates
 * (PhySys::RCBegin makes one for CObject::controller, RCEnd deletes it): an
 * IVP golem controller that drags the ship along the positions the client
 * reports, and the CRemotePhysicsSimulation that tracks those reports
 * (PhySys::RCSet hands them on). Outside single player the ship's velocity
 * is the simulation's (predictedVelocity).
 *
 * Not exported; the server reads the last reported position
 * (GetLatestUpdate, while sampleCount says there is one).
 */

class CRemotePhysicsController : public IVP_Controller_Golem, public CRemotePhysicsSimulation
{
public:
	// The golem with the template, the first update (at time 0), the velocity
	// and the IVP object, and no samples yet.
	CRemotePhysicsController(IVP_Real_Object* object, const IVP_Template_Controller_Golem* templ, const Vector& position,
		const Vector& velocity, const Quaternion& orientation) : IVP_Controller_Golem(object, templ)
	{
		RemoteUpdate(position, orientation, 0.0);
		predictedVelocity = velocity;
		this->object = object;
		sampleCount = 0;
	}

	virtual ~CRemotePhysicsController()
	{
	}

	virtual void RemoteUpdate(const Vector& position, const Quaternion& orientation, double time);

protected:
	virtual void do_simulation_controller(IVP_Event_Sim* event, IVP_U_Vector<IVP_Core>* cores);
	virtual IVP_RETURN_TYPE resolve_for_problem(IVP_Event_Sim* event, IVP_GOLEM_PROBLEM problem);

public:
	IVP_Real_Object* object;			// the ship's IVP object
};

#endif // CREMOTEPHYSICSCONTROLLER_H
