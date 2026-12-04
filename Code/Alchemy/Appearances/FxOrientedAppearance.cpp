#include "Appearances/FxOrientedAppearance.h"

#include <float.h>
#include <math.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FxOrientedAppearance.cpp
 *
 * The "FxOrientedAppearance" class (FxOrientedAppearance.h).
 */

// The particles of every FxOrientedAppearance, and the batch their quads are
// written into.
static FxPool g_orientedPool;
static ALDrawContext g_orientedBatch;

static const FxPropertyRow g_orientedAppearanceRows[] =
{
	{ "Appearance_LODCurve",		FXKEY_BASICAPP_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	100.0f },
	{ "RectApp_ViewingAngleFade",	FXKEY_RECTAPP_VIEWINGANGLEFADE,		FXPROP_BOOL,					0.0f,	0.0f },
	{ "MeshApp_ParticleTransform",	FXKEY_MESHAPP_PARTICLETRANSFORM,	FXPROP_TRANSFORM,				0.0f,	0.0f },
	{ "BasicApp_Color",				FXKEY_BASICAPP_COLOR,				FXPROP_RAMP_COLOR_RAMP,			0.0f,	1.0f },
	{ "BasicApp_Alpha",				FXKEY_BASICAPP_ALPHA,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	1.0f },
	{ "RectApp_Scale",				FXKEY_RECTAPP_SCALE,				FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
	{ "OrientedApp_Height",			FXKEY_ORIENTEDAPP_HEIGHT,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
	{ "OrientedApp_Width",			FXKEY_ORIENTEDAPP_WIDTH,			FXPROP_RAMP_SINGLE_RAMP,		0.0f,	FLT_MAX },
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

FxOrientedAppearancePropertySet::FxOrientedAppearancePropertySet()
{
	CreateRampColorRamp(0xCCCCCC, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, scale);
	CreateRampSingleRamp(1.0f, height);
	CreateRampSingleRamp(1.0f, width);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);
	IAnimatedTransform* created = NewAnimatedTransform();
	particleTransform = created;
	created->Release();
}

GENRESULT FxOrientedAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_orientedAppearanceRows, callback, context);
}

GENRESULT FxOrientedAppearancePropertySet::get_transform(U32 key, IAnimatedTransform** value)
{
	if (key == FXKEY_MESHAPP_PARTICLETRANSFORM)
	{
		*value = particleTransform;
		particleTransform->AddRef();
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_transform(key, value);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 OrientedFlagOf(U32 key)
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

GENRESULT FxOrientedAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = OrientedFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FxOrientedAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = OrientedFlagOf(key);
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

GENRESULT FxOrientedAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FxOrientedAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FxOrientedAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxOrientedAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FxOrientedAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FxOrientedAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_BASICAPP_ALPHA:
		*value = alpha;
		break;
	case FXKEY_RECTAPP_SCALE:
		*value = scale;
		break;
	case FXKEY_ORIENTEDAPP_HEIGHT:
		*value = height;
		break;
	case FXKEY_ORIENTEDAPP_WIDTH:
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

GENRESULT FxOrientedAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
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

FxOrientedAppearance::FxOrientedAppearance()
{
}

FxOrientedAppearance::~FxOrientedAppearance()
{
	OrientedParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxOrientedAppearance::copy_from(const FxOrientedAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FxOrientedAppearance::clone(IFxNode** copy)
{
	DAComponent<FxOrientedAppearance>* node = new DAComponent<FxOrientedAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxOrientedAppearance::create_property_set()
{
	DAComponent<FxOrientedAppearancePropertySet>* set = new DAComponent<FxOrientedAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FxOrientedAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_orientedPool.free_count() == 0)
	{
		OrientedParticle* oldest = static_cast<OrientedParticle*>(g_orientedPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	OrientedParticle* particle = new (g_orientedPool.alloc()) OrientedParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_back(particle);
	return GR_OK;
}

OrientedParticle* FxOrientedAppearance::erase_particle(OrientedParticle* particle)
{
	OrientedParticle* following = particles.unlink(particle);
	particleCount--;
	g_orientedPool.free(particle);
	return following;
}

GENRESULT FxOrientedAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FxOrientedAppearance::get_vertex_count(int* count)
{
	*count = 4 * particleCount;
	return GR_OK;
}

GENRESULT FxOrientedAppearance::get_index_count(int* count)
{
	*count = 6 * particleCount;
	return GR_OK;
}

// The radius of a particle in the bounding sphere: the larger side of its
// quad at its age.
float FxOrientedAppearance::particle_radius(const OrientedParticle* particle, float lod) const
{
	const float t = particle->invLifeSpan * particle->age;
	const float scale = properties->scale->sample(parameter, t) * lod;
	const float height = properties->height->sample(parameter, t);
	const float width = properties->width->sample(parameter, t);
	return (width > height ? width : height) * scale;
}

GENRESULT FxOrientedAppearance::get_bounding_sphere(FxSphere* sphere)
{
	OrientedParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	const float lod = properties->lodCurve->sample(parameter, intensity);
	sphere->center = first->motion.position;
	sphere->radius = particle_radius(first, lod);
	for (OrientedParticle* particle = first->next; particle != nullptr; particle = particle->next)
	{
		FxGrowSphere(*sphere, FxSphere(particle->motion.position, particle_radius(particle, lod)));
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FxOrientedAppearance::advance_particles(float seconds)
{
	OrientedParticle* particle = particles.head;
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

GENRESULT FxOrientedAppearance::update(float seconds)
{
	g_orientedBatch.triangleCount = 0;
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
 * The quads of the particles, in the appearance's own space: centred on the
 * particle moved by the particle transform's translation, its sides along the
 * transform's x and y axes. Particles without alpha or size are left out.
 */
void FxOrientedAppearance::fill_geometry()
{
	const bool angleFade = (properties->flags & RECTAPP_VIEWINGANGLEFADE) != 0;
	const bool perParticleFrame = texture.frameCount != 1 && (properties->flags & BASICAPP_USECOMMONTEXFRAME) == 0;

	// The camera in the appearance's own space.
	Transform toLocal(false);
	Vector camera;
	if (angleFade)
	{
		float w;
		toLocal = world.get_general_inverse(w);
		camera = g_fxCamera->get_position();
	}

	ITL_TEXTUREFRAME_IRP frame = texture.frame;
	FxFlipFrame(frame, properties->flags);
	int shownFrame = -1;

	const float lod = properties->lodCurve->sample(parameter, intensity);
	for (OrientedParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		const float t = particle->invLifeSpan * particle->age;
		float alpha = properties->alpha->sample(parameter, t);
		const float scale = properties->scale->sample(parameter, t) * lod;
		const float height = properties->height->sample(parameter, t) * scale;
		const float width = properties->width->sample(parameter, t) * scale;
		if (alpha == 0.0f || scale < 1.0e-11f)
		{
			continue;
		}

		Transform orientation(false);
		Vector position = particle->motion.position;
		if (!properties->particleTransform->is_identity())
		{
			properties->particleTransform->sample(parameter, t, &orientation);
			position += orientation.translation;
		}
		else
		{
			orientation.set_identity();
		}

		if (angleFade)
		{
			const Vector normal = cross_product(orientation.get_i(), orientation.get_j());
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

			// The quad faces the camera when its normal points at it.
			const float edgeOn = static_cast<float>(1.0 - fabs(dot_product(normal, toCamera)));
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
			if (alpha == 0.0f)
			{
				continue;
			}
		}

		const U32 color = FxAlphaBits(alpha) | properties->color->sample_packed(parameter, t);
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

		const Vector across = orientation.get_i() * width;
		const Vector up = orientation.get_j() * height;
		const Vector bottomLeft = position - across - up;
		const Vector bottomRight = across + position - up;
		const Vector topLeft = position - across + up;
		const Vector topRight = across + position + up;

		// The corners are written last to first.
		const U16 d = g_orientedBatch.add_vertex(topRight.x, topRight.y, topRight.z, color, frame.u1, frame.v0);
		const U16 c = g_orientedBatch.add_vertex(topLeft.x, topLeft.y, topLeft.z, color, frame.u0, frame.v0);
		const U16 b = g_orientedBatch.add_vertex(bottomRight.x, bottomRight.y, bottomRight.z, color, frame.u1, frame.v1);
		const U16 a = g_orientedBatch.add_vertex(bottomLeft.x, bottomLeft.y, bottomLeft.z, color, frame.u0, frame.v1);
		g_orientedBatch.add_quad(a, b, c, d);
	}
}

GENRESULT FxOrientedAppearance::draw()
{
	// As shipped: counted even when there is nothing to draw.
	g_fxStatistics.orientedFills++;
	if (particles.head == nullptr)
	{
		return GR_OK;
	}

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);
	if (g_orientedBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount))
	{
		fill_geometry();
		if (g_orientedBatch.End() != 0)
		{
			g_fxStatistics.batches++;
			FxSetBatchState(properties->blend, texture.frame, g_fxCamera->get_inverse_transform() * world);
			g_orientedBatch.Draw();
		}
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxOrientedAppearance()
{
	FxRegisterClass<FxOrientedAppearance>("FxOrientedAppearance");
}

void CreateFxOrientedAppearancePool(int count)
{
	g_orientedPool.create(count, sizeof(OrientedParticle));
}

void DestroyFxOrientedAppearancePool()
{
	g_orientedPool.clear();
}
