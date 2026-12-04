#include "CDeadReckonedVector.h"

/*
 * CDeadReckonedVector.cpp
 *
 * A vector (a position, or an axis of an orientation) between network
 * updates. The last three samples give a velocity and an acceleration
 * (AddSample: the derivatives of the parabola through them, or of the line
 * through the last two); the vector is extrapolated from the newest sample
 * (Doit: trackedPosition). For convergeTime after an update the reported
 * value (projectedPosition) is blended from where it was to the new
 * extrapolation: blendBase / blendVelocity / blendAcceleration are the base,
 * velocity and acceleration of the blend, projectedVelocity the reported
 * velocity.
 */

CDeadReckonedVector::~CDeadReckonedVector()
{
}

// Everything cleared; corrections converge within a quarter of a second at
// most.
void CDeadReckonedVector::Reset()
{
	const Vector zero(0.0f, 0.0f, 0.0f);

	basePosition = zero;
	velocity = zero;
	acceleration = zero;
	blendBase = zero;
	blendVelocity = zero;
	blendAcceleration = zero;
	projectedVelocity = zero;
	projectedPosition = zero;
	trackedPosition = zero;
	sampleCount = 0;
	convergeTime = 0.0;
	elapsedTime = 0.0;
	maxCorrectiveConvergeTime = 0.25;
}

// A sample (the newest of three) at a time. The velocity and acceleration of
// the parabola through the three samples are taken at the newest one, unless
// the motion turns by less than 90 degrees, a time step or a step is zero:
// then the line through the last two gives the velocity (no acceleration)
// and the correction takes maxCorrectiveConvergeTime at most. The projection
// then converges to the new extrapolation within the time since the last
// sample: in a straight line for a nearly straight motion (or without a
// parabola), else on the parabola through the sample before, the projection
// now and the extrapolation at the end of the convergence.
void CDeadReckonedVector::AddSample(const Vector& sample, double time)
{
	if (sampleCount == 0)
	{
		samples[0] = samples[1] = samples[2] = sample;
		sampleTimes[0] = sampleTimes[1] = sampleTimes[2] = time;
	}
	else
	{
		if (sampleCount != 1)
		{
			samples[2] = samples[1];
			sampleTimes[2] = sampleTimes[1];
		}
		samples[1] = samples[0];
		samples[0] = sample;
		sampleTimes[1] = sampleTimes[0];
		sampleTimes[0] = time;
	}
	sampleCount++;

	const double dt1 = time - sampleTimes[1];
	const double dt2 = sampleTimes[1] - sampleTimes[2];
	const double dt12 = dt2 + dt1;
	basePosition = samples[0];

	// The time the projection is behind the newest sample.
	double behind = elapsedTime - dt1;
	if (behind < 0.0)
	{
		behind = 0.0;
	}
	const double span = behind + dt1;
	convergeTime = dt1;

	const Vector p0 = samples[0];
	const Vector p1 = samples[1];
	const Vector p2 = samples[2];
	Vector d01 = p1 - p0;
	Vector d21 = p1 - p2;
	const double len01 = d01.magnitude();
	const double len21 = d21.magnitude();

	bool linear = false;
	bool parabola = false;
	if (dt1 == 0.0 || dt2 == 0.0 || len01 == 0.0 || len21 == 0.0)
	{
		linear = true;
	}
	else
	{
		d01 /= static_cast<float>(len01);
		d21 /= static_cast<float>(len21);

		// (A turn by less than 90 degrees takes the line, a NaN the
		// parabola.)
		const double cosine = dot_product(d01, d21);
		if (!(cosine > 0.0))
		{
			if (cosine < -0.996194)
			{
				linear = true;
			}

			// The derivatives at the newest sample.
			const double inv = 1.0 / (dt12 * dt2);
			const double ka = inv * dt1;
			const double kb = 1.0 / dt2 + 1.0 / dt1;
			const double kc = 1.0 / dt12 + 1.0 / dt1;
			velocity = p2 * static_cast<float>(ka) - p1 * static_cast<float>(kb) + p0 * static_cast<float>(kc);

			const double ke = inv + inv;
			const double kf = 2.0 / (dt2 * dt1);
			const double kg = 2.0 / (dt12 * dt1);
			acceleration = p2 * static_cast<float>(ke) - p1 * static_cast<float>(kf) + p0 * static_cast<float>(kg);
			parabola = true;
		}
	}

	if (!parabola)
	{
		velocity = dt1 == 0.0 ? Vector(0.0f, 0.0f, 0.0f) : (p0 - p1) / static_cast<float>(dt1);
		acceleration = Vector(0.0f, 0.0f, 0.0f);
		if (convergeTime > maxCorrectiveConvergeTime)
		{
			convergeTime = maxCorrectiveConvergeTime;
		}
	}

	if (convergeTime > 0.0)
	{
		const Vector old = projectedPosition;
		blendBase = projectedPosition;

		const float converge = static_cast<float>(convergeTime);
		const Vector target = basePosition + velocity * converge + acceleration * 0.5f * converge * converge;

		if (linear)
		{
			blendVelocity = (target - old) / converge;
			blendAcceleration = Vector(0.0f, 0.0f, 0.0f);
		}
		else
		{
			const double a = (1.0 / span) - (1.0 / convergeTime);
			const double s = span + convergeTime;
			const double b = span / (s * convergeTime);
			const double c = convergeTime / (span * s);
			blendVelocity = old * static_cast<float>(a) - p1 * static_cast<float>(c) + target * static_cast<float>(b);

			const double ku = 2.0 / (span * (span + convergeTime));
			const double kv = 2.0 / (span * convergeTime);
			const double kw = 2.0 / ((span + convergeTime) * convergeTime);
			blendAcceleration = p1 * static_cast<float>(ku) - old * static_cast<float>(kv) + target * static_cast<float>(kw);
		}
	}
	elapsedTime = 0.0;
}

// The velocity a time ahead.
Vector CDeadReckonedVector::ProjectVelocity(double time)
{
	return velocity + acceleration * time;
}

double CDeadReckonedVector::ConvergeTime()
{
	return convergeTime;
}

void CDeadReckonedVector::SetMaxCorrectiveConvergeTime(double time)
{
	maxCorrectiveConvergeTime = time;
}

const Vector& CDeadReckonedVector::GetProjectedPosition()
{
	return projectedPosition;
}

// The time since the last sample runs on; the extrapolation from it (the
// reported value while converging: the blend's).
void CDeadReckonedVector::Doit(double time)
{
	elapsedTime += time;
	const double t = elapsedTime;

	if (sampleCount == 0)
	{
		projectedPosition = samples[0] + projectedVelocity * t;
		return;
	}

	const double t2 = t * t;
	trackedPosition = basePosition + velocity * t + acceleration * 0.5f * t2;
	if (!(t < convergeTime))
	{
		projectedPosition = trackedPosition;
		projectedVelocity = velocity + acceleration * t;
		return;
	}
	projectedPosition = blendBase + blendVelocity * t + blendAcceleration * 0.5f * t2;
	projectedVelocity = blendVelocity + blendAcceleration * t;
}
