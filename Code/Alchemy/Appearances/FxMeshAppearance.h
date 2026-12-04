#pragma once

#ifndef FXMESHAPPEARANCE_H
#define FXMESHAPPEARANCE_H

#include "Appearances/FxBasicAppearance.h"

/*
 * FxMeshAppearance.h
 *
 * "FxMeshAppearance": a mesh of the game client for each particle (the model
 * fx\misc\<MeshApp_MeshName>.3db), made by the mesh factory the client gives
 * the effect runtime (IFxRuntime::set_mesh_factory) at the particle's place in
 * the world. The appearance moves the mesh with its particle - turned by
 * MeshApp_ParticleTransform over the particle's life when
 * MeshApp_UseParticleTransform is set - and lets the mesh draw itself.
 * (FxMeshAppearance.cpp)
 */

#define FXKEY_MESHAPP_MESHID				0x0B7EE41C	// "MeshApp_MeshId"
#define FXKEY_MESHAPP_MESHNAME				0x18DADCA8	// "MeshApp_MeshName"
#define FXKEY_MESHAPP_USEPARTICLETRANSFORM	0x001FC112	// "MeshApp_UseParticleTransform"
#define FXKEY_MESHAPP_PARTICLETRANSFORM		0xF0004D58	// "MeshApp_ParticleTransform"

class FxMeshAppearance;

struct MeshParticle
{
	MeshParticle* next;
	MeshParticle* prev;
	FxMeshAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
	COMPTR<IFxMesh> mesh;		// destroyed with the particle
};

/*
 * The properties: the appearance's, then the class's own.
 */
class FxMeshAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxMeshAppearancePropertySet();

	GENRESULT DACOM_API get_transform(U32 key, IAnimatedTransform** value) override;
	GENRESULT DACOM_API get_bool(U32 key, bool* value) override;
	GENRESULT DACOM_API set_bool(U32 key, bool value) override;
	GENRESULT DACOM_API get_int(U32 key, int* value) override;
	GENRESULT DACOM_API set_int(U32 key, int value) override;
	GENRESULT DACOM_API get_string(U32 key, const char** value) override;
	GENRESULT DACOM_API set_string(U32 key, const char* value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	int meshId = 0;									// MeshApp_MeshId: handed to the mesh factory
	FxName meshName;								// MeshApp_MeshName ("")
	bool useParticleTransform = false;				// MeshApp_UseParticleTransform
	COMPTR<IAnimatedTransform> particleTransform;	// MeshApp_ParticleTransform
};

class FxMeshAppearance : public ImpFxAppearance
{
public:
	FxMeshAppearance();
	~FxMeshAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxMeshAppearance& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	// The node's transforms, then the meshes moved to their particles.
	GENRESULT DACOM_API update_transform(float seconds, const Transform* parentTransform) override;
	GENRESULT DACOM_API update(float seconds) override;
	// Every mesh renders itself for the camera; the appearance takes no part
	// in the batching of IAlchemy::set_batch_particles.
	GENRESULT DACOM_API draw() override;
	// The sphere around the particles' positions; -1 without particles.
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override;

	// IFxAppearance
	// A new particle and its mesh; without a mesh factory, or when the factory
	// cannot make the mesh, no particle is made. When the class's pool is full
	// the oldest particle of any FxMeshAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;

	// Destroys the particle's mesh and gives the particle back to the pool;
	// returns the one after it.
	MeshParticle* erase_particle(MeshParticle* particle);

	FxParticleChain<MeshParticle> particles;
	int particleCount = 0;
	FxMeshAppearancePropertySet* properties = nullptr;

private:
	// The mesh's transform with MeshApp_UseParticleTransform: the appearance's
	// world, the particle's position and the particle transform at the
	// particle's relative age t.
	Transform particle_transform(const Vector& position, float t) const;
};

#endif // FXMESHAPPEARANCE_H
