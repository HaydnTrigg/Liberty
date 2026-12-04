#include "Appearances/FLBeamAppearance.h"

#include <string.h>
#include <new>

#include "ALIL/ImpFxCurves.h"

/*
 * FLBeamAppearance.cpp
 *
 * The "FLBeamAppearance" class (FLBeamAppearance.h).
 */

// The particles of every FLBeamAppearance, and the batch their strips are
// written into.
static FxPool g_beamPool;
static ALDrawContext g_beamBatch;

// The smallest squared distance between two sections of the ribbon.
static const float FLBEAMAPP_MIN_SECTION_DISTANCE = 0.01f;

static const FxPropertyRow g_beamAppearanceRows[] =
{
	{ "Appearance_LODCurve",		FXKEY_BASICAPP_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,	0.0f,	100.0f },
	{ "BasicApp_Color",				FXKEY_BASICAPP_COLOR,				FXPROP_RAMP_COLOR_RAMP,		0.0f,	1.0f },
	{ "BasicApp_Alpha",				FXKEY_BASICAPP_ALPHA,				FXPROP_RAMP_SINGLE_RAMP,	0.0f,	1.0f },
	{ "RectApp_Scale",				FXKEY_RECTAPP_SCALE,				FXPROP_RAMP_SINGLE_RAMP,	0.0f,	1000.0f },
	{ "RectApp_Width",				FXKEY_RECTAPP_WIDTH,				FXPROP_RAMP_SINGLE_RAMP,	0.0f,	1001.0f },
	{ "BasicApp_TexName",			FXKEY_BASICAPP_TEXNAME,				FXPROP_STRING,				0.0f,	0.0f },
	{ "BasicApp_BlendInfo",			FXKEY_BASICAPP_BLENDINFO,			FXPROP_BLEND,				0.0f,	0.0f },
	{ "BasicApp_TexFrame",			FXKEY_BASICAPP_TEXFRAME,			FXPROP_RAMP_SINGLE_RAMP,	0.0f,	1.0f },
	{ "BasicApp_QuadTexture",		FXKEY_BASICAPP_QUADTEXTURE,			FXPROP_BOOL,				0.0f,	0.0f },
	{ "BeamApp_DisablePlaceHolder",	FXKEY_BEAMAPP_DISABLEPLACEHOLDER,	FXPROP_BOOL,				0.0f,	0.0f },
	{ "BeamApp_DupeFirstParticle",	FXKEY_BEAMAPP_DUPEFIRSTPARTICLE,	FXPROP_BOOL,				0.0f,	0.0f },
	{ "BeamApp_LineAppearance",		FXKEY_BEAMAPP_LINEAPPEARANCE,		FXPROP_BOOL,				0.0f,	0.0f },
	{ nullptr,						0,									0,							0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FLBeamAppearancePropertySet::FLBeamAppearancePropertySet()
{
	const float grey[3] = { 0.8f, 0.8f, 0.8f };
	CreateRampColorRamp(grey, color);
	CreateRampSingleRamp(1.0f, alpha);
	CreateRampSingleRamp(1.0f, scale);
	CreateRampSingleRamp(1.0f, length);
	CreateRampSingleRamp(1.0f, width);
	CreateRampSingleRamp(0.0f, texFrame);
	CreateAnimatedSingleRamp(0.0f, commonTexFrame);

	IAnimatedTransform* created = NewAnimatedTransform();
	unnamedTransform = created;
	created->Release();
}

GENRESULT FLBeamAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_beamAppearanceRows, callback, context);
}

GENRESULT FLBeamAppearancePropertySet::get_transform(U32 key, IAnimatedTransform** value)
{
	if (key == FXKEY_BEAMAPP_UNNAMEDTRANSFORM)
	{
		*value = unnamedTransform;
		unnamedTransform->AddRef();
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_transform(key, value);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 BeamFlagOf(U32 key)
{
	switch (key)
	{
	case FXKEY_BEAMAPP_DISABLEPLACEHOLDER:
		return BEAMAPP_DISABLEPLACEHOLDER;
	case FXKEY_BEAMAPP_DUPEFIRSTPARTICLE:
		return BEAMAPP_DUPEFIRSTPARTICLE;
	case FXKEY_BEAMAPP_LINEAPPEARANCE:
		return BEAMAPP_LINEAPPEARANCE;
	case FXKEY_BASICAPP_QUADTEXTURE:
		return BASICAPP_QUADTEXTURE;
	}
	return 0;
}

// The bools the set takes without keeping them.
static bool IsIgnoredBeamBool(U32 key)
{
	return key == FXKEY_BEAMAPP_UNNAMEDBOOL1 || key == FXKEY_BASICAPP_USECOMMONTEXFRAME || key == FXKEY_BEAMAPP_UNNAMEDBOOL2;
}

GENRESULT FLBeamAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = BeamFlagOf(key);
	if (bit != 0)
	{
		*value = (flags & bit) != 0;
		return GR_OK;
	}
	if (IsIgnoredBeamBool(key))
	{
		*value = false;
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT FLBeamAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = BeamFlagOf(key);
	if (bit != 0)
	{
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
	return IsIgnoredBeamBool(key) ? GR_OK : GR_DATA_NOT_FOUND;
}

GENRESULT FLBeamAppearancePropertySet::get_blend(U32 key, FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = blend;
	return GR_OK;
}

GENRESULT FLBeamAppearancePropertySet::set_blend(U32 key, const FxBlendPair* value)
{
	if (key != FXKEY_BASICAPP_BLENDINFO)
	{
		return GR_DATA_NOT_FOUND;
	}
	blend = *value;
	return GR_OK;
}

GENRESULT FLBeamAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		// As shipped: the name is not kept, only its CRC.
		*value = "???";
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FLBeamAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_BASICAPP_TEXNAME)
	{
		textureCrc = DACOM_CRC::GetCRC32(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

GENRESULT FLBeamAppearancePropertySet::get_ramp_color_ramp(U32 key, IRampColorRamp** value)
{
	if (key != FXKEY_BASICAPP_COLOR)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = color;
	color->AddRef();
	return GR_OK;
}

GENRESULT FLBeamAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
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

GENRESULT FLBeamAppearancePropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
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

FLBeamAppearance::FLBeamAppearance()
{
}

FLBeamAppearance::~FLBeamAppearance()
{
	BeamParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FLBeamAppearance::copy_from(const FLBeamAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FLBeamAppearance::clone(IFxNode** copy)
{
	DAComponent<FLBeamAppearance>* node = new DAComponent<FLBeamAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FLBeamAppearance::create_property_set()
{
	DAComponent<FLBeamAppearancePropertySet>* set = new DAComponent<FLBeamAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FLBeamAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_beamPool.free_count() == 0)
	{
		BeamParticle* oldest = static_cast<BeamParticle*>(g_beamPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	BeamParticle* particle = new (g_beamPool.alloc()) BeamParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particleCount++;
	particles.push_front(particle);
	stripPhase = !stripPhase;
	return GR_OK;
}

BeamParticle* FLBeamAppearance::erase_particle(BeamParticle* particle)
{
	BeamParticle* following = particles.unlink(particle);
	particleCount--;
	g_beamPool.free(particle);
	return following;
}

GENRESULT FLBeamAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FLBeamAppearance::get_vertex_count(int* count)
{
	*count = 5 * particleCount;
	if (properties->flags & BEAMAPP_DUPEFIRSTPARTICLE)
	{
		*count += 5;
	}
	return GR_OK;
}

GENRESULT FLBeamAppearance::get_index_count(int* count)
{
	*count = 24 * particleCount;
	if (properties->flags & BEAMAPP_DUPEFIRSTPARTICLE)
	{
		*count += 24;
	}
	return GR_OK;
}

// The radius of a particle in the bounding sphere: half the ribbon's width at
// its age.
float FLBeamAppearance::particle_radius(const BeamParticle* particle) const
{
	const float t = particle->invLifeSpan * particle->age;
	const float scale = properties->scale->sample(parameter, t);
	const float width = properties->width->sample(parameter, t);
	return 0.5f * (width * scale);
}

GENRESULT FLBeamAppearance::get_bounding_sphere(FxSphere* sphere)
{
	BeamParticle* first = particles.head;
	if (first == nullptr)
	{
		return GR_GENERIC;
	}

	sphere->center = first->motion.position;
	sphere->radius = particle_radius(first);
	for (BeamParticle* particle = first->next; particle != nullptr; particle = particle->next)
	{
		FxGrowSphere(*sphere, FxSphere(particle->motion.position, particle_radius(particle)));
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

// The particles age and move; the ones past their life span go.
void FLBeamAppearance::advance_particles(float seconds)
{
	BeamParticle* particle = particles.head;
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

GENRESULT FLBeamAppearance::update(float seconds)
{
	g_beamBatch.triangleCount = 0;
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	// The texture is not animated.
	CRCString name = { "???", properties->textureCrc };
	texture.set_name(&name);
	if (texture.texture == ITL_INVALID_REF_ID)
	{
		texture.create();
	}

	FxApplyFields(this, fields, particles.head);
	advance_particles(seconds);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The ribbon
//--------------------------------------------------------------------------//

/*
 * The ribbon under construction: one section a particle, each a pair of
 * vertices across the camera's x axis and a pair across its y axis, joined to
 * the section before by a quad or, with BasicApp_QuadTexture, by four
 * triangles around a vertex between the two.
 */
class FLBeamStrip
{
public:
	explicit FLBeamStrip(FLBeamAppearance* appearance) : owner(appearance)
	{
		// The camera's axes in the appearance's space, where the vertices are.
		axes = owner->world.get_orientation().get_transpose() * g_fxCamera->get_orientation();
	}

	// A section at the position with the colour, width and v of the particle.
	void add_section(const BeamParticle* particle, const Vector& position);

private:
	struct Pair
	{
		U16 left;
		U16 right;
	};

	FLBeamAppearance* owner;
	Matrix axes;
	Pair lastAcross = { 0xFFFF, 0 };	// the vertices of the last section (left 0xFFFF: none yet)
	Pair lastUp = { 0, 0 };
	Vector previous;					// the position of the last section
	int count = 0;						// the sections so far
};

void FLBeamStrip::add_section(const BeamParticle* particle, const Vector& position)
{
	const FLBeamAppearancePropertySet* properties = owner->properties;
	const float parameter = owner->parameter;
	const float t = particle->invLifeSpan * particle->age;

	const float lod = properties->lodCurve->sample(parameter, owner->intensity);
	const float scale = properties->scale->sample(parameter, t) * lod;
	const float halfWidth = properties->width->sample(parameter, t) * scale * 0.5f;
	const float alpha = properties->alpha->sample(parameter, t);
	float rgb[3];
	properties->color->sample(rgb, parameter, t);

	// The colour bytes are truncated through 64 bits, as the shipped library
	// converts them.
	auto colorByte = [](float value)
	{
		return static_cast<U32>(static_cast<__int64>(value * 255.0f)) & 0xFF;
	};
	const U32 color = FxAlphaBits(alpha) | colorByte(rgb[0]) << 16 | colorByte(rgb[1]) << 8 | colorByte(rgb[2]);

	const ITL_TEXTUREFRAME_IRP& frame = owner->texture.frame;
	const float v = (count & 1) == static_cast<int>(owner->stripPhase) ? frame.v0 : frame.v1;

	Pair across;
	Pair up;
	Vector offset = axes.get_i() * halfWidth;
	Vector corner = position - offset;
	across.left = g_beamBatch.add_vertex(corner.x, corner.y, corner.z, color, frame.u0, v);
	corner = position + offset;
	across.right = g_beamBatch.add_vertex(corner.x, corner.y, corner.z, color, frame.u1, v);

	offset = axes.get_j() * halfWidth;
	corner = position - offset;
	up.left = g_beamBatch.add_vertex(corner.x, corner.y, corner.z, color, frame.u0, v);
	corner = position + offset;
	up.right = g_beamBatch.add_vertex(corner.x, corner.y, corner.z, color, frame.u1, v);

	if (lastAcross.left != 0xFFFF)
	{
		if (properties->flags & BASICAPP_QUADTEXTURE)
		{
			// As shipped: the centre takes the middle of the whole texture,
			// not of the frame.
			const Vector middle = (position + previous) * 0.5f;
			const U16 centre = g_beamBatch.add_vertex(middle.x, middle.y, middle.z, color, 0.5f, 0.5f);
			g_beamBatch.add_triangle(lastAcross.left, lastAcross.right, centre);
			g_beamBatch.add_triangle(lastAcross.right, across.right, centre);
			g_beamBatch.add_triangle(across.right, across.left, centre);
			g_beamBatch.add_triangle(across.left, lastAcross.left, centre);
			g_beamBatch.add_triangle(lastUp.left, lastUp.right, centre);
			g_beamBatch.add_triangle(lastUp.right, up.right, centre);
			g_beamBatch.add_triangle(up.right, up.left, centre);
			g_beamBatch.add_triangle(up.left, lastUp.left, centre);
		}
		else
		{
			g_beamBatch.add_quad(lastAcross.left, lastAcross.right, across.left, across.right);
			g_beamBatch.add_quad(lastUp.left, lastUp.right, up.left, up.right);
		}
	}

	lastAcross = across;
	lastUp = up;
	previous = position;
	count++;
}

/*
 * The ribbon from its start point through the particles, newest first; a
 * particle closer than FLBEAMAPP_MIN_SECTION_DISTANCE to the last section
 * gets none. The start point is an attached "FLBeamField", else (without
 * BeamApp_DisablePlaceHolder) the place holder: where the motion between the
 * two newest particles leads back to at age 0. The start point takes the
 * newest particle's section and every later section the position of the
 * particle before it; with BeamApp_DupeFirstParticle the start point gets a
 * section of its own in front of the newest particle's.
 */
void FLBeamAppearance::fill_geometry()
{
	g_fxStatistics.beamFills++;

	const BeamParticle* newest = particles.head;
	bool hasStart = false;
	Vector start;

	for (const COMPTR<IFxField>& field : fields)
	{
		if (strcmp(field->class_name(), "FLBeamField") == 0)
		{
			// The field's position in the appearance's space.
			const Transform* fieldWorld;
			field->get_transform(FXTRANSFORM_WORLD, &fieldWorld);
			start = world.inverse_rotate_translate(fieldWorld->translation);
			hasStart = (newest->motion.position - start).magnitude_squared() > FLBEAMAPP_MIN_SECTION_DISTANCE;
			break;
		}
	}

	if (!hasStart)
	{
		if (particleCount < 2)
		{
			return;
		}

		const BeamParticle* second = newest->next;
		if ((properties->flags & BEAMAPP_DISABLEPLACEHOLDER) == 0)
		{
			const Vector delta = second->motion.position - newest->motion.position;
			if (delta.magnitude_squared() > FLBEAMAPP_MIN_SECTION_DISTANCE)
			{
				const float ratio = newest->age / (second->age - newest->age);
				start = newest->motion.position - delta * ratio;
				hasStart = true;
			}
		}
	}

	FLBeamStrip strip(this);

	// The particle whose position the next section takes: one behind when the
	// start point took the newest particle's section.
	const BeamParticle* placed = newest->next;
	const Vector* previous = &newest->motion.position;
	if (hasStart)
	{
		if (properties->flags & BEAMAPP_DUPEFIRSTPARTICLE)
		{
			strip.add_section(newest, start);
		}
		else
		{
			placed = newest;
			previous = &start;
		}
	}
	strip.add_section(newest, *previous);

	for (const BeamParticle* particle = newest->next; particle != nullptr; particle = particle->next)
	{
		if ((placed->motion.position - *previous).magnitude_squared() > FLBEAMAPP_MIN_SECTION_DISTANCE)
		{
			strip.add_section(particle, placed->motion.position);
			previous = &placed->motion.position;
		}
		placed = placed->next;
	}
}

/*
 * The render state of the batch: the blend, the texture and fill mode (none
 * and wireframe for BeamApp_LineAppearance) and the appearance's world in view
 * space. submit_batch puts the fill mode back after the draw.
 */
void FLBeamAppearance::set_batch_state()
{
	g_fxPipeline->set_render_state(D3DRS_SRCBLEND, properties->blend.source);
	g_fxPipeline->set_render_state(D3DRS_DESTBLEND, properties->blend.destination);

	const bool lines = (properties->flags & BEAMAPP_LINEAPPEARANCE) != 0;
	g_fxPipeline->set_texture_stage_texture(0, lines ? nullptr : reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(texture.frame.rp_texture_id)));

	g_fxPipeline->set_render_state(D3DRS_FILLMODE, lines ? D3DFILL_WIREFRAME : D3DFILL_SOLID);

	g_fxPipeline->set_modelview(g_fxCamera->get_inverse_transform() * world);
}

GENRESULT FLBeamAppearance::begin_batch(int vertexCount, int indexCount)
{
	return g_beamBatch.Begin(D3DPT_TRIANGLELIST, vertexCount, indexCount) ? GR_OK : GR_GENERIC;
}

GENRESULT FLBeamAppearance::append_to_batch()
{
	fill_geometry();
	return GR_OK;
}

GENRESULT FLBeamAppearance::submit_batch()
{
	if (g_beamBatch.End() != 0)
	{
		g_fxStatistics.batches++;
		U32 savedFillMode;
		g_fxPipeline->get_render_state(D3DRS_FILLMODE, &savedFillMode);
		set_batch_state();
		g_beamBatch.Draw();
		g_fxPipeline->set_render_state(D3DRS_FILLMODE, savedFillMode);
	}
	return GR_OK;
}

GENRESULT FLBeamAppearance::draw()
{
	if (particles.head == nullptr)
	{
		return GR_OK;
	}
	if (g_fxBatching)
	{
		FxAddToBatch(3, this);
		return GR_OK;
	}

	int vertexCount = 0;
	int indexCount = 0;
	get_vertex_count(&vertexCount);
	get_index_count(&indexCount);
	if (FLBeamAppearance::begin_batch(vertexCount, indexCount) == GR_OK)
	{
		FLBeamAppearance::append_to_batch();
		FLBeamAppearance::submit_batch();
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFLBeamAppearance()
{
	FxRegisterClass<FLBeamAppearance>("FLBeamAppearance");
}

void CreateFLBeamAppearancePool(int count)
{
	g_beamPool.create(count, sizeof(BeamParticle));
}

void DestroyFLBeamAppearancePool()
{
	g_beamPool.clear();
}
