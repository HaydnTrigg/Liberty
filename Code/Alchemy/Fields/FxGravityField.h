#pragma once

#ifndef FXGRAVITYFIELD_H
#define FXGRAVITYFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FxGravityField.h
 *
 * "FxGravityField": the particles fall along the field's -y axis at
 * GravityField_Gravity units a second squared. (FxGravityField.cpp)
 */

#define FXKEY_GRAVITYFIELD_GRAVITY	0xE02B8BD4	// "GravityField_Gravity"

// The node's properties and the gravity.
class FxGravityFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FxGravityFieldPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> gravity;		// GravityField_Gravity (9.8)
};

class FxGravityField : public ImpFxField
{
public:
	// The property set of another gravity field (a clone's start).
	void copy_from(const FxGravityField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	// The pull of this update in the appearance's space.
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override;
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FxGravityFieldPropertySet* properties = nullptr;
	float impulse = 0.0f;							// gravity * seconds of the last update
	Vector localGravity = Vector(0.0f, 0.0f, 0.0f);	// (0, -impulse, 0) in the appearance's space
};

#endif // FXGRAVITYFIELD_H
