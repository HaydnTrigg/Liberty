#pragma once

#ifndef IMPFXEMITTER_H
#define IMPFXEMITTER_H

#include "ALIL/ImpFxNode.h"

/*
 * ImpFxEmitter.h
 *
 * The base of the emitter classes (FxConeEmitter, FxCubeEmitter,
 * FxSphereEmitter): the emitter properties and the emission loop. update
 * works out how many particles the emitter gives its appearance since the
 * last update; the class's own emit makes the position and velocity of each.
 * (ImpFxEmitter.cpp)
 */

#define FXKEY_EMITTER_LODCURVE				0xFE077E05	// "Emitter_LODCurve"
#define FXKEY_EMITTER_INITIALPARTICLES		0x0F9A9D52	// "Emitter_InitialParticles"
#define FXKEY_EMITTER_FREQUENCY				0x023C350C	// "Emitter_Frequency"
#define FXKEY_EMITTER_MAXPARTICLES			0xF5042852	// "Emitter_MaxParticles"
#define FXKEY_EMITTER_EMITCOUNT				0xE7221F95	// "Emitter_EmitCount"
#define FXKEY_EMITTER_INITLIFESPAN			0x0A635880	// "Emitter_InitLifeSpan"
#define FXKEY_EMITTER_PRESSURE				0x0AB180C5	// "Emitter_Pressure"
#define FXKEY_EMITTER_VELOCITYAPPROACH		0x0681233E	// "Emitter_VelocityApproach"

// The node's properties and the emitter's: the animated ones are ramps of one
// hermite curve over the node's parameter.
class ImpFxEmitterPropertySet : public ImpFxNodePropertySet
{
public:
	ImpFxEmitterPropertySet();

	// The defaults of the constructor again (Emitter_LODCurve stays).
	GENRESULT init(const DACOMDESC* descriptor) override;

	GENRESULT DACOM_API get_int(U32 key, int* value) override;
	GENRESULT DACOM_API set_int(U32 key, int value) override;
	GENRESULT DACOM_API get_ramp_single_ramp(U32 key, IRampSingleRamp** value) override;
	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	// The node's rows, then the emitter's.
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	COMPTR<IAnimatedSingleRamp> frequency;			// Emitter_Frequency: particles a second (100)
	COMPTR<IAnimatedSingleRamp> maxParticles;		// Emitter_MaxParticles (10000)
	COMPTR<IAnimatedSingleRamp> initLifeSpan;		// Emitter_InitLifeSpan: the particles' life span (2)
	COMPTR<IAnimatedSingleRamp> pressure;			// Emitter_Pressure: the particles' initial speed (10)
	COMPTR<IAnimatedSingleRamp> emitCount;			// Emitter_EmitCount: the bursts (0)
	COMPTR<IAnimatedSingleRamp> velocityApproach;	// Emitter_VelocityApproach (0)
	int initialParticles = 0;						// Emitter_InitialParticles
	COMPTR<IRampSingleRamp> lodCurve;				// Emitter_LODCurve (the constant 1)
};

class ImpFxEmitter : public ImpFxNode<IFxEmitter>
{
public:
	BEGIN_DACOM_MAP_INBOUND(ImpFxEmitter)
	DACOM_INTERFACE_ENTRY2(IID_IFxEmitter, IFxEmitter)
	DACOM_INTERFACE_ENTRY2(IID_IFxNode, IFxEmitter)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxEmitter)
	END_DACOM_MAP()

	ImpFxEmitter()
	{
		kindEmitter = 1;
	}

	// The node's property set of another emitter (a clone's start).
	void copy_from(const ImpFxEmitter& other)
	{
		copy_property_set(other);
		properties = other.properties;
	}

	// One particle of the class's shape at the age, from the emitter's
	// position moving at its velocity (both in the appearance's space).
	virtual GENRESULT emit(float age, const Vector* position, const Vector* velocity) = 0;

	// IFxNode
	// The emission of the particles due since the last update.
	GENRESULT DACOM_API update(float seconds) override;
	// The appearance hears of FXNODE_DETACHED (remove_emitter).
	GENRESULT DACOM_API set_flags(U32 value) override;
	int DACOM_API get_class_id() override { return 300; }

	// IFxEmitter
	// The next update emits the initial particles; the appearance hears of
	// the new emitter (add_emitter).
	GENRESULT DACOM_API set_appearance(IFxAppearance* appearance) override;
	GENRESULT DACOM_API reserved(U32 a, U32 b) override { return GR_OK; }

	COMPTR<IFxAppearance> appearance;		// where the particles go
	ImpFxEmitterPropertySet* properties = nullptr;	// the property set (the class's own type)
	Vector lastPosition = Vector(0.0f, 0.0f, 0.0f);	// the emitter's world position at the last update
	float lastTime = 0.0f;					// the age up to which particles were emitted
	float pressure = 0.0f;					// the current Emitter_Pressure
	float particleLifeSpan = 0.0f;			// the current Emitter_InitLifeSpan
	bool needsReset = true;					// set_appearance: the initial particles are due
	Transform toAppearance;					// this node in the appearance's space
	float remainder = 0.0f;					// the fraction of a particle not yet emitted
};

#endif // IMPFXEMITTER_H
