#pragma once

#ifndef FXPARTICLEAPPEARANCE_H
#define FXPARTICLEAPPEARANCE_H

#include "Appearances/FxBasicAppearance.h"

/*
 * FxParticleAppearance.h
 *
 * "FxParticleAppearance": an appearance whose particles are whole effects.
 * Each particle an emitter hands it becomes an effect of the archetype named
 * ParticleApp_LifeName (made by the effect library of the FxRuntime), attached
 * under the appearance and moved to the particle's position every update; the
 * appearance draws nothing itself. With ParticleApp_UseDynamicRotation the
 * effect is turned so that its y axis follows the particle's motion
 * (ParticleApp_SmoothRotation turns it there gradually). When a particle
 * outlives its life span the emitters of its effect are stopped and the effect
 * named ParticleApp_DeathName, if there is one, is made at its last position;
 * the particle goes once both effects have ended. (FxParticleAppearance.cpp)
 */

#define FXKEY_PARTICLEAPP_LIFENAME				0x0EC7A290	// "ParticleApp_LifeName"
#define FXKEY_PARTICLEAPP_DEATHNAME				0x03B76E6C	// "ParticleApp_DeathName"
#define FXKEY_PARTICLEAPP_USEDYNAMICROTATION	0xE34C3C55	// "ParticleApp_UseDynamicRotation"
#define FXKEY_PARTICLEAPP_SMOOTHROTATION		0x049A6DBE	// "ParticleApp_SmoothRotation"

// The bits of the bool properties in the flag word.
enum FxParticleAppearanceFlags
{
	PARTICLEAPP_USEDYNAMICROTATION	= 0x0001,
	PARTICLEAPP_SMOOTHROTATION		= 0x0002
};

class FxParticleAppearance;

struct EffectParticle
{
	EffectParticle(FxParticleAppearance* owner, const FxParticleMotion& motion, float age, float lifeSpan, IFxEffect* lifeEffect);
	// Stops both effects (every node of them).
	~EffectParticle();

	EffectParticle* next = nullptr;
	EffectParticle* prev = nullptr;
	FxParticleAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	Quaternion rotation;				// the effect's turn under ParticleApp_SmoothRotation
	COMPTR<IFxEffect> lifeEffect;		// ParticleApp_LifeName
	COMPTR<IFxEffect> deathEffect;		// ParticleApp_DeathName, once the particle outlived its life span
};

/*
 * The properties: the node's, then the class's own (ParticleApp_LifeName and
 * ParticleApp_DeathName are kept as names; both "" at first).
 */
class FxParticleAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxParticleAppearancePropertySet();

	GENRESULT DACOM_API get_bool(U32 key, bool* value) override;
	GENRESULT DACOM_API set_bool(U32 key, bool value) override;
	GENRESULT DACOM_API get_string(U32 key, const char** value) override;
	GENRESULT DACOM_API set_string(U32 key, const char* value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	FxName lifeName;			// ParticleApp_LifeName
	FxName deathName;			// ParticleApp_DeathName
	U32 flags = 0;				// FxParticleAppearanceFlags
};

class FxParticleAppearance : public ImpFxAppearance
{
public:
	FxParticleAppearance();
	~FxParticleAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxParticleAppearance& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	// Makes the death effects of the particles that outlived their life span,
	// then the node's own transform.
	GENRESULT DACOM_API update_transform(float seconds, const Transform* parentTransform) override;
	GENRESULT DACOM_API update(float seconds) override;
	// The parameter and intensity go on to the particles' effects.
	GENRESULT DACOM_API set_parameter(float value) override;
	GENRESULT DACOM_API set_intensity(float value) override;
	// The bounding spheres of the effects, merged.
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override;

	// IFxAppearance
	// A new particle and its effect; when the class's pool is full the oldest
	// particle of any FxParticleAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	// As shipped: always 0 (the appearance has no vertices to size a batch by).
	GENRESULT DACOM_API get_particle_count(int* count) override
	{
		*count = 0;
		return GR_OK;
	}

	// Stops the particle's effects and gives it back to the pool; returns the
	// one after it.
	EffectParticle* erase_particle(EffectParticle* particle);

	FxParticleChain<EffectParticle> particles;
	FxParticleAppearancePropertySet* properties = nullptr;

private:
	// Moves the particle by seconds of its motion and puts its effect there.
	void place_particle(EffectParticle* particle, float seconds);
};

#endif // FXPARTICLEAPPEARANCE_H
