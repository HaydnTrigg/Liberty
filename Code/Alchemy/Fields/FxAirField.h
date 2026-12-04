#pragma once

#ifndef FXAIRFIELD_H
#define FXAIRFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FxAirField.h
 *
 * "FxAirField": a wind. The velocity of every particle moves towards
 * AirField_Magnitude along the field's +y axis, each update by the share
 * seconds * AirField_Approach * 4 (at most all) of the way. (FxAirField.cpp)
 */

#define FXKEY_AIRFIELD_MAGNITUDE	0xE5E3524C	// "AirField_Magnitude"
#define FXKEY_AIRFIELD_APPROACH		0x10423CEB	// "AirField_Approach"

// The node's properties and the wind's.
class FxAirFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FxAirFieldPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> approach;		// AirField_Approach (1)
	COMPTR<IAnimatedSingleRamp> magnitude;		// AirField_Magnitude: units a second (1)
};

class FxAirField : public ImpFxField
{
public:
	// The property set and the wind of another air field (a clone's start).
	void copy_from(const FxAirField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	// The wind in the appearance's space.
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override;
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FxAirFieldPropertySet* properties = nullptr;
	float magnitude = 0.0f;					// AirField_Magnitude at the age
	float share = 0.0f;						// the part of the way the velocities move this update
	Vector target = Vector(0.0f, 0.0f, 0.0f);	// the wind in the appearance's space
};

#endif // FXAIRFIELD_H
