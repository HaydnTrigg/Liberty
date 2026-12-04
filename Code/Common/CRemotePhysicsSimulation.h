#pragma once

#ifndef CREMOTEPHYSICSSIMULATION_H
#define CREMOTEPHYSICSSIMULATION_H

#include <x86math/3dMath.h>

#include "CDeadReckonedVector.h"
#include "Common.h"

/*
 * CRemotePhysicsSimulation.h
 *
 * Follows the movement of a ship a client simulates: the updates the client
 * reports (RemoteUpdate) feed dead reckoning of the position and of the
 * orientation; CheckForSync says when the server's idea of the ship is too
 * far off. The base of the remote physics controller
 * (<Common/CRemotePhysicsController.h>).
 */

class COMMON_DEC CRemotePhysicsSimulation
{
public:
	virtual ~CRemotePhysicsSimulation();
	virtual void RemoteUpdate(const Vector& position, const Quaternion& orientation, double time);

	CRemotePhysicsSimulation();

	double GetSimulationTime()
	{
		return simulationTime;
	}

	bool CheckForSync(const Vector& position, const Vector& velocity, const Quaternion& orientation);
	void Doit(double time);

	double CalcPositionError(const Vector& position)
	{
		return this->position.CalcPosError(position);
	}

	unsigned long GetSampleCount()
	{
		return sampleCount;
	}

	// The position the client reported last.
	Vector GetLatestUpdate()
	{
		return position.GetSample(0);
	}

	Vector GetSample(int index)
	{
		return position.GetSample(index);
	}

	void Reset();

	void SetLogging(bool on)
	{
		logging = on;
	}

	void tracef(const char* format, ...);

	CDeadReckonedVector position;
	CDeadReckonedVector orientationX;	// the first column of the orientation
	CDeadReckonedVector orientationY;	// the second column
	Vector predictedVelocity;			// the predicted velocity (the remote controller's; PhySys::GetVelocity)
	Vector blendStartVelocity;			// predictedVelocity at the last update: where the blend starts
	Vector blendEndVelocity;			// the projected velocity at the end of the convergence: where the blend ends
	Quaternion predictedOrientation;
	Vector predictedPosition;
	unsigned long sampleCount;			// the updates the client reported
	double simulationTime;
	double convergeTime;
	double unknown2D0;
	double syncInterval;
	bool logging;
};

#endif // CREMOTEPHYSICSSIMULATION_H
