#pragma once

#ifndef FXRADIALFIELD_H
#define FXRADIALFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FxRadialField.h
 *
 * "FxRadialField": a force along the line through the field's centre. The
 * velocity of every particle moves towards its offset from the centre times
 * RadialField_Magnitude and RadialField_Attenuation (a ramp over the distance
 * as a part of RadialField_Radius, at its end value beyond the radius), each
 * update by the share
 * seconds * RadialField_Approach * 4 (at most all) of the way: a positive
 * magnitude drives the particles outwards, a negative one draws them in.
 * (FxRadialField.cpp)
 */

#define FXKEY_RADIALFIELD_RADIUS		0xFF28F620	// "RadialField_Radius"
#define FXKEY_RADIALFIELD_ATTENUATION	0x1A433168	// "RadialField_Attenuation"
#define FXKEY_RADIALFIELD_MAGNITUDE		0x0064B3B9	// "RadialField_Magnitude"
#define FXKEY_RADIALFIELD_APPROACH		0xF3CF5EA5	// "RadialField_Approach"

// The node's properties and the force's.
class FxRadialFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FxRadialFieldPropertySet();

	GENRESULT DACOM_API get_ramp_single_ramp(U32 key, IRampSingleRamp** value) override;
	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> magnitude;		// RadialField_Magnitude (10)
	COMPTR<IAnimatedSingleRamp> approach;		// RadialField_Approach (0.3)
	COMPTR<IAnimatedSingleRamp> radius;			// RadialField_Radius (50)
	COMPTR<IRampSingleRamp> attenuation;		// RadialField_Attenuation (1 falling to 0.001)
};

class FxRadialField : public ImpFxField
{
public:
	// The property set of another radial field (a clone's start).
	void copy_from(const FxRadialField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	// The centre in the appearance's space.
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override;
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FxRadialFieldPropertySet* properties = nullptr;
	float negMagnitude = 0.0f;					// -RadialField_Magnitude at the age
	float blend = 0.0f;							// the part of the way the velocities move this update
	float invRadius = 0.0f;						// 1 / RadialField_Radius at the age
	Vector center = Vector(0.0f, 0.0f, 0.0f);	// the field's centre in the appearance's space
};

#endif // FXRADIALFIELD_H
