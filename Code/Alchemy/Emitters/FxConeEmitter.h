#pragma once

#ifndef FXCONEEMITTER_H
#define FXCONEEMITTER_H

#include <math.h>

#include "ALIL/ImpFxEmitter.h"

/*
 * FxConeEmitter.h
 *
 * "FxConeEmitter": particles start in a cone around the emitter's +y axis,
 * ConeEmitter_MinSpread .. MaxSpread degrees off the axis and
 * ConeEmitter_MinRadius .. MaxRadius from the emitter, and fly outwards at
 * Emitter_Pressure. (FxConeEmitter.cpp)
 */

#define FXKEY_CONEEMITTER_MINRADIUS		0x1C73D16B	// "ConeEmitter_MinRadius"
#define FXKEY_CONEEMITTER_MAXRADIUS		0xF636F07F	// "ConeEmitter_MaxRadius"
#define FXKEY_CONEEMITTER_MINSPREAD		0x100E7F55	// "ConeEmitter_MinSpread"
#define FXKEY_CONEEMITTER_MAXSPREAD		0xFA4B5E41	// "ConeEmitter_MaxSpread"

// A random direction of the cone around +y: an azimuth all round, then an
// angle off the axis of minAngle .. minAngle + angleRange (radians). The cube
// emitter sends its particles off the same way.
inline Vector FxConeDirection(float minAngle, float angleRange)
{
	const float azimuth = FxRandom() * (2.0f * PI);
	const float polar = FxRandom() * angleRange + minAngle;

	const double sinPolar = sin(static_cast<double>(polar));
	return Vector(
		static_cast<float>(cos(static_cast<double>(azimuth)) * sinPolar),
		static_cast<float>(cos(static_cast<double>(polar))),
		static_cast<float>(-(sin(static_cast<double>(azimuth)) * sinPolar)));
}

// The emitter's properties and the cone's.
class FxConeEmitterPropertySet : public ImpFxEmitterPropertySet
{
public:
	FxConeEmitterPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> minRadius;		// ConeEmitter_MinRadius (0)
	COMPTR<IAnimatedSingleRamp> maxRadius;		// ConeEmitter_MaxRadius (1)
	COMPTR<IAnimatedSingleRamp> minSpread;		// ConeEmitter_MinSpread: degrees (0)
	COMPTR<IAnimatedSingleRamp> maxSpread;		// ConeEmitter_MaxSpread: degrees (0)
};

class FxConeEmitter : public ImpFxEmitter
{
public:
	// The property set of another cone emitter (a clone's start).
	void copy_from(const FxConeEmitter& other);
	void create_property_set() override;

	GENRESULT emit(float particleAge, const Vector* position, const Vector* velocity) override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	// The cone at the end of the update, then the emission.
	GENRESULT DACOM_API update(float seconds) override;

	FxConeEmitterPropertySet* coneProperties = nullptr;
	float minSpread = 0.0f;			// radians
	float spreadRange = 0.0f;		// MaxSpread - MinSpread, radians
	float minRadius = 0.0f;
	float radiusRange = 0.0f;		// MaxRadius - MinRadius
};

#endif // FXCONEEMITTER_H
