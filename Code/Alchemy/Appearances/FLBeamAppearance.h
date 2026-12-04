#pragma once

#ifndef FLBEAMAPPEARANCE_H
#define FLBEAMAPPEARANCE_H

#include "Appearances/FxRectAppearance.h"

/*
 * FLBeamAppearance.h
 *
 * "FLBeamAppearance", Freelancer's beam: a ribbon through the particles of the
 * appearance, newest first, made of two strips crossed along the camera's x
 * and y axes, RectApp_Width * RectApp_Scale wide. The ribbon starts at an
 * attached "FLBeamField", or at the point the two newest particles' motion
 * leads back to (the place holder, BeamApp_DisablePlaceHolder turns it off).
 * With BasicApp_QuadTexture (the default) each piece of a strip is a fan of
 * four triangles around a centre vertex, else a quad. The vertices are built
 * in the appearance's own space. (FLBeamAppearance.cpp)
 */

#define FXKEY_BEAMAPP_DUPEFIRSTPARTICLE		0xE8B8CDE7	// "BeamApp_DupeFirstParticle"
#define FXKEY_BEAMAPP_DISABLEPLACEHOLDER	0x08508C35	// "BeamApp_DisablePlaceHolder"
#define FXKEY_BEAMAPP_LINEAPPEARANCE		0x1C65B7B9	// "BeamApp_LineAppearance"

// Keys outside the property rows whose names the DLL does not hold: two bools
// the set takes and reads as false (with BasicApp_UseCommonTexFrame) and a
// transform nothing reads.
#define FXKEY_BEAMAPP_UNNAMEDBOOL1			0x03503B61
#define FXKEY_BEAMAPP_UNNAMEDBOOL2			0x0ABE0402
#define FXKEY_BEAMAPP_UNNAMEDTRANSFORM		0x0BA0B3BB

// The bits of the BeamApp_* bool properties in the flag word (next to
// BASICAPP_QUADTEXTURE).
enum FLBeamAppearanceFlags
{
	BEAMAPP_DUPEFIRSTPARTICLE	= 0x0100,	// the start point is added in front of the newest particle instead of replacing it
	BEAMAPP_DISABLEPLACEHOLDER	= 0x0200,	// no start point led back from the two newest particles
	BEAMAPP_LINEAPPEARANCE		= 0x0400	// untextured, as lines
};

class FLBeamAppearance;

struct BeamParticle
{
	BeamParticle* next;			// towards the older particles
	BeamParticle* prev;
	FLBeamAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
};

/*
 * The properties: the appearance's, then the class's own. Of BasicApp_TexName
 * only the CRC is kept. RectApp_Length, BasicApp_CommonTexFrame and the
 * unnamed transform can be read but are not in the rows; the beam draws with
 * none of them.
 */
class FLBeamAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FLBeamAppearancePropertySet();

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

	U32 flags = BASICAPP_QUADTEXTURE;			// FLBeamAppearanceFlags, BASICAPP_QUADTEXTURE
	U32 textureCrc = 0;							// BasicApp_TexName
	FxBlendPair blend = { D3DBLEND_SRCALPHA, D3DBLEND_ONE };	// BasicApp_BlendInfo
	COMPTR<IRampSingleRamp> alpha;				// BasicApp_Alpha (1)
	COMPTR<IRampColorRamp> color;				// BasicApp_Color (grey 0.8)
	COMPTR<IRampSingleRamp> scale;				// RectApp_Scale (1)
	COMPTR<IRampSingleRamp> width;				// RectApp_Width (1)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0)
	COMPTR<IRampSingleRamp> length;				// RectApp_Length (1)
	COMPTR<IAnimatedTransform> unnamedTransform;	// FXKEY_BEAMAPP_UNNAMEDTRANSFORM
};

class FLBeamAppearance : public ImpFxAppearance
{
public:
	FLBeamAppearance();
	~FLBeamAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FLBeamAppearance& other);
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
	// A new particle at the front; when the class's pool is full the oldest
	// particle of any FLBeamAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Five vertices and 24 indices a particle (and the start point's with
	// BeamApp_DupeFirstParticle).
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	BeamParticle* erase_particle(BeamParticle* particle);

	ALTexInfo texture;							// BasicApp_TexName
	FxParticleChain<BeamParticle> particles;	// newest first
	int particleCount = 0;
	bool stripPhase = false;					// flips with every particle, so each particle's section keeps its v
	FLBeamAppearancePropertySet* properties = nullptr;

private:
	void advance_particles(float seconds);
	float particle_radius(const BeamParticle* particle) const;
	void fill_geometry();
	void set_batch_state();
};

#endif // FLBEAMAPPEARANCE_H
