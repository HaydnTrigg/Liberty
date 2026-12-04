#pragma once

#ifndef FXCOLLIDEFIELD_H
#define FXCOLLIDEFIELD_H

#include "ALIL/ImpFxField.h"

/*
 * FxCollideField.h
 *
 * "FxCollideField": a plane the particles bounce off, the field's xz plane
 * (its normal the field's +y axis), unbounded: CollideField_Width and Height
 * are properties but the field does not use them. A particle is kept 5 units
 * off the plane; its speed after the bounce is CollideField_Reflectivity
 * times the speed before. (FxCollideField.cpp)
 */

#define FXKEY_COLLIDEFIELD_REFLECTIVITY	0xF2468210	// "CollideField_Reflectivity"
#define FXKEY_COLLIDEFIELD_WIDTH		0x138BDB51	// "CollideField_Width"
#define FXKEY_COLLIDEFIELD_HEIGHT		0x11336C98	// "CollideField_Height"

// Second keys the property set answers for the same three curves (the names
// they hash are not known; no property row lists them).
#define FXKEY_COLLIDEFIELD_REFLECTIVITY_ALIAS	0xE462B789
#define FXKEY_COLLIDEFIELD_WIDTH_ALIAS			0x061AAF28
#define FXKEY_COLLIDEFIELD_HEIGHT_ALIAS			0x16FF3474

// The node's properties and the plane's.
class FxCollideFieldPropertySet : public ImpFxNodePropertySet
{
public:
	FxCollideFieldPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> reflectivity;	// CollideField_Reflectivity (0.7)
	COMPTR<IAnimatedSingleRamp> width;			// CollideField_Width (10)
	COMPTR<IAnimatedSingleRamp> height;			// CollideField_Height (10)
};

class FxCollideField : public ImpFxField
{
public:
	// The property set of another collide field (a clone's start).
	void copy_from(const FxCollideField& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;

	// IFxField
	// The plane in the appearance's space.
	GENRESULT DACOM_API prepare(IFxAppearance* appearance) override;
	GENRESULT DACOM_API affect(FxParticleMotion* particle, float* particleAge) override;

	FxCollideFieldPropertySet* properties = nullptr;
	float reflectivity = 0.0f;					// CollideField_Reflectivity at the age
	float lastSeconds = 0.0f;					// the length of the last update
	Vector normal = Vector(0.0f, 0.0f, 0.0f);	// the plane's normal (unit length)
	Vector point = Vector(0.0f, 0.0f, 0.0f);	// a point of the plane
	Vector offset = Vector(0.0f, 0.0f, 0.0f);	// normal * 5: the particles' distance from the plane
};

#endif // FXCOLLIDEFIELD_H
