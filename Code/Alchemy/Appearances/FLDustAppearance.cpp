#include "Appearances/FLDustAppearance.h"

#include <float.h>
#include <math.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FLDustAppearance.cpp
 *
 * The "FLDustAppearance" class (FLDustAppearance.h).
 */

// The particles of every FLDustAppearance, and the batch their streaks are
// written into.
static FxPool g_dustPool;
static ALDrawContext g_dustBatch;

// The streak of a particle reaches along its motion in view space, as far as
// the motion would carry it in FLDUST_STRETCH_SCALE seconds, at most
// FLDUST_STRETCH_LIMIT.
static const float FLDUST_STRETCH_SCALE = 0.035f;
static const float FLDUST_STRETCH_LIMIT = 100.0f;

// The camera speeds (units a second) at which the dust is fully seen and at
// which it has faded out again.
static const float FLDUST_FULL_SPEED = 100.0f;
static const float FLDUST_VANISH_SPEED = 1200.0f;

// A change of the camera's travel between two draws beyond FLDUST_JOLT_START
// fades the dust, beyond FLDUST_JOLT_END it is not drawn.
static const float FLDUST_JOLT_START = 20.0f;
static const float FLDUST_JOLT_END = 35.0f;

static const FxPropertyRow g_dustAppearanceRows[] =
{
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

FLDustAppearancePropertySet::FLDustAppearancePropertySet()
{
	CreateRampColorRamp(0xCCCCCC, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, size);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);
}

// As shipped: Appearance_LODCurve is not among the rows.
GENRESULT FLDustAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_dustAppearanceRows, callback, context);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 DustFlagOf(U32 key)
{
	switch (key)
	{
	case FXKEY_BASICAPP_USECOMMONTEXFRAME:
		return BASICAPP_USECOMMONTEXFRAME;
	case FXKEY_BASICAPP_FLIPTEXU:
		return BASICAPP_FLIPTEXU;
	case FXKEY_BASICAPP_FLIPTEXV:
		return BASICAPP_FLIPTEXV;
	}
	return 0;
}

GENRESULT FLDustAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = DustFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FLDustAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = DustFlagOf(key);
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

GENRESULT FLDustAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FLDustAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FLDustAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FLDustAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FLDustAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FLDustAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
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

GENRESULT FLDustAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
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

FLDustAppearance::FLDustAppearance()
{
}

FLDustAppearance::~FLDustAppearance()
{
	DustParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FLDustAppearance::copy_from(const FLDustAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FLDustAppearance::clone(IFxNode** copy)
{
	DAComponent<FLDustAppearance>* node = new DAComponent<FLDustAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FLDustAppearance::create_property_set()
{
	DAComponent<FLDustAppearancePropertySet>* set = new DAComponent<FLDustAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FLDustAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_dustPool.free_count() == 0)
	{
		DustParticle* oldest = static_cast<DustParticle*>(g_dustPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	DustParticle* particle = new (g_dustPool.alloc()) DustParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_back(particle);
	particle->viewPosition = viewWorld.rotate_translate(motion->position);
	return GR_OK;
}

DustParticle* FLDustAppearance::erase_particle(DustParticle* particle)
{
	DustParticle* following = particles.unlink(particle);
	particleCount--;
	g_dustPool.free(particle);
	return following;
}

GENRESULT FLDustAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FLDustAppearance::get_vertex_count(int* count)
{
	*count = 4 * particleCount;
	return GR_OK;
}

GENRESULT FLDustAppearance::get_index_count(int* count)
{
	*count = 6 * particleCount;
	return GR_OK;
}

// The size of a particle at its age (the width of its streak, the radius in
// the bounding sphere).
float FLDustAppearance::particle_radius(const DustParticle* particle) const
{
	return properties->size->sample(parameter, particle->invLifeSpan * particle->age);
}

GENRESULT FLDustAppearance::get_bounding_sphere(FxSphere* sphere)
{
	DustParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	sphere->center = first->motion.position;
	sphere->radius = particle_radius(first);
	for (DustParticle* particle = first->next; particle != nullptr; particle = particle->next)
	{
		FxGrowSphere(*sphere, FxSphere(particle->motion.position, particle_radius(particle)));
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FLDustAppearance::advance_particles(float seconds)
{
	DustParticle* particle = particles.head;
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

GENRESULT FLDustAppearance::update(float seconds)
{
	g_dustBatch.triangleCount = 0;
	frameSeconds = seconds;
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
 * The camera's travel since the last draw as the dust's alpha: none at rest,
 * rising to full at FLDUST_FULL_SPEED, falling to none at
 * FLDUST_VANISH_SPEED (both with the square of the distance to full), and
 * cut down when the travel changed by more than FLDUST_JOLT_START since the
 * draw before (a jump of the camera).
 */
float FLDustAppearance::travel_fade(float travel) const
{
	const float speed = travel / frameSeconds;
	float fade;
	if (speed < FLDUST_FULL_SPEED)
	{
		const float rest = static_cast<float>(1.0 - speed / FLDUST_FULL_SPEED);
		fade = static_cast<float>(1.0 - rest * rest);
	}
	else if (speed < FLDUST_VANISH_SPEED)
	{
		const float over = (speed - FLDUST_FULL_SPEED) / (FLDUST_VANISH_SPEED - FLDUST_FULL_SPEED);
		fade = 1.0f - over * over;
	}
	else
	{
		fade = 0.0f;
	}

	const float jolt = fabsf(previousTravel - travel);
	if (jolt > FLDUST_JOLT_START)
	{
		if (jolt < FLDUST_JOLT_END)
		{
			fade = static_cast<float>((1.0 - (jolt - FLDUST_JOLT_START) / (FLDUST_JOLT_END - FLDUST_JOLT_START)) * fade);
		}
		else
		{
			fade = 0.0f;
		}
	}
	return fade;
}

/*
 * The streaks in view space. A particle is drawn when it is in front of the
 * camera now and at the last draw: a quad along its motion on the screen (its
 * view position now less the one of the last draw), lengthened by how far
 * that motion carries it, BasicApp_Size wide. Every particle's view position
 * is kept for the next draw.
 */
void FLDustAppearance::fill_geometry(float fade)
{
	ITL_TEXTUREFRAME_IRP frame = texture.frame;
	FxFlipFrame(frame, properties->flags);

	for (DustParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const Vector position = viewWorld.rotate_translate(particle->motion.position);
		if (!(position.z > -1.0f) && !(particle->viewPosition.z > -1.0f))
		{
			const float t = particle->invLifeSpan * particle->age;
			const float alpha = properties->alpha->sample(parameter, t) * fade;
			const float halfSize = particle_radius(particle) * 0.5f;
			const Vector motion = position - particle->viewPosition;

			// The direction of the motion across the line of sight.
			Vector along = cross_product(cross_product(position, motion), position);
			FxFastNormalize(along);

			const Vector velocity = motion * FLDUST_STRETCH_SCALE / frameSeconds;
			float reach = dot_product(velocity, along) * 0.5f;
			if (reach < 0.025)
			{
				along.set(0.0f, 1.0f, 0.0f);
			}
			if (reach > FLDUST_STRETCH_LIMIT)
			{
				reach = FLDUST_STRETCH_LIMIT;
			}
			const Vector extent = along * (reach + halfSize);
			const Vector head = extent * 0.64999998f;
			const Vector tail = extent * 1.5384616f;
			Vector side(-along.y, along.x, 0.0f);
			side *= halfSize;

			if (alpha > 0.0099999998f)
			{
				const U32 color = properties->color->sample_packed(parameter, t) | FxAlphaBits(alpha);

				// The corners are written last to first.
				const U16 d = g_dustBatch.add_vertex(position.x - tail.x, position.y - tail.y, position.z - tail.z, color, frame.u1, frame.v0);
				const U16 c = g_dustBatch.add_vertex(position.x + side.x, position.y + side.y, position.z, color, frame.u1, frame.v1);
				const U16 b = g_dustBatch.add_vertex(position.x - side.x, position.y - side.y, position.z, color, frame.u0, frame.v0);
				const U16 a = g_dustBatch.add_vertex(position.x + head.x, position.y + head.y, position.z + head.z, color, frame.u0, frame.v1);
				g_dustBatch.add_quad(a, b, c, d);
			}
		}
		particle->viewPosition = position;
	}
}

GENRESULT FLDustAppearance::draw()
{
	// As shipped: counted even when there is nothing to draw.
	g_fxStatistics.dustFills++;
	if (particles.head == nullptr)
	{
		return GR_OK;
	}

	const Transform& view = g_fxCamera->get_inverse_transform();
	viewWorld = view * world;

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);

	// The camera's travel since the last draw, in view space.
	const Vector camera = g_fxCamera->get_position();
	const Vector travel = view.get_orientation() * (camera - previousCamera);
	const float travelLength = travel.magnitude();
	const float fade = travel_fade(travelLength);

	if (g_dustBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount))
	{
		fill_geometry(fade);
		if (g_dustBatch.End() != 0)
		{
			g_fxStatistics.batches++;
			// The vertices are in view space already.
			FxSetBatchState(properties->blend, texture.frame, Transform());
			g_dustBatch.Draw();
		}
	}

	previousCamera = camera;
	previousTravel = travelLength;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFLDustAppearance()
{
	FxRegisterClass<FLDustAppearance>("FLDustAppearance");
}

void CreateFLDustAppearancePool(int count)
{
	g_dustPool.create(count, sizeof(DustParticle));
}

void DestroyFLDustAppearancePool()
{
	g_dustPool.clear();
}
