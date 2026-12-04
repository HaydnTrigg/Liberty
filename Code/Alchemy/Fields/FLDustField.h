#pragma once

#ifndef FLDUSTFIELD_H
#define FLDUSTFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FLDustField.h
 *
 * "FLDustField": Freelancer's field that keeps the space dust in a sphere
 * around the field (the camera). Its one property is the sphere's radius,
 * under the key and name of SphereEmitter_MaxRadius (FxSphereEmitter.h).
 * A particle outside the sphere is given up; one inside is given a new age
 * from its place in the sphere: 10 at the front (+z) falling to 0 at the
 * back, and falling to 0 towards the surface in the outer part of the back
 * half. (FLDustField.cpp)
 */

// The node's properties and the radius.
class FLDustFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FLDustFieldPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> radius;			// SphereEmitter_MaxRadius (60.1)
};

class FLDustField : public ImpFxField
{
public:
	// The property set of another dust field (a clone's start).
	void copy_from(const FLDustField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override { return GR_OK; }
	// GR_GENERIC (and the age FLT_MAX) for a particle outside the sphere.
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FLDustFieldPropertySet* properties = nullptr;
	float radius = 0.0f;			// the radius at the age
	float radiusSquared = 0.0f;
};

#endif // FLDUSTFIELD_H
