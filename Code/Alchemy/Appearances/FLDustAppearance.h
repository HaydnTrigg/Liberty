#pragma once

#ifndef FLDUSTAPPEARANCE_H
#define FLDUSTAPPEARANCE_H

#include "Appearances/FxBasicAppearance.h"

/*
 * FLDustAppearance.h
 *
 * "FLDustAppearance", Freelancer's space dust: a streak for each particle,
 * drawn in view space from where the camera saw the particle at the last draw
 * to where it sees it now, so the dust streaks while the camera moves. The
 * streaks fade out at high camera speeds and at sudden changes of speed.
 * (FLDustAppearance.cpp)
 */

class FLDustAppearance;

struct DustParticle
{
	DustParticle* next;
	DustParticle* prev;
	FLDustAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
	Vector viewPosition;		// the position in view space at the last draw
};

/*
 * The properties: the appearance's, then the BasicApp_* ones the dust uses.
 * Of BasicApp_TexName only the CRC is kept.
 */
class FLDustAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FLDustAppearancePropertySet();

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

	U32 flags = 0;								// FxBasicAppearanceFlags
	U32 textureCrc = 0;							// BasicApp_TexName
	FxBlendPair blend = { D3DBLEND_SRCALPHA, D3DBLEND_ONE };	// BasicApp_BlendInfo
	COMPTR<IRampSingleRamp> alpha;				// BasicApp_Alpha (1)
	COMPTR<IRampColorRamp> color;				// BasicApp_Color (0xCCCCCC)
	COMPTR<IRampSingleRamp> size;				// BasicApp_Size (1)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0; not drawn with)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
};

class FLDustAppearance : public ImpFxAppearance
{
public:
	FLDustAppearance();
	~FLDustAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FLDustAppearance& other);
	void create_property_set() override;

	// IFxNode
	GENRESULT DACOM_API clone(IFxNode** copy) override;
	GENRESULT DACOM_API update(float seconds) override;
	// Draws the streaks at once: the appearance does not take part in the
	// batching of IAlchemy::set_batch_particles.
	GENRESULT DACOM_API draw() override;
	GENRESULT DACOM_API get_bounding_sphere(FxSphere* sphere) override;

	// IFxAppearance
	// A new particle, seen where the last draw's view puts it; when the
	// class's pool is full the oldest particle of any FLDustAppearance makes
	// room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Four vertices and six indices a particle.
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	DustParticle* erase_particle(DustParticle* particle);

	ALTexInfo texture;							// BasicApp_TexName
	FxParticleChain<DustParticle> particles;
	int particleCount = 0;
	FLDustAppearancePropertySet* properties = nullptr;
	Transform viewWorld;						// view * world of the last draw
	float frameSeconds = 0.05f;					// the time step of the last update
	Vector previousCamera = Vector(0.0f, 0.0f, 0.0f);	// the camera position of the last draw
	float previousTravel = 0.0f;				// the camera's travel between the last two draws

private:
	void advance_particles(float seconds);
	float particle_radius(const DustParticle* particle) const;
	// The alpha factor of the camera's travel since the last draw.
	float travel_fade(float travel) const;
	void fill_geometry(float fade);
};

#endif // FLDUSTAPPEARANCE_H
