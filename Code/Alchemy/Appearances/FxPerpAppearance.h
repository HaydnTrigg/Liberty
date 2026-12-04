#pragma once

#ifndef FXPERPAPPEARANCE_H
#define FXPERPAPPEARANCE_H

#include "Appearances/FxRectAppearance.h"

/*
 * FxPerpAppearance.h
 *
 * "FxPerpAppearance": textured squares that stand perpendicular to each
 * particle's direction of motion (a disc of flat sparks, a ring), BasicApp_Size
 * across. Each particle keeps an up direction that is turned every time it is
 * drawn so that the square stays across the motion; seen nearly edge-on the
 * square fades out (RectApp_ViewingAngleFade). The vertices are built in the
 * appearance's own space. (FxPerpAppearance.cpp)
 */

class FxPerpAppearance;

struct PerpParticle
{
	PerpParticle* next;
	PerpParticle* prev;
	FxPerpAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
	Vector up;					// the square's up direction, kept from draw to draw
};

/*
 * The properties: the appearance's, then the class's own. Of BasicApp_TexName
 * only the CRC is kept.
 */
class FxPerpAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxPerpAppearancePropertySet();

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
	FxBlendPair blend = { D3DBLEND_SRCALPHA, D3DBLEND_INVSRCALPHA };	// BasicApp_BlendInfo
	COMPTR<IRampSingleRamp> alpha;				// BasicApp_Alpha (1)
	COMPTR<IRampColorRamp> color;				// BasicApp_Color (0xCCCCCC)
	COMPTR<IRampSingleRamp> size;				// BasicApp_Size (1)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
};

class FxPerpAppearance : public ImpFxAppearance
{
public:
	FxPerpAppearance();
	~FxPerpAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxPerpAppearance& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;
	GENRESULT DACOM_API draw() override;
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override;

	// IFxAppearance
	GENRESULT DACOM_API begin_batch(int vertexCount, int indexCount) override;
	GENRESULT DACOM_API submit_batch() override;
	GENRESULT DACOM_API append_to_batch() override;
	// A new particle; when the class's pool is full the oldest particle of any
	// FxPerpAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Four vertices and six indices a particle.
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	PerpParticle* erase_particle(PerpParticle* particle);

	ALTexInfo texture;							// BasicApp_TexName
	FxParticleChain<PerpParticle> particles;
	int particleCount = 0;
	FxPerpAppearancePropertySet* properties = nullptr;

private:
	void advance_particles(float seconds);
	void fill_geometry();
};

#endif // FXPERPAPPEARANCE_H
