#pragma once

#ifndef FXRECTAPPEARANCE_H
#define FXRECTAPPEARANCE_H

#include "Appearances/FxBasicAppearance.h"

/*
 * FxRectAppearance.h
 *
 * "FxRectAppearance": textured quads stretched along each particle's motion
 * (RectApp_Length) and turned about that axis to face the camera
 * (RectApp_Width), both scaled by RectApp_Scale. The quad starts at the
 * particle or is centred on it (RectApp_CenterOnPos), is lengthened by the
 * particle's speed (BasicApp_MotionBlur) and fades out when it is seen end-on
 * (RectApp_ViewingAngleFade). The vertices are built in the appearance's own
 * space. (FxRectAppearance.cpp)
 */

#define FXKEY_RECTAPP_CENTERONPOS		0xFB7958C1	// "RectApp_CenterOnPos"
#define FXKEY_RECTAPP_VIEWINGANGLEFADE	0xF9FEBF0D	// "RectApp_ViewingAngleFade"
#define FXKEY_RECTAPP_SCALE				0xFBA203B8	// "RectApp_Scale"
#define FXKEY_RECTAPP_LENGTH			0xE48DDAE2	// "RectApp_Length"
#define FXKEY_RECTAPP_WIDTH				0x1266735F	// "RectApp_Width"

// The bits of the RectApp_* bool properties in the flag word (next to the
// FxBasicAppearanceFlags of the BasicApp_* ones).
enum FxRectAppearanceFlags
{
	RECTAPP_CENTERONPOS			= 0x0001,
	RECTAPP_VIEWINGANGLEFADE	= 0x0010
};

// The fade of a quad seen nearly edge-on (RectApp_ViewingAngleFade): from
// cos 30 degrees on the alpha falls with the square of the distance to
// cos 10 degrees, where the quad is no longer drawn.
#define FXRECTAPP_FADE_START	0.86602539f
#define FXRECTAPP_FADE_END		0.98480773f
#define FXRECTAPP_FADE_SCALE	8.4187593f		// 1 / (FADE_END - FADE_START)

class FxRectAppearance;

struct RectParticle
{
	RectParticle* next;
	RectParticle* prev;
	FxRectAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
};

/*
 * The properties: the appearance's, then the class's own. Of BasicApp_TexName
 * only the CRC is kept.
 */
class FxRectAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxRectAppearancePropertySet();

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
	COMPTR<IRampSingleRamp> scale;				// RectApp_Scale (1)
	COMPTR<IRampSingleRamp> length;				// RectApp_Length (1)
	COMPTR<IRampSingleRamp> width;				// RectApp_Width (1)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
};

class FxRectAppearance : public ImpFxAppearance
{
public:
	FxRectAppearance();
	~FxRectAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxRectAppearance& other);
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
	// FxRectAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Four vertices and six indices a particle.
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	RectParticle* erase_particle(RectParticle* particle);

	ALTexInfo texture;							// BasicApp_TexName
	FxParticleChain<RectParticle> particles;
	int particleCount = 0;
	FxRectAppearancePropertySet* rectProperties = nullptr;

private:
	void advance_particles(float seconds);
	float particle_size(float t) const;
	void fill_geometry();
};

#endif // FXRECTAPPEARANCE_H
