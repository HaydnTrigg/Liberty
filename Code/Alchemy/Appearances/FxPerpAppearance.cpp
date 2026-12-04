#include "Appearances/FxPerpAppearance.h"

#include <float.h>
#include <math.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FxPerpAppearance.cpp
 *
 * The "FxPerpAppearance" class (FxPerpAppearance.h).
 */

// The particles of every FxPerpAppearance, and the batch their squares are
// written into.
static FxPool g_perpPool;
static ALDrawContext g_perpBatch;

static const FxPropertyRow g_perpAppearanceRows[] =
{
	{ "Appearance_LODCurve",		FXKEY_BASICAPP_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	100.0f },
	{ "RectApp_ViewingAngleFade",	FXKEY_RECTAPP_VIEWINGANGLEFADE,		FXPROP_BOOL,					0.0f,	0.0f },
	{ "BasicApp_Color",				FXKEY_BASICAPP_COLOR,				FXPROP_RAMP_COLOR_RAMP,			0.0f,	1.0f },
	{ "BasicApp_Alpha",				FXKEY_BASICAPP_ALPHA,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	1.0f },
	{ "BasicApp_Size",				FXKEY_BASICAPP_SIZE,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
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

FxPerpAppearancePropertySet::FxPerpAppearancePropertySet()
{
	CreateRampColorRamp(0xCCCCCC, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, size);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);
}

GENRESULT FxPerpAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_perpAppearanceRows, callback, context);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 PerpFlagOf(U32 key)
{
	switch (key)
	{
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

GENRESULT FxPerpAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = PerpFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FxPerpAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = PerpFlagOf(key);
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

GENRESULT FxPerpAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FxPerpAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FxPerpAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxPerpAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FxPerpAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FxPerpAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_BASICAPP_ALPHA:
		*value = alpha;
		break;
	case FXKEY_BASICAPP_SIZE:
		*value = size;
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

GENRESULT FxPerpAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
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

FxPerpAppearance::FxPerpAppearance()
{
}

FxPerpAppearance::~FxPerpAppearance()
{
	PerpParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxPerpAppearance::copy_from(const FxPerpAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FxPerpAppearance::clone(IFxNode** copy)
{
	DAComponent<FxPerpAppearance>* node = new DAComponent<FxPerpAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxPerpAppearance::create_property_set()
{
	DAComponent<FxPerpAppearancePropertySet>* set = new DAComponent<FxPerpAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FxPerpAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_perpPool.free_count() == 0)
	{
		PerpParticle* oldest = static_cast<PerpParticle*>(g_perpPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	PerpParticle* particle = new (g_perpPool.alloc()) PerpParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_back(particle);

	// The first up direction: +x, or +z for a particle that moves along +x.
	if (motion->velocity.equal(Vector(1.0f, 0.0f, 0.0f), 0.001f))
	{
		particle->up.set(0.0f, 0.0f, 1.0f);
	}
	else
	{
		particle->up.set(1.0f, 0.0f, 0.0f);
	}
	return GR_OK;
}

PerpParticle* FxPerpAppearance::erase_particle(PerpParticle* particle)
{
	PerpParticle* following = particles.unlink(particle);
	particleCount--;
	g_perpPool.free(particle);
	return following;
}

GENRESULT FxPerpAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FxPerpAppearance::get_vertex_count(int* count)
{
	*count = 4 * particleCount;
	return GR_OK;
}

GENRESULT FxPerpAppearance::get_index_count(int* count)
{
	*count = 6 * particleCount;
	return GR_OK;
}

GENRESULT FxPerpAppearance::get_bounding_sphere(FxSphere* sphere)
{
	PerpParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	// The first particle, then the last one, then the ones in between.
	const float lod = properties->lodCurve->sample(parameter, intensity);
	sphere->center = first->motion.position;
	sphere->radius = properties->size->sample(parameter, first->invLifeSpan * first->age) * lod;

	PerpParticle* last = particles.tail;
	if (first != last)
	{
		FxGrowSphere(*sphere, FxSphere(last->motion.position, properties->size->sample(parameter, last->invLifeSpan * last->age) * lod));
		for (PerpParticle* particle = first->next; particle != last; particle = particle->next)
		{
			const float t = particle->invLifeSpan * particle->age;
			FxGrowSphere(*sphere, FxSphere(particle->motion.position, properties->size->sample(parameter, t) * lod));
		}
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FxPerpAppearance::advance_particles(float seconds)
{
	PerpParticle* particle = particles.head;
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

GENRESULT FxPerpAppearance::update(float seconds)
{
	g_perpBatch.triangleCount = 0;
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	FxUpdateTexture(texture, properties->textureCrc, (properties->flags & BASICAPP_USECOMMONTEXFRAME) != 0,
		properties->commonTexFrame, parameter, age, seconds);
	FxApplyFields(this, fields, particles.head);
	advance_particles(seconds);
	return GR_OK;
}

/*
 * The squares of the particles, in the appearance's own space: centred on the
 * particle, across its direction of motion (a particle at rest keeps +y, or
 * +x when its up direction is +y), its up direction turned to stay across
 * that direction.
 */
void FxPerpAppearance::fill_geometry()
{
	g_fxStatistics.perpFills++;

	const U32 propertyFlags = properties->flags;
	const bool perParticleFrame = texture.frameCount != 1 && (propertyFlags & BASICAPP_USECOMMONTEXFRAME) == 0;
	const bool angleFade = (propertyFlags & RECTAPP_VIEWINGANGLEFADE) != 0;

	// The camera in the appearance's own space.
	float w;
	const Transform toLocal = world.get_general_inverse(w);

	ITL_TEXTUREFRAME_IRP frame = texture.frame;
	int shownFrame = -1;
	FxFlipFrame(frame, propertyFlags);

	const Vector& camera = g_fxCamera->get_position();
	const float lod = properties->lodCurve->sample(parameter, intensity);
	for (PerpParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const float t = particle->invLifeSpan * particle->age;
		float alpha = properties->alpha->sample(parameter, t);
		const float half = properties->size->sample(parameter, t) * lod * 0.5f;
		if (half <= 0.000001f || alpha <= 0.000001f)
		{
			continue;
		}

		Vector direction = particle->motion.velocity;
		const Vector up = particle->up;
		const float speed = fast_length(direction);
		if (speed <= 0.000001f)
		{
			direction.set(0.0f, 1.0f, 0.0f);
			if (Vector(0.0f, 1.0f, 0.0f).equal(up, 0.0001f))
			{
				direction.set(1.0f, 0.0f, 0.0f);
			}
		}
		else
		{
			direction.scale_by_reciprocal(speed);
		}

		const Vector position = particle->motion.position;
		if (angleFade)
		{
			Vector toCamera = toLocal.rotate_translate(camera) - position;
			const float distance = fast_length(toCamera);
			if (distance <= 0.000001f)
			{
				toCamera.set(0.0f, 1.0f, 0.0f);
			}
			else
			{
				toCamera.scale_by_reciprocal(distance);
			}

			// The square faces the camera when the motion points at it.
			const float edgeOn = static_cast<float>(1.0 - fabs(dot_product(direction, toCamera)));
			if (edgeOn > FXRECTAPP_FADE_END)
			{
				continue;
			}
			if (edgeOn > FXRECTAPP_FADE_START)
			{
				const float fade = (FXRECTAPP_FADE_END - edgeOn) * FXRECTAPP_FADE_SCALE;
				alpha *= fade;
				alpha *= fade;
			}
			if (alpha <= 0.000001f)
			{
				continue;
			}
		}

		const U32 color = properties->color->sample_packed(parameter, t) | FxAlphaBits(alpha);
		if (perParticleFrame)
		{
			const int frameNumber = FxFrameNumber(texture.frameCount, properties->texFrame->sample(parameter, t));
			if (frameNumber != shownFrame)
			{
				shownFrame = frameNumber;
				texture.get_frame(frameNumber, &frame);
				FxFlipFrame(frame, properties->flags);
			}
		}

		Vector across = cross_product(up, direction);
		FxFastNormalize(across);
		Vector newUp = cross_product(direction, across);
		particle->up = newUp;

		across *= half;
		newUp *= half;
		const Vector sum = newUp + across;
		const Vector difference = newUp - across;

		// The corners are written last to first.
		const U16 d = g_perpBatch.add_vertex(position.x + difference.x, position.y + difference.y, position.z + difference.z, color, frame.u1, frame.v0);
		const U16 c = g_perpBatch.add_vertex(position.x - sum.x, position.y - sum.y, position.z - sum.z, color, frame.u0, frame.v0);
		const U16 b = g_perpBatch.add_vertex(sum.x + position.x, sum.y + position.y, sum.z + position.z, color, frame.u1, frame.v1);
		const U16 a = g_perpBatch.add_vertex(position.x - difference.x, position.y - difference.y, position.z - difference.z, color, frame.u0, frame.v1);
		g_perpBatch.add_quad(a, b, c, d);
	}
}

GENRESULT FxPerpAppearance::begin_batch(int vertexCount, int indexCount)
{
	return g_perpBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount) ? GR_OK : GR_GENERIC;
}

GENRESULT FxPerpAppearance::append_to_batch()
{
	fill_geometry();
	return GR_OK;
}

GENRESULT FxPerpAppearance::submit_batch()
{
	if (g_perpBatch.End() != 0)
	{
		g_fxStatistics.batches++;
		FxSetBatchState(properties->blend, texture.frame, g_fxCamera->get_inverse_transform() * world);
		g_perpBatch.Draw();
	}
	return GR_OK;
}

GENRESULT FxPerpAppearance::draw()
{
	if (particles.head == nullptr)
	{
		return GR_OK;
	}
	if (g_fxBatching)
	{
		FxAddToBatch(2, this);
		return GR_OK;
	}

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);
	if (FxPerpAppearance::begin_batch(vertexCount, indexCount) == GR_OK)
	{
		FxPerpAppearance::append_to_batch();
		FxPerpAppearance::submit_batch();
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxPerpAppearance()
{
	FxRegisterClass<FxPerpAppearance>("FxPerpAppearance");
}

void CreateFxPerpAppearancePool(int count)
{
	g_perpPool.create(count, sizeof(PerpParticle));
}

void DestroyFxPerpAppearancePool()
{
	g_perpPool.clear();
}
