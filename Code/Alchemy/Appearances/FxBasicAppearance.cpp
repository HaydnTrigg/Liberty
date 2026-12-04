#include "Appearances/FxBasicAppearance.h"

#include <float.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FxBasicAppearance.cpp
 *
 * The "FxBasicAppearance" class (FxBasicAppearance.h).
 */

// The particles of every FxBasicAppearance, and the batch their sprites are
// written into.
static FxPool g_basicPool;
static ALDrawContext g_basicBatch;

// The corners of a triangle particle in the texture frame (u, v relative to
// the frame): BasicApp_TriTexture takes the lower left half of the frame,
// else the triangle is centred.
static const float g_halfFrameU[3] = { 0.0f, 0.0f, 1.0f };
static const float g_halfFrameV[3] = { 1.0f, 0.0f, 1.0f };
static const float g_centredU[3] = { 0.5f, 0.0f, 1.0f };
static const float g_centredV[3] = { 0.0f, 1.0f, 1.0f };

// The time a motion blurred quad reaches back along the particle's motion.
static const float FXBASICAPP_BLUR_TIME = 0.033333302f;

static const FxPropertyRow g_basicAppearanceRows[] =
{
	{ "Appearance_LODCurve",		FXKEY_BASICAPP_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,		100.0f },
	{ "BasicApp_TriTexture",		FXKEY_BASICAPP_TRITEXTURE,			FXPROP_BOOL,					0.0f,		0.0f },
	{ "BasicApp_QuadTexture",		FXKEY_BASICAPP_QUADTEXTURE,			FXPROP_BOOL,					0.0f,		0.0f },
	{ "BasicApp_MotionBlur",		FXKEY_BASICAPP_MOTIONBLUR,			FXPROP_BOOL,					0.0f,		0.0f },
	{ "BasicApp_Color",				FXKEY_BASICAPP_COLOR,				FXPROP_RAMP_COLOR_RAMP,			0.0f,		1.0f },
	{ "BasicApp_Alpha",				FXKEY_BASICAPP_ALPHA,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,		1.0f },
	{ "BasicApp_Size",				FXKEY_BASICAPP_SIZE,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,		FLT_MAX },
	{ "BasicApp_HToVAspect",		FXKEY_BASICAPP_HTOVASPECT,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,		FLT_MAX },
	{ "BasicApp_Rotate",			FXKEY_BASICAPP_ROTATE,				FXPROP_RAMP_SINGLE_RAMP,		-FLT_MAX,	FLT_MAX },
	{ "BasicApp_TexName",			FXKEY_BASICAPP_TEXNAME,				FXPROP_STRING,					0.0f,		0.0f },
	{ "BasicApp_BlendInfo",			FXKEY_BASICAPP_BLENDINFO,			FXPROP_BLEND,					0.0f,		0.0f },
	{ "BasicApp_UseCommonTexFrame",	FXKEY_BASICAPP_USECOMMONTEXFRAME,	FXPROP_BOOL,					0.0f,		0.0f },
	{ "BasicApp_TexFrame",			FXKEY_BASICAPP_TEXFRAME,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,		1.0f },
	{ "BasicApp_CommonTexFrame",	FXKEY_BASICAPP_COMMONTEXFRAME,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,		1.0f },
	{ "BasicApp_FlipTexU",			FXKEY_BASICAPP_FLIPTEXU,			FXPROP_BOOL,					0.0f,		0.0f },
	{ "BasicApp_FlipTexV",			FXKEY_BASICAPP_FLIPTEXV,			FXPROP_BOOL,					0.0f,		0.0f },
	{ nullptr,						0,									0,								0.0f,		1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxBasicAppearancePropertySet::FxBasicAppearancePropertySet()
{
	const float grey[3] = { 0.8f, 0.8f, 0.8f };
	CreateRampColorRamp(grey, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, size);
	CreateRampSingleRamp(0.0f, rotate);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);
	CreateRampSingleRamp(1.0f, aspect);
}

GENRESULT FxBasicAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_basicAppearanceRows, callback, context);
}

// The flag bit of a BasicApp_* bool property (0: not one of them).
static U32 BasicFlagOf(U32 key)
{
	switch (key)
	{
	case FXKEY_BASICAPP_TRITEXTURE:
		return BASICAPP_TRITEXTURE;
	case FXKEY_BASICAPP_QUADTEXTURE:
		return BASICAPP_QUADTEXTURE;
	case FXKEY_BASICAPP_MOTIONBLUR:
		return BASICAPP_MOTIONBLUR;
	case FXKEY_BASICAPP_USECOMMONTEXFRAME:
		return BASICAPP_USECOMMONTEXFRAME;
	case FXKEY_BASICAPP_FLIPTEXU:
		return BASICAPP_FLIPTEXU;
	case FXKEY_BASICAPP_FLIPTEXV:
		return BASICAPP_FLIPTEXV;
	}
	return 0;
}

GENRESULT FxBasicAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = BasicFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FxBasicAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = BasicFlagOf(key);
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

GENRESULT FxBasicAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FxBasicAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FxBasicAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxBasicAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FxBasicAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FxBasicAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_BASICAPP_ALPHA:
		*value = alpha;
		break;
	case FXKEY_BASICAPP_SIZE:
		*value = size;
		break;
	case FXKEY_BASICAPP_ROTATE:
		*value = rotate;
		break;
	case FXKEY_BASICAPP_TEXFRAME:
		*value = texFrame;
		break;
	case FXKEY_BASICAPP_HTOVASPECT:
		*value = aspect;
		break;
	default:
		return ImpFxAppearancePropertySet::get_ramp_single_ramp(key, value);
	}
	(*value)->AddRef();
	return GR_OK;
}

GENRESULT FxBasicAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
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

FxBasicAppearance::FxBasicAppearance()
{
}

FxBasicAppearance::~FxBasicAppearance()
{
	BasicParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxBasicAppearance::copy_from(const FxBasicAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FxBasicAppearance::clone(IFxNode** copy)
{
	DAComponent<FxBasicAppearance>* node = new DAComponent<FxBasicAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxBasicAppearance::create_property_set()
{
	DAComponent<FxBasicAppearancePropertySet>* set = new DAComponent<FxBasicAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FxBasicAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_basicPool.free_count() == 0)
	{
		BasicParticle* oldest = static_cast<BasicParticle*>(g_basicPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	BasicParticle* particle = new (g_basicPool.alloc()) BasicParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_back(particle);
	return GR_OK;
}

BasicParticle* FxBasicAppearance::erase_particle(BasicParticle* particle)
{
	BasicParticle* following = particles.unlink(particle);
	particleCount--;
	g_basicPool.free(particle);
	return following;
}

GENRESULT FxBasicAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FxBasicAppearance::get_vertex_count(int* count)
{
	*count = 4 * particleCount;
	return GR_OK;
}

GENRESULT FxBasicAppearance::get_index_count(int* count)
{
	*count = 6 * particleCount;
	return GR_OK;
}

// The radius of a particle in the bounding sphere: its size at its age.
float FxBasicAppearance::particle_radius(const BasicParticle* particle, float lod) const
{
	return properties->size->sample(parameter, particle->invLifeSpan * particle->age) * lod;
}

GENRESULT FxBasicAppearance::get_bounding_sphere(FxSphere* sphere)
{
	BasicParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	// The first particle, then the last one, then the ones in between.
	const float lod = properties->lodCurve->sample(parameter, intensity);
	sphere->center = first->motion.position;
	sphere->radius = particle_radius(first, lod);

	BasicParticle* last = particles.tail;
	if (first != last)
	{
		FxGrowSphere(*sphere, FxSphere(last->motion.position, particle_radius(last, lod)));
		for (BasicParticle* particle = first->next; particle != last; particle = particle->next)
		{
			FxGrowSphere(*sphere, FxSphere(particle->motion.position, particle_radius(particle, lod)));
		}
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FxBasicAppearance::advance_particles(float seconds)
{
	BasicParticle* particle = particles.head;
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

GENRESULT FxBasicAppearance::update(float seconds)
{
	g_basicBatch.triangleCount = 0;
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	FxUpdateTexture(texInfo, properties->textureCrc, (properties->flags & BASICAPP_USECOMMONTEXFRAME) != 0,
		properties->commonTexFrame, parameter, age, seconds);
	FxApplyFields(this, fields, particles.head);
	advance_particles(seconds);
	return GR_OK;
}

/*
 * The particles as quads in view space: BasicApp_Size high, BasicApp_Size *
 * BasicApp_HToVAspect wide, turned by BasicApp_Rotate. With
 * BasicApp_MotionBlur the quad reaches back along the particle's motion as it
 * is seen from the camera (no rotation then). Particles behind the camera
 * are left out.
 */
void FxBasicAppearance::fill_quads()
{
	const float lod = properties->lodCurve->sample(parameter, intensity);
	if (lod == 0.0f)
	{
		return;
	}

	const U32 propertyFlags = properties->flags;
	const bool perParticleFrame = texInfo.frameCount != 1 && (propertyFlags & BASICAPP_USECOMMONTEXFRAME) == 0;
	const bool motionBlur = (propertyFlags & BASICAPP_MOTIONBLUR) != 0;
	const Transform viewWorld = g_fxCamera->get_inverse_transform() * world;

	ITL_TEXTUREFRAME_IRP frame = texInfo.frame;
	FxFlipFrame(frame, propertyFlags);
	int shownFrame = -1;

	for (BasicParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const Vector position = viewWorld.rotate_translate(particle->motion.position);
		if (position.z > 0.0f)
		{
			continue;
		}

		const float t = particle->invLifeSpan * particle->age;
		const float alpha = properties->alpha->sample(parameter, t);
		const float size = properties->size->sample(parameter, t) * lod;
		if (alpha < 0.01f)
		{
			continue;
		}

		const U32 color = properties->color->sample_packed(parameter, t) | FxAlphaBits(alpha);
		const float angle = properties->rotate->sample(parameter, t);
		const float aspect = properties->aspect->sample(parameter, t);
		float cosSin[2];
		FxSinCos(angle, cosSin);

		if (perParticleFrame)
		{
			const int frameNumber = FxFrameNumber(texInfo.frameCount, properties->texFrame->sample(parameter, t));
			if (frameNumber != shownFrame)
			{
				shownFrame = frameNumber;
				texInfo.get_frame(frameNumber, &frame);
				FxFlipFrame(frame, properties->flags);
			}
		}

		// The corners are written last to first.
		U16 a, b, c, d;
		if (motionBlur)
		{
			const Vector velocity = viewWorld.get_orientation() * particle->motion.velocity;
			Vector along = cross_product(cross_product(position, velocity), position);
			FxFastNormalize(along);
			const Vector tail = position - along * (dot_product(velocity, along) * FXBASICAPP_BLUR_TIME);
			along *= size;
			Vector across(-along.y, along.x, 0.0f);
			across *= aspect;

			d = g_basicBatch.add_vertex(tail.x - along.x - across.x, tail.y - along.y - across.y, position.z, color, frame.u1, frame.v0);
			c = g_basicBatch.add_vertex(position.x + along.x - across.x, position.y + along.y - across.y, position.z, color, frame.u1, frame.v1);
			b = g_basicBatch.add_vertex(tail.x - along.x + across.x, tail.y - along.y + across.y, position.z, color, frame.u0, frame.v0);
			a = g_basicBatch.add_vertex(position.x + across.x + along.x, position.y + across.y + along.y, position.z, color, frame.u0, frame.v1);
		}
		else
		{
			const float width = aspect * size;
			const float acrossX = cosSin[0] * width;
			const float acrossY = cosSin[1] * width;
			const float alongX = cosSin[0] * size;
			const float alongY = cosSin[1] * size;

			d = g_basicBatch.add_vertex(position.x + alongY + acrossX, position.y - acrossY + alongX, position.z, color, frame.u1, frame.v0);
			c = g_basicBatch.add_vertex(position.x - acrossX + alongY, position.y + alongX + acrossY, position.z, color, frame.u0, frame.v0);
			b = g_basicBatch.add_vertex(position.x + acrossX - alongY, position.y - acrossY - alongX, position.z, color, frame.u1, frame.v1);
			a = g_basicBatch.add_vertex(position.x - acrossX - alongY, position.y + acrossY - alongX, position.z, color, frame.u0, frame.v1);
		}
		g_basicBatch.add_quad(a, b, c, d);
	}
}

// The corners of a triangle particle in the frame's texture coordinates.
static void MapTriangleCorners(const ITL_TEXTUREFRAME_IRP& frame, bool halfFrame, bool mapped, float* u, float* v)
{
	const float* cornerU = halfFrame ? g_halfFrameU : g_centredU;
	const float* cornerV = halfFrame ? g_halfFrameV : g_centredV;
	const float width = frame.u1 - frame.u0;
	const float height = frame.v1 - frame.v0;
	for (int i = 0; i < 3; i++)
	{
		u[i] = mapped ? cornerU[i] * width + frame.u0 : cornerU[i];
		v[i] = mapped ? cornerV[i] * height + frame.v0 : cornerV[i];
	}
}

/*
 * The particles as triangles in view space: the corners at twice
 * BasicApp_Size from the position, turned by BasicApp_Rotate. As shipped:
 * unlike the quads, triangles behind the camera are not left out.
 */
void FxBasicAppearance::fill_triangles()
{
	const U32 propertyFlags = properties->flags;
	const bool perParticleFrame = texInfo.frameCount != 1 && (propertyFlags & BASICAPP_USECOMMONTEXFRAME) == 0;
	const bool halfFrame = (propertyFlags & BASICAPP_TRITEXTURE) != 0;
	const Transform viewWorld = g_fxCamera->get_inverse_transform() * world;

	ITL_TEXTUREFRAME_IRP frame = texInfo.frame;
	FxFlipFrame(frame, propertyFlags);

	// As shipped: with a frame a particle, the corners stay unmapped (relative
	// to the frame) until the first frame is fetched.
	float u[3], v[3];
	MapTriangleCorners(frame, halfFrame, !perParticleFrame, u, v);

	int shownFrame = -1;
	const float lod = properties->lodCurve->sample(parameter, intensity);
	for (BasicParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const float t = particle->invLifeSpan * particle->age;
		const float alpha = properties->alpha->sample(parameter, t);
		const float size = properties->size->sample(parameter, t) * lod;
		if (alpha < 0.01f)
		{
			continue;
		}

		const Vector position = viewWorld.rotate_translate(particle->motion.position);
		const U32 color = FxAlphaBits(alpha) | properties->color->sample_packed(parameter, t);
		const float radius = size + size;
		const float half = radius * 0.86602539f;
		const float angle = properties->rotate->sample(parameter, t);
		float cosSin[2];
		FxSinCos(angle, cosSin);
		const float sideX = cosSin[0] * half;
		const float sideY = cosSin[1] * half;
		const float centreX = cosSin[0] * size;
		const float centreY = cosSin[1] * size;

		if (perParticleFrame)
		{
			const int frameNumber = FxFrameNumber(texInfo.frameCount, properties->texFrame->sample(parameter, t));
			if (frameNumber != shownFrame)
			{
				shownFrame = frameNumber;
				texInfo.get_frame(frameNumber, &frame);
				FxFlipFrame(frame, properties->flags);
				MapTriangleCorners(frame, (properties->flags & BASICAPP_TRITEXTURE) != 0, true, u, v);
			}
		}

		const U16 first = g_basicBatch.add_vertex(position.x + sideX - centreY, position.y - sideY - centreX, position.z, color, u[2], v[2]);
		const U16 second = g_basicBatch.add_vertex(position.x - sideX - centreY, position.y + sideY - centreX, position.z, color, u[1], v[1]);
		const U16 third = g_basicBatch.add_vertex(cosSin[1] * radius + position.x, cosSin[0] * radius + position.y, position.z, color, u[0], v[0]);
		g_basicBatch.add_triangle(third, second, first);
	}
}

GENRESULT FxBasicAppearance::begin_batch(int vertexCount, int indexCount)
{
	return g_basicBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount) ? GR_OK : GR_GENERIC;
}

GENRESULT FxBasicAppearance::append_to_batch()
{
	g_fxStatistics.basicFills++;
	if (properties->flags & BASICAPP_QUADTEXTURE)
	{
		fill_quads();
	}
	else
	{
		fill_triangles();
	}
	return GR_OK;
}

GENRESULT FxBasicAppearance::submit_batch()
{
	if (g_basicBatch.End() != 0)
	{
		g_fxStatistics.batches++;
		// The vertices are in view space already.
		FxSetBatchState(properties->blend, texInfo.frame, Transform());
		g_basicBatch.Draw();
	}
	return GR_OK;
}

GENRESULT FxBasicAppearance::draw()
{
	if (particles.head == nullptr)
	{
		return GR_OK;
	}
	if (g_fxBatching)
	{
		FxAddToBatch(0, this);
		return GR_OK;
	}

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);
	if (FxBasicAppearance::begin_batch(vertexCount, indexCount) == GR_OK)
	{
		FxBasicAppearance::append_to_batch();
		FxBasicAppearance::submit_batch();
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxBasicAppearance()
{
	FxRegisterClass<FxBasicAppearance>("FxBasicAppearance");
}

void CreateFxBasicAppearancePool(int count)
{
	g_basicPool.create(count, sizeof(BasicParticle));
}

void DestroyFxBasicAppearancePool()
{
	g_basicPool.clear();
}
