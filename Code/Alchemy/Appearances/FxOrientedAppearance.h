#pragma once

#ifndef FXORIENTEDAPPEARANCE_H
#define FXORIENTEDAPPEARANCE_H

#include "Appearances/FxRectAppearance.h"
#include "Appearances/FxMeshAppearance.h"

/*
 * FxOrientedAppearance.h
 *
 * "FxOrientedAppearance": one textured quad a particle, lying in the plane of
 * the particle transform (MeshApp_ParticleTransform, sampled over the
 * particle's life; its translation moves the quad off the particle).
 * OrientedApp_Width runs along the transform's x axis, OrientedApp_Height
 * along its y axis, both scaled by RectApp_Scale; RectApp_ViewingAngleFade
 * fades quads seen edge-on. The vertices are built in the appearance's own
 * space. (FxOrientedAppearance.cpp)
 */

#define FXKEY_ORIENTEDAPP_HEIGHT	0xF267B8E1	// "OrientedApp_Height"
#define FXKEY_ORIENTEDAPP_WIDTH		0xFA03992F	// "OrientedApp_Width"

class FxOrientedAppearance;

struct OrientedParticle
{
	OrientedParticle* next;
	OrientedParticle* prev;
	FxOrientedAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
};

/*
 * The properties: the appearance's, then the class's own. Of BasicApp_TexName
 * only the CRC is kept.
 */
class FxOrientedAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxOrientedAppearancePropertySet();

	GENRESULT DACOM_API get_transform(U32 key, IAnimatedTransform** value) override;
	GENRESULT DACOM_API get_bool(U32 key, bool* value) override;
	GENRESULT DACOM_API set_bool(U32 key, bool value) override;
	GENRESULT DACOM_API get_blend(U32 key, FxBlendPair* value) override;
	GENRESULT DACOM_API set_blend(U32 key, const FxBlendPair* value) override;
	GENRESULT DACOM_API get_string(U32 key, const char** value) override;
	GENRESULT DACOM_API set_string(U32 key, const char* value) override;
	GENRESULT DACOM_API get_ramp_color_ramp(U32 key, IRampColorRamp** value) override;
	GENRESULT DACOM_API get_ramp_single_ramp(U32 key, IRampSingleRamp** value) override;
	GENRESULT DACOM_API get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value) override;
	GENRESULT DACOM_API enumerate(ENUMPROC callback, void* context) override;

	U32 flags = 0;								// FxRectAppearanceFlags, FxBasicAppearanceFlags
	U32 textureCrc = 0;							// BasicApp_TexName
	FxBlendPair blend = { D3DBLEND_SRCALPHA, D3DBLEND_ONE };	// BasicApp_BlendInfo
	COMPTR<IRampSingleRamp> alpha;				// BasicApp_Alpha (1)
	COMPTR<IRampColorRamp> color;				// BasicApp_Color (0xCCCCCC)
	COMPTR<IRampSingleRamp> scale;				// RectApp_Scale (1)
	COMPTR<IRampSingleRamp> height;				// OrientedApp_Height (1)
	COMPTR<IRampSingleRamp> width;				// OrientedApp_Width (1)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
	COMPTR<IAnimatedTransform> particleTransform;	// MeshApp_ParticleTransform
};

class FxOrientedAppearance : public ImpFxAppearance
{
public:
	FxOrientedAppearance();
	~FxOrientedAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxOrientedAppearance& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;
	// Draws the quads at once: the appearance does not take part in the
	// batching of IAlchemy::set_batch_particles.
	GENRESULT DACOM_API draw() override;
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override;

	// IFxAppearance
	// A new particle; when the class's pool is full the oldest particle of any
	// FxOrientedAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Four vertices and six indices a particle.
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	OrientedParticle* erase_particle(OrientedParticle* particle);

	ALTexInfo texture;							// BasicApp_TexName
	FxParticleChain<OrientedParticle> particles;
	int particleCount = 0;
	FxOrientedAppearancePropertySet* properties = nullptr;

private:
	void advance_particles(float seconds);
	float particle_radius(const OrientedParticle* particle, float lod) const;
	void fill_geometry();
};

#endif // FXORIENTEDAPPEARANCE_H
