#include "Appearances/FxParticleAppearance.h"

#include <math.h>
#include <new>

#include "FxRuntime.h"

/*
 * FxParticleAppearance.cpp
 *
 * The "FxParticleAppearance" class (FxParticleAppearance.h).
 */

// The particles of every FxParticleAppearance.
static FxPool g_effectParticlePool;

static const FxPropertyRow g_particleAppearanceRows[] =
{
	{ "ParticleApp_LifeName",			FXKEY_PARTICLEAPP_LIFENAME,				FXPROP_STRING,	0.0f,	0.0f },
	{ "ParticleApp_DeathName",			FXKEY_PARTICLEAPP_DEATHNAME,			FXPROP_STRING,	0.0f,	0.0f },
	{ "ParticleApp_UseDynamicRotation",	FXKEY_PARTICLEAPP_USEDYNAMICROTATION,	FXPROP_BOOL,	0.0f,	0.0f },
	{ "ParticleApp_SmoothRotation",		FXKEY_PARTICLEAPP_SMOOTHROTATION,		FXPROP_BOOL,	0.0f,	0.0f },
	{ nullptr,							0,										0,				0.0f,	1.0f }
};

// Whether a name property holds a name.
static bool HasName(const FxName& name)
{
	const char* text = name.text();
	return text != nullptr && text[0] != '\0';
}

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxParticleAppearancePropertySet::FxParticleAppearancePropertySet()
{
	lifeName.assign("");
	deathName.assign("");
}

GENRESULT FxParticleAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxAppearancePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_particleAppearanceRows, callback, context);
}

// The flag bit of a bool property of the class (0: not one of them).
static U32 ParticleFlagOf(U32 key)
{
	switch (key)
	{
	case FXKEY_PARTICLEAPP_USEDYNAMICROTATION:
		return PARTICLEAPP_USEDYNAMICROTATION;
	case FXKEY_PARTICLEAPP_SMOOTHROTATION:
		return PARTICLEAPP_SMOOTHROTATION;
	}
	return 0;
}

GENRESULT FxParticleAppearancePropertySet::get_bool(U32 key, bool* value)
{
	const U32 bit = ParticleFlagOf(key);
	if (bit == 0)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = (flags & bit) != 0;
	return GR_OK;
}

GENRESULT FxParticleAppearancePropertySet::set_bool(U32 key, bool value)
{
	const U32 bit = ParticleFlagOf(key);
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

GENRESULT FxParticleAppearancePropertySet::get_string(U32 key, const char** value)
{
	if (key == FXKEY_PARTICLEAPP_LIFENAME)
	{
		*value = lifeName.text();
		return GR_OK;
	}
	if (key == FXKEY_PARTICLEAPP_DEATHNAME)
	{
		*value = deathName.text();
		return GR_OK;
	}
	return ImpFxNodePropertySet::get_string(key, value);
}

GENRESULT FxParticleAppearancePropertySet::set_string(U32 key, const char* value)
{
	if (key == FXKEY_PARTICLEAPP_LIFENAME)
	{
		lifeName.assign(value);
		return GR_OK;
	}
	if (key == FXKEY_PARTICLEAPP_DEATHNAME)
	{
		deathName.assign(value);
		return GR_OK;
	}
	return ImpFxNodePropertySet::set_string(key, value);
}

//--------------------------------------------------------------------------//
// The particles
//--------------------------------------------------------------------------//

EffectParticle::EffectParticle(FxParticleAppearance* owner, const FxParticleMotion& motion, float age, float lifeSpan, IFxEffect* lifeEffect)
	: owner(owner), motion(motion), age(age), lifeSpan(lifeSpan), lifeEffect(lifeEffect)
{
	rotation.set_identity();
}

EffectParticle::~EffectParticle()
{
	if (lifeEffect != nullptr)
	{
		lifeEffect->remove_nodes(FXKIND_ALL);
	}
	if (deathEffect != nullptr)
	{
		deathEffect->remove_nodes(FXKIND_ALL);
	}
}

//--------------------------------------------------------------------------//
// The appearance
//--------------------------------------------------------------------------//

FxParticleAppearance::FxParticleAppearance()
{
}

FxParticleAppearance::~FxParticleAppearance()
{
	EffectParticle* particle = particles.head;
	while (particle != nullptr)
	{
		particle = erase_particle(particle);
	}
}

void FxParticleAppearance::copy_from(const FxParticleAppearance& other)
{
	ImpFxAppearance::copy_from(other);
	properties = other.properties;
}

GENRESULT FxParticleAppearance::clone(IFxNode** copy)
{
	DAComponent<FxParticleAppearance>* node = new DAComponent<FxParticleAppearance>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

void FxParticleAppearance::create_property_set()
{
	DAComponent<FxParticleAppearancePropertySet>* set = new DAComponent<FxParticleAppearancePropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	appearanceProperties = set;
	propertyImp = set;
}

GENRESULT FxParticleAppearance::emit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	// As shipped: the oldest particle makes room even when no effect is made
	// below.
	if (g_effectParticlePool.free_count() == 0)
	{
		EffectParticle* oldest = static_cast<EffectParticle*>(g_effectParticlePool.oldest());
		if (oldest == nullptr)
		{
			return GR_OK;	// a pool of 0 slots
		}
		oldest->owner->erase_particle(oldest);
	}

	if (HasName(properties->lifeName) && FxRuntime::effectLibrary != nullptr && FxRuntime::nodeLibrary != nullptr)
	{
		COMPTR<IFxEffect> effect;
		const U32 id = FxRuntime::nodeLibrary->name_hash(properties->lifeName.text());
		if (FxRuntime::effectLibrary->create_effect(this, id, effect) == GR_OK)
		{
			EffectParticle* particle = new (g_effectParticlePool.alloc()) EffectParticle(this, *motion, age, lifeSpan, effect);
			particles.push_back(particle);
			place_particle(particle, 0.0f);

			if (parameter != 0.0f)
			{
				effect->set_sparam(parameter);
			}
			if (intensity != 1.0f)
			{
				effect->set_lod(intensity);
			}
		}
	}
	return GR_OK;
}

EffectParticle* FxParticleAppearance::erase_particle(EffectParticle* particle)
{
	EffectParticle* following = particles.unlink(particle);
	particle->~EffectParticle();
	g_effectParticlePool.free(particle);
	return following;
}

GENRESULT FxParticleAppearance::set_parameter(float value)
{
	parameter = value;
	for (EffectParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		if (particle->lifeEffect != nullptr)
		{
			particle->lifeEffect->set_sparam(value);
		}
		if (particle->deathEffect != nullptr)
		{
			particle->deathEffect->set_sparam(value);
		}
	}
	return GR_OK;
}

GENRESULT FxParticleAppearance::set_intensity(float value)
{
	intensity = value;
	for (EffectParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		if (particle->lifeEffect != nullptr)
		{
			particle->lifeEffect->set_lod(value);
		}
		if (particle->deathEffect != nullptr)
		{
			particle->deathEffect->set_lod(value);
		}
	}
	return GR_OK;
}

GENRESULT FxParticleAppearance::get_bounding_sphere(FxSphere* sphere)
{
	int count = 0;
	FxSphere next;
	for (EffectParticle* particle = particles.head; particle != nullptr; particle = particle->next)
	{
		IFxEffect* effects[2] = { particle->lifeEffect, particle->deathEffect };
		for (IFxEffect* effect : effects)
		{
			if (effect == nullptr || effect->get_bounds(&next) != GR_OK)
			{
				continue;
			}
			if (count == 0)
			{
				*sphere = next;
			}
			else
			{
				FxGrowSphere(*sphere, next);
			}
			count++;
		}
	}
	return count != 0 ? GR_OK : GR_GENERIC;
}

GENRESULT FxParticleAppearance::update_transform(float seconds, const Transform* parentTransform)
{
	if (HasName(properties->deathName))
	{
		for (EffectParticle* particle = particles.head; particle != nullptr; particle = particle->next)
		{
			if (particle->deathEffect != nullptr || !(particle->age > particle->lifeSpan) ||
				FxRuntime::effectLibrary == nullptr || FxRuntime::nodeLibrary == nullptr)
			{
				continue;
			}

			const U32 id = FxRuntime::nodeLibrary->name_hash(properties->deathName.text());
			if (FxRuntime::effectLibrary->create_effect(this, id, particle->deathEffect) == GR_OK)
			{
				const Transform local(particle->motion.position);
				particle->deathEffect->set_transform(FXTRANSFORM_LOCAL, &local);
				if (parameter != 0.0f)
				{
					particle->deathEffect->set_sparam(parameter);
				}
				if (intensity != 1.0f)
				{
					particle->deathEffect->set_lod(intensity);
				}
			}
		}
	}
	return ImpFxAppearance::update_transform(seconds, parentTransform);
}

void FxParticleAppearance::place_particle(EffectParticle* particle, float seconds)
{
	particle->motion.position += seconds * particle->motion.velocity;

	Transform local;
	local.translation = particle->motion.position;
	if (properties->flags & PARTICLEAPP_USEDYNAMICROTATION)
	{
		// The turn that brings the y axis onto the direction of motion (about
		// x and a quarter turn about z when the motion is close to the y axis).
		const Vector& velocity = particle->motion.velocity;
		const float inverse = fast_inv_sqrt(velocity.y * velocity.y + velocity.x * velocity.x + velocity.z * velocity.z);
		const Vector direction(velocity.x * inverse, velocity.y * inverse, velocity.z * inverse);
		const float speed = fast_length(velocity);

		Quaternion target;
		if (fabs(direction.y) < 0.99f)
		{
			target = Quaternion(Vector(direction.z, 0.0f, -direction.x), static_cast<float>(acos(direction.y)));
		}
		else
		{
			const Quaternion turn(Vector(0.0f, -direction.z, direction.y), static_cast<float>(acos(direction.x)));
			const Quaternion quarter(Vector(0.0f, 0.0f, 1.0f), -90.0f * MUL_DEG_TO_RAD);
			target = turn * quarter;
		}

		if (properties->flags & PARTICLEAPP_SMOOTHROTATION)
		{
			// As shipped: a slow particle turns back towards no turn at all,
			// with a step that does not build up from update to update.
			float step;
			if (speed < 0.5f)
			{
				target.set_identity();
				step = seconds + 0.01f;
			}
			else
			{
				step = speed * seconds;
			}
			if (step > 1.0f)
			{
				step = 1.0f;
			}

			particle->rotation = slerp(particle->rotation, target, step);
			local.set_orientation(particle->rotation);
		}
		else
		{
			local.set_orientation(target);
		}
	}

	particle->lifeEffect->set_transform(FXTRANSFORM_LOCAL, &local);
}

GENRESULT FxParticleAppearance::update(float seconds)
{
	age += seconds;
	if (emitters == 0 && particles.head == nullptr)
	{
		flags |= FXNODE_EXPIRED;
	}

	// The fields act on the particles that are still alive.
	FxApplyFields(this, fields, particles.head, [](const EffectParticle* particle) { return particle->age < particle->lifeSpan; });

	EffectParticle* particle = particles.head;
	while (particle != nullptr)
	{
		if (particle->age <= particle->lifeSpan)
		{
			particle->age += seconds;
			if (particle->age > particle->lifeSpan)
			{
				// Its life is over: the effect's emitters stop.
				if (!particle->lifeEffect->lacks_nodes(FXKIND_ALL))
				{
					particle->lifeEffect->remove_nodes(FXKIND_EMITTER);
				}
			}
			else
			{
				place_particle(particle, seconds);
			}
		}
		else if (particle->lifeEffect->lacks_nodes(FXKIND_ALL) &&
			(particle->deathEffect == nullptr || particle->deathEffect->lacks_nodes(FXKIND_ALL)))
		{
			particle = erase_particle(particle);
			continue;
		}
		particle = particle->next;
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration and the particle pool
//--------------------------------------------------------------------------//

void RegisterFxParticleAppearance()
{
	FxRegisterClass<FxParticleAppearance>("FxParticleAppearance");
}

void CreateFxParticleAppearancePool(int count)
{
	g_effectParticlePool.create(count, sizeof(EffectParticle));
}

void DestroyFxParticleAppearancePool()
{
	g_effectParticlePool.clear();
}
