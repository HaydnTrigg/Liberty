#pragma once

#ifndef FXSPHEREEMITTER_H
#define FXSPHEREEMITTER_H

#include "ALIL/ImpFxEmitter.h"

/*
 * FxSphereEmitter.h
 *
 * "FxSphereEmitter": particles start in a shell around the emitter,
 * SphereEmitter_MinRadius .. MaxRadius from it, and fly outwards at
 * Emitter_Pressure. FLDustField reads its radius under the key of
 * SphereEmitter_MaxRadius as well. (FxSphereEmitter.cpp)
 */

#define FXKEY_SPHEREEMITTER_MINRADIUS	0xF231FF60	// "SphereEmitter_MinRadius"
#define FXKEY_SPHEREEMITTER_MAXRADIUS	0x1874DE74	// "SphereEmitter_MaxRadius"

// The emitter's properties and the shell's.
class FxSphereEmitterPropertySet : public ImpFxEmitterPropertySet
{
public:
	FxSphereEmitterPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> minRadius;		// SphereEmitter_MinRadius (0)
	COMPTR<IAnimatedSingleRamp> maxRadius;		// SphereEmitter_MaxRadius (1)
};

class FxSphereEmitter : public ImpFxEmitter
{
public:
	// The property set of another sphere emitter (a clone's start).
	void copy_from(const FxSphereEmitter& other);
	void create_property_set() override;

	GENRESULT emit(float particleAge, const Vector* position, const Vector* velocity) override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	// The shell at the end of the update, then the emission.
	GENRESULT DACOM_API update(float seconds) override;

	FxSphereEmitterPropertySet* sphereProperties = nullptr;
	float minRadius = 0.0f;
	float radiusRange = 0.0f;		// MaxRadius - MinRadius
};

#endif // FXSPHEREEMITTER_H
