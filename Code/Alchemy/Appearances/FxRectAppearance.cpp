#include "Appearances/FxRectAppearance.h"

#include <float.h>
#include <math.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FxRectAppearance.cpp
 *
 * The "FxRectAppearance" class (FxRectAppearance.h).
 */

// The particles of every FxRectAppearance, and the batch their quads are
// written into.
static FxPool g_rectPool;
static ALDrawContext g_rectBatch;

// The time a motion blurred quad reaches ahead along the particle's motion.
static const float FXRECTAPP_BLUR_TIME = 0.03333f;

static const FxPropertyRow g_rectAppearanceRows[] =
{
	{ "Appearance_LODCurve",		FXKEY_BASICAPP_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	100.0f },
	{ "BasicApp_MotionBlur",		FXKEY_BASICAPP_MOTIONBLUR,			FXPROP_BOOL,					0.0f,	0.0f },
	{ "RectApp_CenterOnPos",		FXKEY_RECTAPP_CENTERONPOS,			FXPROP_BOOL,					0.0f,	0.0f },
	{ "RectApp_ViewingAngleFade",	FXKEY_RECTAPP_VIEWINGANGLEFADE,		FXPROP_BOOL,					0.0f,	0.0f },
	{ "BasicApp_Color",				FXKEY_BASICAPP_COLOR,				FXPROP_RAMP_COLOR_RAMP,			0.0f,	1.0f },
	{ "BasicApp_Alpha",				FXKEY_BASICAPP_ALPHA,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	1.0f },
	{ "RectApp_Scale",				FXKEY_RECTAPP_SCALE,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
	{ "RectApp_Length",				FXKEY_RECTAPP_LENGTH,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
	{ "RectApp_Width",				FXKEY_RECTAPP_WIDTH,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
	{ "BasicApp_TexName",			FXKEY_BASICAPP_TEXNAME,				FXPROP_STRING,					0.0f,	0.0f },
	{ "BasicApp_BlendInfo",			FXKEY_BASICAPP_BLENDINFO,			FXPROP_BLEND,					0.0f,	0.0f },
	{ "BasicApp_UseCommonTexFrame",	FXKEY_BASICAPP_USECOMMONTEXFRAME,	FXPROP_BOOL,					0.0f,	0.0f },
	{ "BasicApp_TexFrame",			FXKEY_BASICAPP_TEXFRAME,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	1.0f },
	{ "BasicApp_CommonTexFrame",	FXKEY_BASICAPP_COMMONTEXFRAME,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	1.0f },
	{ "BasicApp_FlipTexU",			FXKEY_BASICAPP_FLIPTEXU,			FXPROP_BOOL,					0.0f,	0.0f },
	{ "BasicApp_FlipTexV",			FXKEY_BASICAPP_FLIPTEXV,			FXPROP_BOOL,					0.0f,	0.0f },
	{ nullptr,						0,									0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxRectAppearancePropertySet::FxRectAppearancePropertySet()
{
	CreateRampColorRamp(0xCCCCCC, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, scale);
	CreateRampSingleRamp(1.0f, length);
	CreateRampSingleRamp(1.0f, width);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);
}

GENRESULT FxRectAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_rectAppearanceRows, callback, context);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 RectFlagOf(U32 key)
{
	switch (key)
	{
	case FXKEY_RECTAPP_CENTERONPOS:
		return RECTAPP_CENTERONPOS;
	case FXKEY_BASICAPP_MOTIONBLUR:
		return BASICAPP_MOTIONBLUR;
	case FXKEY_RECTAPP_VIEWINGANGLEFADE:
		return RECTAPP_VIEWINGANGLEFADE;
	case FXKEY_BASICAPP_USECOMMONTEXFRAME:
		return BASICAPP_USECOMMONTEXFRAME;
	case FXKEY_BASICAPP_FLIPTEXU:
		return BASICAPP_FLIPTEXU;
	case FXKEY_BASICAPP_FLIPTEXV:
		return BASICAPP_FLIPTEXV;
	}
	return 0;
}

GENRESULT FxRectAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = RectFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = RectFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	if (value)
	{
		flags |= bit;
	}
	else
	{
		flags &= ~bit;
	}
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxRectAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FxRectAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_BASICAPP_ALPHA:
		*value = alpha;
		break;
	case FXKEY_RECTAPP_SCALE:
		*value = scale;
		break;
	case FXKEY_RECTAPP_LENGTH:
		*value = length;
		break;
	case FXKEY_RECTAPP_WIDTH:
		*value = width;
		break;
	case FXKEY_BASICAPP_TEXFRAME:
		*value = texFrame;
		break;
	default:
		return ImpFxAppearancePropertySet::get_ramp_single_ramp(key, value);
	}
	(*value)->AddRef();
	return GR_OK;
}

GENRESULT FxRectAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	if (key != FXKEY_BASICAPP_COMMONTEXFRAME)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = commonTexFrame;
	commonTexFrame->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The appearance
//--------------------------------------------------------------------------//

FxRectAppearance::FxRectAppearance()
{
}

FxRectAppearance::~FxRectAppearance()
{
	RectParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxRectAppearance::copy_from(const FxRectAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	rectProperties = other.rectProperties;
}

GENRESULT FxRectAppearance::clone(IFxNode** copy)
{
	DAComponent<FxRectAppearance>* node = new DAComponent<FxRectAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxRectAppearance::create_property_set()
{
	DAComponent<FxRectAppearancePropertySet>* set = new DAComponent<FxRectAppearancePropertySet>;
	propertySet = set;
	set->Release();
	rectProperties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FxRectAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_rectPool.free_count() == 0)
	{
		RectParticle* oldest = static_cast<RectParticle*>(g_rectPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	RectParticle* particle = new (g_rectPool.alloc()) RectParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_back(particle);
	return GR_OK;
}

RectParticle* FxRectAppearance::erase_particle(RectParticle* particle)
{
	RectParticle* following = particles.unlink(particle);
	particleCount--;
	g_rectPool.free(particle);
	return following;
}

GENRESULT FxRectAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FxRectAppearance::get_vertex_count(int* count)
{
	*count = 4 * particleCount;
	return GR_OK;
}

GENRESULT FxRectAppearance::get_index_count(int* count)
{
	*count = 6 * particleCount;
	return GR_OK;
}

// The unscaled size of a particle at a point of its life: the larger of its
// length and width.
float FxRectAppearance::particle_size(float t) const
{
	const float length = rectProperties->length->sample(parameter, t);
	const float width = rectProperties->width->sample(parameter, t);
	return length > width ? length : width;
}

GENRESULT FxRectAppearance::get_bounding_sphere(FxSphere* sphere)
{
	RectParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	// The first particle, then the last one, then the ones in between.
	const float lod = rectProperties->lodCurve->sample(parameter, intensity);
	const float firstT = first->invLifeSpan * first->age;
	sphere->center = first->motion.position;
	sphere->radius = particle_size(firstT) * (rectProperties->scale->sample(parameter, firstT) * lod);

	RectParticle* last = particles.tail;
	if (first != last)
	{
		const float lastT = last->invLifeSpan * last->age;
		FxGrowSphere(*sphere, FxSphere(last->motion.position, particle_size(lastT) * (rectProperties->scale->sample(parameter, lastT) * lod)));
		for (RectParticle* particle = first->next; particle != last; particle = particle->next)
		{
			const float t = particle->invLifeSpan * particle->age;
			const float scale = rectProperties->scale->sample(parameter, t) * lod;
			FxGrowSphere(*sphere, FxSphere(particle->motion.position, particle_size(t) * scale));
		}
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FxRectAppearance::advance_particles(float seconds)
{
	RectParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle->age += seconds;
		if (particle->age > particle->lifeSpan)
		{
			particle = erase_particle(particle);
		}
		else
		{
			particle->motion.position += particle->motion.velocity * seconds;
			particle = particle->next;
		}
	}
}

GENRESULT FxRectAppearance::update(float seconds)
{
	g_rectBatch.triangleCount = 0;
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	FxUpdateTexture(texture, rectProperties->textureCrc, (rectProperties->flags & BASICAPP_USECOMMONTEXFRAME) != 0,
		rectProperties->commonTexFrame, parameter, age, seconds);
	FxApplyFields(this, fields, particles.head);
	advance_particles(seconds);
	return GR_OK;
}

/*
 * The quads of the particles, in the appearance's own space: from the base
 * (the particle, or half the length behind it) along the direction of motion,
 * as wide as RectApp_Width across that direction as the camera sees it.
 */
void FxRectAppearance::fill_geometry()
{
	g_fxStatistics.rectFills++;

	const U32 propertyFlags = rectProperties->flags;
	const bool perParticleFrame = texture.frameCount != 1 && (propertyFlags & BASICAPP_USECOMMONTEXFRAME) == 0;
	const bool motionBlur = (propertyFlags & BASICAPP_MOTIONBLUR) != 0;
	const bool centred = (propertyFlags & RECTAPP_CENTERONPOS) != 0;
	const bool angleFade = (propertyFlags & RECTAPP_VIEWINGANGLEFADE) != 0;

	// The camera in the appearance's own space.
	float w;
	const Transform toLocal = world.get_general_inverse(w);
	int shownFrame = -1;
	ITL_TEXTUREFRAME_IRP frame = texture.frame;
	FxFlipFrame(frame, propertyFlags);
	const Vector camera = toLocal.rotate_translate(g_fxCamera->get_position());

	const float lod = rectProperties->lodCurve->sample(parameter, intensity);
	for (RectParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const float t = particle->invLifeSpan * particle->age;
		float alpha = rectProperties->alpha->sample(parameter, t);
		const float scale = rectProperties->scale->sample(parameter, t) * lod;
		const float length = rectProperties->length->sample(parameter, t) * scale;
		const float halfWidth = rectProperties->width->sample(parameter, t) * scale * 0.5f;
		if (length <= 0.000001f || halfWidth <= 0.000001f || alpha <= 0.0001f)
		{
			continue;
		}

		const Vector position = particle->motion.position;
		Vector direction = particle->motion.velocity;
		const float speed = fast_length(direction);
		if (speed <= 0.000001f)
		{
			direction.set(0.0f, 1.0f, 0.0f);
		}
		else
		{
			direction.scale_by_reciprocal(speed);
		}

		Vector toEye = position - camera;
		if (angleFade)
		{
			const float eyeDistance = fast_length(toEye);
			if (eyeDistance <= 0.000001f)
			{
				toEye.set(0.0f, 1.0f, 0.0f);
			}
			else
			{
				toEye.scale_by_reciprocal(eyeDistance);
			}

			const float alignment = static_cast<float>(fabs(dot_product(toEye, direction)));
			if (alignment > FXRECTAPP_FADE_END)
			{
				continue;
			}
			if (alignment > FXRECTAPP_FADE_START)
			{
				const float fade = (FXRECTAPP_FADE_END - alignment) * FXRECTAPP_FADE_SCALE;
				alpha *= fade;
				alpha *= fade;
			}
			if (alpha <= 0.0001f)
			{
				continue;
			}
		}

		const U32 color = FxAlphaBits(alpha) | rectProperties->color->sample_packed(parameter, t);
		if (perParticleFrame)
		{
			const int frameNumber = FxFrameNumber(texture.frameCount, rectProperties->texFrame->sample(parameter, t));
			if (frameNumber != shownFrame)
			{
				shownFrame = frameNumber;
				texture.get_frame(shownFrame, &frame);
				FxFlipFrame(frame, rectProperties->flags);
			}
		}

		const float reach = motionBlur ? speed * FXRECTAPP_BLUR_TIME + length : length;
		Vector base;
		Vector tip;
		if (centred)
		{
			const Vector offset = direction * (reach * 0.5f);
			base = position - offset;
			tip = offset + position;
		}
		else
		{
			base = position;
			tip = direction * reach + position;
		}

		// Across the direction as seen from the camera, half the width long.
		Vector side = cross_product(direction, toEye);
		const float sideLength = fast_length(side);
		if (sideLength <= 0.000001f)
		{
			continue;
		}
		side *= halfWidth / sideLength;

		// The corners are written last to first.
		const U16 d = g_rectBatch.add_vertex(tip.x - side.x, tip.y - side.y, tip.z - side.z, color, frame.u1, frame.v0);
		const U16 c = g_rectBatch.add_vertex(side.x + tip.x, side.y + tip.y, side.z + tip.z, color, frame.u0, frame.v0);
		const U16 b = g_rectBatch.add_vertex(base.x - side.x, base.y - side.y, base.z - side.z, color, frame.u1, frame.v1);
		const U16 a = g_rectBatch.add_vertex(base.x + side.x, base.y + side.y, base.z + side.z, color, frame.u0, frame.v1);
		g_rectBatch.add_quad(a, b, c, d);
	}
}

GENRESULT FxRectAppearance::begin_batch(int vertexCount, int indexCount)
{
	return g_rectBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount) ? GR_OK : GR_GENERIC;
}

GENRESULT FxRectAppearance::append_to_batch()
{
	fill_geometry();
	return GR_OK;
}

GENRESULT FxRectAppearance::submit_batch()
{
	if (g_rectBatch.End() != 0)
	{
		g_fxStatistics.batches++;
		FxSetBatchState(rectProperties->blend, texture.frame, g_fxCamera->get_inverse_transform() * world);
		g_rectBatch.Draw();
	}
	return GR_OK;
}

GENRESULT FxRectAppearance::draw()
{
	if (particles.head == nullptr)
	{
		return GR_OK;
	}
	if (g_fxBatching)
	{
		FxAddToBatch(1, this);
		return GR_OK;
	}

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);
	if (FxRectAppearance::begin_batch(vertexCount, indexCount) == GR_OK)
	{
		FxRectAppearance::append_to_batch();
		FxRectAppearance::submit_batch();
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxRectAppearance()
{
	FxRegisterClass<FxRectAppearance>("FxRectAppearance");
}

void CreateFxRectAppearancePool(int count)
{
	g_rectPool.create(count, sizeof(RectParticle));
}

void DestroyFxRectAppearancePool()
{
	g_rectPool.clear();
}
