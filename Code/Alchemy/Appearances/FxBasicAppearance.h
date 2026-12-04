#pragma once

#ifndef FXBASICAPPEARANCE_H
#define FXBASICAPPEARANCE_H

#include <utility>
#include <vector>

#include "ALIL/ImpFxAppearance.h"

/*
 * FxBasicAppearance.h
 *
 * "FxBasicAppearance": particles drawn as sprites that face the camera. By
 * default a particle is a triangle around its position (BasicApp_TriTexture
 * maps the lower left half of the texture frame onto it, else the triangle is
 * centred in the frame); with BasicApp_QuadTexture it is a quad BasicApp_Size
 * high and BasicApp_Size * BasicApp_HToVAspect wide, turned by
 * BasicApp_Rotate or, with BasicApp_MotionBlur, stretched back along the
 * particle's motion. The vertices are built in view space.
 * (FxBasicAppearance.cpp)
 *
 * The header also holds what the other particle appearances share with it:
 * the BasicApp_* property keys and flag bits, the list the particles are kept
 * in, the texture update, the pass of the fields over the particles and the
 * merging of bounding spheres.
 */

//--------------------------------------------------------------------------//
// The BasicApp_* properties
//--------------------------------------------------------------------------//

#define FXKEY_BASICAPP_TRITEXTURE			0xF863872E	// "BasicApp_TriTexture"
#define FXKEY_BASICAPP_QUADTEXTURE			0xF87B5FD5	// "BasicApp_QuadTexture"
#define FXKEY_BASICAPP_MOTIONBLUR			0xE91467F1	// "BasicApp_MotionBlur"
#define FXKEY_BASICAPP_COLOR				0x048767E8	// "BasicApp_Color"
#define FXKEY_BASICAPP_ALPHA				0x04FC9016	// "BasicApp_Alpha"
#define FXKEY_BASICAPP_SIZE					0xF7C2EBA9	// "BasicApp_Size"
#define FXKEY_BASICAPP_HTOVASPECT			0xE0E97650	// "BasicApp_HToVAspect"
#define FXKEY_BASICAPP_ROTATE				0x05DB630E	// "BasicApp_Rotate"
#define FXKEY_BASICAPP_TEXNAME				0x1BA23359	// "BasicApp_TexName"
#define FXKEY_BASICAPP_BLENDINFO			0x1506EB6C	// "BasicApp_BlendInfo"
#define FXKEY_BASICAPP_USECOMMONTEXFRAME	0xE2F60EEB	// "BasicApp_UseCommonTexFrame"
#define FXKEY_BASICAPP_TEXFRAME				0x015A6F47	// "BasicApp_TexFrame"
#define FXKEY_BASICAPP_COMMONTEXFRAME		0xF52B8DD5	// "BasicApp_CommonTexFrame"
#define FXKEY_BASICAPP_FLIPTEXU				0xF3D52EE4	// "BasicApp_FlipTexU"
#define FXKEY_BASICAPP_FLIPTEXV				0xE8DC7F5E	// "BasicApp_FlipTexV"

// The bits of the BasicApp_* bool properties in an appearance property set's
// flag word (the classes that have them use the same bits).
enum FxBasicAppearanceFlags
{
	BASICAPP_TRITEXTURE			= 0x0001,
	BASICAPP_QUADTEXTURE		= 0x0002,
	BASICAPP_MOTIONBLUR			= 0x0004,
	BASICAPP_USECOMMONTEXFRAME	= 0x0008,
	BASICAPP_FLIPTEXU			= 0x1000,
	BASICAPP_FLIPTEXV			= 0x2000
};

//--------------------------------------------------------------------------//
// What the particle appearances share
//--------------------------------------------------------------------------//

/*
 * The particles of one appearance in the order they were made (newest first
 * when they are put at the front), linked through the particles themselves
 * (next / prev); the particles live in the pool of the appearance class.
 */
template <class Particle>
struct FxParticleChain
{
	void push_back(Particle* particle)
	{
		particle->next = nullptr;
		particle->prev = tail;
		if (tail != nullptr)
		{
			tail->next = particle;
		}
		else
		{
			head = particle;
		}
		tail = particle;
	}

	void push_front(Particle* particle)
	{
		particle->prev = nullptr;
		particle->next = head;
		if (head != nullptr)
		{
			head->prev = particle;
		}
		else
		{
			tail = particle;
		}
		head = particle;
	}

	// Takes the particle out of the chain; returns the one after it.
	Particle* unlink(Particle* particle)
	{
		Particle* following = particle->next;
		Particle* previous = particle->prev;
		if (previous != nullptr)
		{
			previous->next = following;
		}
		else
		{
			head = following;
		}
		if (following != nullptr)
		{
			following->prev = previous;
		}
		else
		{
			tail = previous;
		}
		particle->prev = nullptr;
		particle->next = nullptr;
		return following;
	}

	Particle* head = nullptr;
	Particle* tail = nullptr;
};

// The texture frame with BasicApp_FlipTexU / BasicApp_FlipTexV applied.
inline void FxFlipFrame(ITL_TEXTUREFRAME_IRP& frame, U32 flags)
{
	if (flags & BASICAPP_FLIPTEXU)
	{
		std::swap(frame.u0, frame.u1);
	}
	if (flags & BASICAPP_FLIPTEXV)
	{
		std::swap(frame.v0, frame.v1);
	}
}

// The frame a curve position (0 .. 1) picks from frameCount frames. The float
// is truncated through 64 bits, as the shipped library converts it: with a
// missing texture frameCount is 0 and the product is beyond an int.
inline int FxFrameNumber(U32 frameCount, float position)
{
	return static_cast<int>(static_cast<__int64>(static_cast<float>(frameCount - 1) * position));
}

// An alpha (0 .. 1) in the top byte of a vertex colour.
inline U32 FxAlphaBits(float alpha)
{
	return static_cast<U32>(static_cast<__int64>(alpha * 255.0f)) << 24;
}

// The texture at the start of an appearance's update: the name taken over
// from the property set (the reference made while there is none), then the
// frame: the common frame curve's at the appearance's age when
// BasicApp_UseCommonTexFrame is set, else the texture's own animation.
inline void FxUpdateTexture(ALTexInfo& texture, U32 nameCrc, bool useCommonFrame, IAnimatedSingleRamp* commonFrame,
	float parameter, float age, float seconds)
{
	CRCString name = { "???", nameCrc };
	texture.set_name(&name);
	if (texture.texture == ITL_INVALID_REF_ID)
	{
		texture.create();
	}

	if (useCommonFrame)
	{
		const float position = commonFrame->sample(parameter, age);
		if (texture.frameCount != 1 && texture.texture != ITL_INVALID_REF_ID)
		{
			g_fxTextures->get_texture_ref_frame(texture.texture, FxFrameNumber(texture.frameCount, position), &texture.frame);
		}
	}
	else if (texture.frameCount != 1)
	{
		texture.update(seconds);
	}
}

// The render state an appearance's batch is drawn with: its blend
// (BasicApp_BlendInfo), the texture of the frame and the transform of the
// vertices.
inline void FxSetBatchState(const FxBlendPair& blend, const ITL_TEXTUREFRAME_IRP& frame, const Transform& modelview)
{
	g_fxPipeline->set_render_state(D3DRS_SRCBLEND, blend.source);
	g_fxPipeline->set_render_state(D3DRS_DESTBLEND, blend.destination);
	g_fxPipeline->set_texture_stage_texture(0, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(frame.rp_texture_id)));
	g_fxPipeline->set_modelview(modelview);
}

// Every field attached to the appearance takes its pass over the particles
// the filter admits (prepare, affect of each, end_pass); fields detached from
// their effect are dropped instead.
template <class Particle, class Filter>
void FxApplyFields(IFxAppearance* appearance, std::vector<COMPTR<IFxField>>& fields, Particle* first, Filter admit)
{
	auto field = fields.begin();
	while (field != fields.end())
	{
		if ((*field)->is_detached())
		{
			field = fields.erase(field);
			continue;
		}

		(*field)->prepare(appearance);
		for (Particle* particle = first; particle != nullptr; particle = particle->next)
		{
			if (admit(particle))
			{
				(*field)->affect(&particle->motion, &particle->age);
			}
		}
		(*field)->end_pass();
		++field;
	}
}

template <class Particle>
void FxApplyFields(IFxAppearance* appearance, std::vector<COMPTR<IFxField>>& fields, Particle* first)
{
	FxApplyFields(appearance, fields, first, [](const Particle*) { return true; });
}

//--------------------------------------------------------------------------//
// FxBasicAppearance
//--------------------------------------------------------------------------//

class FxBasicAppearance;

struct BasicParticle
{
	BasicParticle* next;
	BasicParticle* prev;
	FxBasicAppearance* owner;
	FxParticleMotion motion;
	float age;
	float lifeSpan;
	float invLifeSpan;			// 1 / lifeSpan
};

/*
 * The properties: the appearance's, then the BasicApp_* ones. Of
 * BasicApp_TexName only the CRC is kept.
 */
class FxBasicAppearancePropertySet : public ImpFxAppearancePropertySet
{
public:
	FxBasicAppearancePropertySet();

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
	FxBlendPair blend = { D3DBLEND_SRCALPHA, D3DBLEND_INVSRCALPHA };	// BasicApp_BlendInfo
	COMPTR<IRampSingleRamp> alpha;				// BasicApp_Alpha (1)
	COMPTR<IRampColorRamp> color;				// BasicApp_Color (grey 0.8)
	COMPTR<IRampSingleRamp> size;				// BasicApp_Size (1)
	COMPTR<IRampSingleRamp> rotate;				// BasicApp_Rotate (0)
	COMPTR<IRampSingleRamp> texFrame;			// BasicApp_TexFrame (0)
	COMPTR<IAnimatedSingleRamp> commonTexFrame;	// BasicApp_CommonTexFrame (0)
	COMPTR<IRampSingleRamp> aspect;				// BasicApp_HToVAspect (1)
};

class FxBasicAppearance : public ImpFxAppearance
{
public:
	FxBasicAppearance();
	~FxBasicAppearance();

	// The property set and the fields of another appearance (a clone's start).
	void copy_from(const FxBasicAppearance& other);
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
	// FxBasicAppearance makes room.
	GENRESULT DACOM_API emit_particle(const FxParticleMotion* motion, float age, float lifeSpan) override;
	GENRESULT DACOM_API get_particle_count(int* count) override;
	// Four vertices and six indices a particle.
	GENRESULT DACOM_API get_vertex_count(int* count) override;
	GENRESULT DACOM_API get_index_count(int* count) override;

	// Gives the particle back to the pool; returns the one after it.
	BasicParticle* erase_particle(BasicParticle* particle);

	ALTexInfo texInfo;							// BasicApp_TexName
	FxParticleChain<BasicParticle> particles;
	int particleCount = 0;
	FxBasicAppearancePropertySet* properties = nullptr;

private:
	void advance_particles(float seconds);
	float particle_radius(const BasicParticle* particle, float lod) const;
	void fill_quads();
	void fill_triangles();
};

#endif // FXBASICAPPEARANCE_H
