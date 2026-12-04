#pragma once

#ifndef FXCUBEEMITTER_H
#define FXCUBEEMITTER_H

#include "Emitters/FxConeEmitter.h"

/*
 * FxCubeEmitter.h
 *
 * "FxCubeEmitter": particles start at a random point of a box around the
 * emitter that reaches CubeEmitter_Width, Height and Depth from it along x, y
 * and z (twice as wide, high and deep), and fly off at
 * Emitter_Pressure into a random direction of a cone around the emitter's +y
 * axis, CubeEmitter_MinSpread .. MaxSpread degrees off the axis.
 * (FxCubeEmitter.cpp)
 */

#define FXKEY_CUBEEMITTER_WIDTH			0xFD22A11C	// "CubeEmitter_Width"
#define FXKEY_CUBEEMITTER_HEIGHT		0xEFB0F8CF	// "CubeEmitter_Height"
#define FXKEY_CUBEEMITTER_DEPTH			0x14B74EB2	// "CubeEmitter_Depth"
#define FXKEY_CUBEEMITTER_MINSPREAD		0xE282006B	// "CubeEmitter_MinSpread"
#define FXKEY_CUBEEMITTER_MAXSPREAD		0x08C7217F	// "CubeEmitter_MaxSpread"

// The emitter's properties and the box's.
class FxCubeEmitterPropertySet : public ImpFxEmitterPropertySet
{
public:
	FxCubeEmitterPropertySet();

	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> width;			// CubeEmitter_Width (5)
	COMPTR<IAnimatedSingleRamp> height;			// CubeEmitter_Height (5)
	COMPTR<IAnimatedSingleRamp> depth;			// CubeEmitter_Depth (5)
	COMPTR<IAnimatedSingleRamp> minSpread;		// CubeEmitter_MinSpread: degrees (0)
	COMPTR<IAnimatedSingleRamp> maxSpread;		// CubeEmitter_MaxSpread: degrees (15)
};

class FxCubeEmitter : public ImpFxEmitter
{
public:
	// The property set of another cube emitter (a clone's start).
	void copy_from(const FxCubeEmitter& other);
	void create_property_set() override;

	GENRESULT emit(float particleAge, const Vector* position, const Vector* velocity) override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	// The box at the end of the update, then the emission.
	GENRESULT DACOM_API update(float seconds) override;

	FxCubeEmitterPropertySet* cubeProperties = nullptr;
	float minAngle = 0.0f;			// radians
	float angleRange = 0.0f;		// MaxSpread - MinSpread, radians
	float width = 0.0f;
	float height = 0.0f;
	float depth = 0.0f;
};

#endif // FXCUBEEMITTER_H
