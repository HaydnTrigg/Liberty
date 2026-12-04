#include <cfloat>

#include "ALIL/ImpFxEmitter.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxEmitter.cpp
 *
 * The emitter base (ImpFxEmitter.h): the emitter property set and the emission
 * loop.
 */

//--------------------------------------------------------------------------//
// ImpFxEmitterPropertySet
//--------------------------------------------------------------------------//

static const FxPropertyRow emitterPropertyRows[] =
{
	{ "Emitter_LODCurve",			FXKEY_EMITTER_LODCURVE,			FXPROP_RAMP_SINGLE_RAMP,		0.0f, 1.0f },
	{ "Emitter_InitialParticles",	FXKEY_EMITTER_INITIALPARTICLES,	FXPROP_INT,						0.0f, 1000.0f },
	{ "Emitter_Frequency",			FXKEY_EMITTER_FREQUENCY,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f, FLT_MAX },
	{ "Emitter_MaxParticles",		FXKEY_EMITTER_MAXPARTICLES,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f, FLT_MAX },
	{ "Emitter_EmitCount",			FXKEY_EMITTER_EMITCOUNT,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f, 5000.0f },
	{ "Emitter_InitLifeSpan",		FXKEY_EMITTER_INITLIFESPAN,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f, FLT_MAX },
	{ "Emitter_Pressure",			FXKEY_EMITTER_PRESSURE,			FXPROP_ANIMATED_SINGLE_RAMP,	-FLT_MAX, FLT_MAX },
	{ "Emitter_VelocityApproach",	FXKEY_EMITTER_VELOCITYAPPROACH,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f, 1.0f },
	{ nullptr,						0,								0,								0.0f, 1.0f }
};

ImpFxEmitterPropertySet::ImpFxEmitterPropertySet()
{
	CreateAnimatedSingleRamp(100.0f, frequency);
	CreateAnimatedSingleRamp(10000.0f, maxParticles);
	CreateAnimatedSingleRamp(2.0f, initLifeSpan);
	CreateAnimatedSingleRamp(10.0f, pressure);
	CreateAnimatedSingleRamp(0.0f, emitCount);
	CreateAnimatedSingleRamp(0.0f, velocityApproach);
	CreateRampSingleRamp(1.0f, lodCurve);
}

GENRESULT ImpFxEmitterPropertySet::init(const DACOMDESC* descriptor)
{
	const GENRESULT result = ImpFxNodePropertySet::init(descriptor);

	initialParticles = 0;
	CreateAnimatedSingleRamp(100.0f, frequency);
	CreateAnimatedSingleRamp(10000.0f, maxParticles);
	CreateAnimatedSingleRamp(2.0f, initLifeSpan);
	CreateAnimatedSingleRamp(10.0f, pressure);
	CreateAnimatedSingleRamp(0.0f, emitCount);
	CreateAnimatedSingleRamp(0.0f, velocityApproach);
	return result;
}

GENRESULT ImpFxEmitterPropertySet::enumerate(ENUMPROC callback, void* context)
{
	GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result == GR_OK)
	{
		result = enumerate_rows(emitterPropertyRows, callback, context);
	}
	return result;
}

GENRESULT ImpFxEmitterPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_EMITTER_FREQUENCY:
		*value = frequency;
		break;
	case FXKEY_EMITTER_MAXPARTICLES:
		*value = maxParticles;
		break;
	case FXKEY_EMITTER_EMITCOUNT:
		*value = emitCount;
		break;
	case FXKEY_EMITTER_PRESSURE:
		*value = pressure;
		break;
	case FXKEY_EMITTER_INITLIFESPAN:
		*value = initLifeSpan;
		break;
	case FXKEY_EMITTER_VELOCITYAPPROACH:
		*value = velocityApproach;
		break;
	default:
		return GR_DATA_NOT_FOUND;
	}
	(*value)->AddRef();
	return GR_OK;
}

GENRESULT ImpFxEmitterPropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	if (key == FXKEY_EMITTER_LODCURVE)
	{
		*value = lodCurve;
		(*value)->AddRef();
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxEmitterPropertySet::get_int(U32 key, int* value)
{
	if (key == FXKEY_EMITTER_INITIALPARTICLES)
	{
		*value = initialParticles;
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxEmitterPropertySet::set_int(U32 key, int value)
{
	if (key == FXKEY_EMITTER_INITIALPARTICLES)
	{
		initialParticles = value;
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

//--------------------------------------------------------------------------//
// ImpFxEmitter
//--------------------------------------------------------------------------//

GENRESULT ImpFxEmitter::set_appearance(IFxAppearance* newAppearance)
{
	appearance = newAppearance;
	needsReset = true;
	if (appearance != nullptr)
	{
		appearance->add_emitter();
	}
	return GR_OK;
}

GENRESULT ImpFxEmitter::set_flags(U32 value)
{
	if (appearance != nullptr && (value & FXNODE_DETACHED) != 0)
	{
		appearance->remove_emitter();
	}
	flags = value;
	return GR_OK;
}

/*
 * The particles due since the last update: Emitter_Frequency over the time
 * passed, the initial particles after set_appearance, the bursts of the
 * Emitter_EmitCount keys passed, scaled by Emitter_LODCurve at the intensity
 * (the fraction carries over) and limited by Emitter_MaxParticles. They are
 * spread back in time over the update and along the path the emitter moved
 * (unless the appearance shares the emitter's parent); with
 * Emitter_VelocityApproach the particles take on part of the emitter's
 * velocity.
 */
GENRESULT ImpFxEmitter::update(float seconds)
{
	advance(seconds);
	if (appearance == nullptr)
	{
		return GR_OK;
	}
	if (appearance->is_detached() || (flags & FXNODE_DETACHED) != 0)
	{
		appearance.free();
		return GR_OK;
	}

	get_relative_transform(appearance, &toAppearance);

	pressure = properties->pressure->sample(parameter, age);
	particleLifeSpan = properties->initLifeSpan->sample(parameter, age);
	const float rate = properties->frequency->sample(parameter, age);

	const float elapsed = age - lastTime;
	int count = static_cast<int>(elapsed * rate);
	if (needsReset)
	{
		count += properties->initialParticles;
		needsReset = false;
		lastPosition = world.translation;
	}

	// The bursts: every Emitter_EmitCount key from the last emission up to now.
	{
		COMPTR<IAnimatedSingle> bursts;
		properties->emitCount->get_key_curve(0, bursts);
		const int keys = bursts->get_key_count();
		for (int i = 0; i < keys; i++)
		{
			float time;
			if (bursts->get_key_time(i, &time) == GR_OK && !(time < lastTime))
			{
				if (time > age)
				{
					break;
				}

				FxAnimatedKey key = { 0.0f, 0.0f, 0.0f };
				if (bursts->get_key(i, &key) == GR_OK)
				{
					count = static_cast<int>(static_cast<float>(count) + key.value);
				}
			}
		}
	}

	remainder += properties->lodCurve->sample(parameter, intensity) * count;
	count = static_cast<int>(remainder);
	remainder -= static_cast<float>(count);
	if (count == 0)
	{
		if (rate == 0.0f)
		{
			lastTime = age;
		}
		return GR_OK;
	}

	Vector offset = world.inverse_rotate_translate(lastPosition);
	Vector velocity(0.0f, 0.0f, 0.0f);
	lastPosition = world.translation;

	Vector step;
	step.scale_by_reciprocal(offset, static_cast<float>(count));
	if (elapsed > 0.0f)
	{
		Vector direction;
		direction.scale_by_reciprocal(offset, -elapsed);
		const float approach = properties->velocityApproach->sample(parameter, age);
		velocity = direction * approach;
	}

	const float dt = 1.0f / static_cast<float>(count) * elapsed;
	float t = elapsed;
	if (appearance->get_parent() == parent)
	{
		step.set(0.0f, 0.0f, 0.0f);
		offset.set(0.0f, 0.0f, 0.0f);
	}

	const float limit = properties->maxParticles->sample(parameter, age);
	int particles = 0;
	appearance->get_particle_count(&particles);
	const float room = limit - particles;
	if (room < count)
	{
		count = static_cast<int>(room);
	}

	appearance->begin_emission();
	while (count > 0)
	{
		t -= dt;
		offset -= step;
		emit(t, &offset, &velocity);
		count--;
	}
	appearance->end_emission();
	lastTime += elapsed;
	return GR_OK;
}
