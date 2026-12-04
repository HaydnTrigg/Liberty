#include "Emitters/FxConeEmitter.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxConeEmitter.cpp
 *
 * The "FxConeEmitter" class (FxConeEmitter.h).
 */

static const FxPropertyRow g_coneEmitterRows[] =
{
	{ "ConeEmitter_MinRadius",	FXKEY_CONEEMITTER_MINRADIUS,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "ConeEmitter_MaxRadius",	FXKEY_CONEEMITTER_MAXRADIUS,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "ConeEmitter_MinSpread",	FXKEY_CONEEMITTER_MINSPREAD,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	90.0f },
	{ "ConeEmitter_MaxSpread",	FXKEY_CONEEMITTER_MAXSPREAD,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	90.0f },
	{ nullptr,					0,								0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxConeEmitterPropertySet::FxConeEmitterPropertySet()
{
	CreateAnimatedSingleRamp(0.0f, minRadius);
	CreateAnimatedSingleRamp(1.0f, maxRadius);
	CreateAnimatedSingleRamp(0.0f, minSpread);
	CreateAnimatedSingleRamp(0.0f, maxSpread);
}

GENRESULT FxConeEmitterPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxEmitterPropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_coneEmitterRows, callback, context);
}

GENRESULT FxConeEmitterPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_CONEEMITTER_MINRADIUS:
		*value = minRadius;
		break;
	case FXKEY_CONEEMITTER_MAXRADIUS:
		*value = maxRadius;
		break;
	case FXKEY_CONEEMITTER_MINSPREAD:
		*value = minSpread;
		break;
	case FXKEY_CONEEMITTER_MAXSPREAD:
		*value = maxSpread;
		break;
	default:
		return ImpFxEmitterPropertySet::get_animated_single_ramp(key, value);
	}
	(*value)->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The emitter
//--------------------------------------------------------------------------//

void FxConeEmitter::create_property_set()
{
	DAComponent<FxConeEmitterPropertySet>* set = new DAComponent<FxConeEmitterPropertySet>;
	propertySet = set;
	set->Release();
	propertyImp = set;
	properties = set;
	coneProperties = set;
}

void FxConeEmitter::copy_from(const FxConeEmitter& other)
{
	ImpFxEmitter::copy_from(other);
	coneProperties = other.coneProperties;
}

GENRESULT FxConeEmitter::clone(IFxNode** copy)
{
	DAComponent<FxConeEmitter>* node = new DAComponent<FxConeEmitter>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxConeEmitter::update(float seconds)
{
	const float time = age + seconds;

	minRadius = coneProperties->minRadius->sample(parameter, time);
	radiusRange = coneProperties->maxRadius->sample(parameter, time) - minRadius;
	minSpread = coneProperties->minSpread->sample(parameter, time) * MUL_DEG_TO_RAD;
	spreadRange = coneProperties->maxSpread->sample(parameter, time) * MUL_DEG_TO_RAD - minSpread;
	return ImpFxEmitter::update(seconds);
}

/*
 * One particle: a random direction of the cone, a random distance along it;
 * it moves along the direction at the pressure, has flown for its age, starts
 * from the emitter's place on its path and takes on the emitter's velocity.
 * Then into the appearance's space and to the appearance.
 */
GENRESULT FxConeEmitter::emit(float particleAge, const Vector* position, const Vector* velocity)
{
	FxParticleMotion motion;
	motion.velocity = FxConeDirection(minSpread, spreadRange);
	motion.position = motion.velocity * (FxRandom() * radiusRange + minRadius);
	motion.velocity *= pressure;
	motion.position += motion.velocity * particleAge;
	motion.position += *position;
	motion.velocity += *velocity;

	motion.velocity = toAppearance.rotate(motion.velocity);
	motion.position = toAppearance.rotate_translate(motion.position);

	const GENRESULT result = appearance->admit_particle(&motion, particleAge, particleLifeSpan);
	if (result < 0)
	{
		return result;
	}
	return appearance->emit_particle(&motion, particleAge, particleLifeSpan);
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxConeEmitter()
{
	FxRegisterClass<FxConeEmitter>("FxConeEmitter");
}
