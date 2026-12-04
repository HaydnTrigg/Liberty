#pragma once

#ifndef FXTURBULENCEFIELD_H
#define FXTURBULENCEFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FxTurbulenceField.h
 *
 * "FxTurbulenceField": every time it is affected, the velocity of a particle
 * moves towards a new random velocity (a random direction, a random speed up
 * to TurbulenceField_Magnitude) by the share seconds *
 * TurbulenceField_Approach * 4 (at most all) of the way.
 * (FxTurbulenceField.cpp)
 */

#define FXKEY_TURBULENCEFIELD_MAGNITUDE	0x1CEAC6D1	// "TurbulenceField_Magnitude"
#define FXKEY_TURBULENCEFIELD_APPROACH	0x1B970B9A	// "TurbulenceField_Approach"

// The node's properties and the turbulence's.
class FxTurbulenceFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FxTurbulenceFieldPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> approach;		// TurbulenceField_Approach (1)
	COMPTR<IAnimatedSingleRamp> magnitude;		// TurbulenceField_Magnitude (10)
};

class FxTurbulenceField : public ImpFxField
{
public:
	// The property set of another turbulence field (a clone's start).
	void copy_from(const FxTurbulenceField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	// Nothing to prepare: the turbulence has no direction.
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override { return GR_OK; }
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FxTurbulenceFieldPropertySet* properties = nullptr;
	float share = 0.0f;				// the part of the way the velocities move this update
	float magnitude = 0.0f;			// TurbulenceField_Magnitude at the age
};

#endif // FXTURBULENCEFIELD_H
