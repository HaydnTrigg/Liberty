#pragma once

#ifndef CDEADRECKONEDVECTOR_H
#define CDEADRECKONEDVECTOR_H

#include <x86math/3dMath.h>

#include "Common.h"

/*
 * CDeadReckonedVector.h
 *
 * Dead reckoning of one vector (a position, or a column of an orientation)
 * from the samples a client reports: the last three samples, the projected
 * and the tracked value converging on each other.
 */

class COMMON_DEC CDeadReckonedVector
{
public:
	virtual ~CDeadReckonedVector();

	CDeadReckonedVector()
	{
		Reset();
	}

	void AddSample(const Vector& sample, double time);

	// The distance of a position from the tracked position.
	double CalcPosError(const Vector& position)
	{
		return (position - trackedPosition).magnitude();
	}

	// The angle (radians) between a direction and the tracked one; 0 when
	// either has no length. (The cosine is kept to [-1, 1]: rounding takes
	// it past 1 for directions that are the same.)
	double CalcAngleError(const Vector& direction)
	{
		const float lengths = trackedPosition.magnitude() * direction.magnitude();
		if (lengths <= 0.0f)
		{
			return 0.0;
		}
		float cosine = dot_product(trackedPosition, direction) / lengths;
		cosine = cosine > 1.0f ? 1.0f : cosine < -1.0f ? -1.0f : cosine;
		return acosf(cosine);
	}

	double ConvergeTime();
	void Doit(double time);
	const Vector& GetProjectedPosition();

	const Vector& GetSample(int index)
	{
		return samples[index];
	}

	void NormalizeProjectedPosition()
	{
		const float length = projectedPosition.magnitude();
		if (length > 0.00001f)
		{
			projectedPosition *= 1.0 / length;
		}
	}

	void NormalizeTrackedPosition()
	{
		const float length = trackedPosition.magnitude();
		if (length > 0.00001f)
		{
			trackedPosition *= 1.0 / length;
		}
	}

	Vector ProjectVelocity(double time);
	void Reset();
	void SetMaxCorrectiveConvergeTime(double time);

	Vector samples[3];					// the newest first
	double sampleTimes[3];
	Vector basePosition;
	Vector blendBase;					// the projection when the last sample came (the blend's base)
	Vector projectedPosition;
	Vector trackedPosition;
	Vector velocity;
	Vector blendVelocity;
	Vector projectedVelocity;			// the velocity of projectedPosition (Doit)
	Vector acceleration;
	Vector blendAcceleration;
	int sampleCount;
	double convergeTime;
	double elapsedTime;
	double maxCorrectiveConvergeTime;	// 0.25
};

#endif // CDEADRECKONEDVECTOR_H
