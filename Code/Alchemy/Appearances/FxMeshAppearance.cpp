#include "Appearances/FxMeshAppearance.h"

#include <new>

#include "ALIL/ImpFxCurves.h"
#include "FxRuntime.h"

/*
 * FxMeshAppearance.cpp
 *
 * The "FxMeshAppearance" class (FxMeshAppearance.h).
 */

// The particles of every FxMeshAppearance.
static FxPool g_meshPool;

static const FxPropertyRow g_meshAppearanceRows[] =
{
	{ "MeshApp_MeshId",					FXKEY_MESHAPP_MESHID,				FXPROP_INT,			0.0f,	0.0f },
	{ "MeshApp_MeshName",				FXKEY_MESHAPP_MESHNAME,				FXPROP_STRING,		0.0f,	0.0f },
	{ "MeshApp_UseParticleTransform",	FXKEY_MESHAPP_USEPARTICLETRANSFORM,	FXPROP_BOOL,		0.0f,	0.0f },
	{ "MeshApp_ParticleTransform",		FXKEY_MESHAPP_PARTICLETRANSFORM,	FXPROP_TRANSFORM,	0.0f,	0.0f },
	{ nullptr,							0,									0,					0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxMeshAppearancePropertySet::FxMeshAppearancePropertySet()
{
	meshName.assign("");
	IAnimatedTransform* created = NewAnimatedTransform();
	particleTransform = created;
	created->Release();
}

// As shipped: Appearance_LODCurve is not among the rows.
GENRESULT FxMeshAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_meshAppearanceRows, callback, context);
}

GENRESULT FxMeshAppearancePropertySet::get_transform(U32 key, IAnimatedTransform** value)
{
	if (key == FXKEY_MESHAPP_PARTICLETRANSFORM)
	{
		*value = particleTransform;
		particleTransform->AddRef();
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_transform(key, value);
}

GENRESULT FxMeshAppearancePropertySet::get_bool(U32 key, bool* value)
{
	if (key != FXKEY_MESHAPP_USEPARTICLETRANSFORM)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = useParticleTransform;
	return GR_OK;
}

GENRESULT FxMeshAppearancePropertySet::set_bool(U32 key, bool value)
{
	if (key != FXKEY_MESHAPP_USEPARTICLETRANSFORM)
	{
		return GR_DATA_NOT_FOUND;
	}
	useParticleTransform = value;
	return GR_OK;
}

GENRESULT FxMeshAppearancePropertySet::get_int(U32 key, int* value)
{
	if (key != FXKEY_MESHAPP_MESHID)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = meshId;
	return GR_OK;
}

GENRESULT FxMeshAppearancePropertySet::set_int(U32 key, int value)
{
	if (key != FXKEY_MESHAPP_MESHID)
	{
		return GR_DATA_NOT_FOUND;
	}
	meshId = value;
	return GR_OK;
}

GENRESULT FxMeshAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_MESHAPP_MESHNAME)
	{
		*value = meshName.text();
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxMeshAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_MESHAPP_MESHNAME)
	{
		meshName.assign(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

//--------------------------------------------------------------------------//
// The appearance
//--------------------------------------------------------------------------//

FxMeshAppearance::FxMeshAppearance()
{
}

FxMeshAppearance::~FxMeshAppearance()
{
	MeshParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxMeshAppearance::copy_from(const FxMeshAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FxMeshAppearance::clone(IFxNode** copy)
{
	DAComponent<FxMeshAppearance>* node = new DAComponent<FxMeshAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxMeshAppearance::create_property_set()
{
	DAComponent<FxMeshAppearancePropertySet>* set = new DAComponent<FxMeshAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

Transform FxMeshAppearance::particle_transform(const Vector& position, float t) const
{
	Transform sample;
	properties->particleTransform->sample(parameter, t, &sample);
	return world * Transform(position) * sample;
}

GENRESULT FxMeshAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (g_meshPool.free_count() == 0)
	{
		MeshParticle* oldest = static_cast<MeshParticle*>(g_meshPool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	IFxMeshFactory* factory = FxRuntime::meshFactory;
	if (factory == nullptr)
	{
		return GR_OK;
	}

	COMPTR<IFxMesh> mesh;
	if (factory->create(properties->meshId, properties->meshName.text(), world.rotate_translate(motion->position), mesh) != GR_OK)
	{
		return GR_OK;
	}
	if (properties->useParticleTransform)
	{
		mesh->set_transform(particle_transform(motion->position, age / lifeSpan));
	}

	MeshParticle* particle = new (g_meshPool.alloc()) MeshParticle;
	particle->owner = this;
	particle->motion = *motion;
	particle->age = age;
	particle->lifeSpan = lifeSpan;
	particle->invLifeSpan = 1.0f / lifeSpan;
	particle->mesh = mesh;
	particleCount++;
	particles.push_back(particle);
	return GR_OK;
}

MeshParticle* FxMeshAppearance::erase_particle(MeshParticle* particle)
{
	MeshParticle* following = particles.unlink(particle);
	particleCount--;
	IFxMesh* mesh = particle->mesh;
	if (mesh != nullptr)
	{
		mesh->destroy();
	}
	particle->~MeshParticle();
	g_meshPool.free(particle);
	return following;
}

GENRESULT FxMeshAppearance::get_particle_count(int* count)
{
	*count = particleCount;
	return GR_OK;
}

GENRESULT FxMeshAppearance::get_bounding_sphere(FxSphere* sphere)
{
	MeshParticle* first = particles.head;
	if (first == nullptr)
	{
		return static_cast<GENRESULT>(-1);
	}

	sphere->center = first->motion.position;
	sphere->radius = 0.0f;
	for (MeshParticle* particle = first->next; particle != nullptr; particle = particle->next)
	{
		FxGrowSphere(*sphere, FxSphere(particle->motion.position, 0.0f));
	}

	sphere->center = world.rotate_translate(sphere->center);
	return GR_OK;
}

GENRESULT FxMeshAppearance::update_transform(float seconds, const Transform* parentTransform)
{
	const GENRESULT result = ImpFxAppearance::update_transform(seconds, parentTransform);
	if (result != GR_OK)
	{
		return result;
	}

	for (MeshParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		IFxMesh* mesh = particle->mesh;
		if (mesh == nullptr)
		{
			continue;
		}
		if (properties->useParticleTransform)
		{
			mesh->set_transform(particle_transform(particle->motion.position, particle->age / particle->lifeSpan));
		}
		else
		{
			Transform transform = mesh->get_transform();
			transform.translation = world.rotate_translate(particle->motion.position);
			mesh->set_transform(transform);
		}
	}
	return result;
}

GENRESULT FxMeshAppearance::update(float seconds)
{
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	FxApplyFields(this, fields, particles.head);

	// The particles age and move with their meshes; the ones past their life
	// span go.
	MeshParticle* particle = particles.head;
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
			particle->mesh->update(seconds);
			particle = particle->next;
		}
	}
	return GR_OK;
}

GENRESULT FxMeshAppearance::draw()
{
	for (MeshParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		particle->mesh->render(g_fxCamera);
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxMeshAppearance()
{
	FxRegisterClass<FxMeshAppearance>("FxMeshAppearance");
}

void CreateFxMeshAppearancePool(int count)
{
	g_meshPool.create(count, sizeof(MeshParticle));
}

void DestroyFxMeshAppearancePool()
{
	g_meshPool.clear();
}
