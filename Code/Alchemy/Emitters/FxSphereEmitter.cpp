#include "Emitters/FxSphereEmitter.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxSphereEmitter.cpp
 *
 * The "FxSphereEmitter" class (FxSphereEmitter.h).
 */

static const FxPropertyRow g_sphereEmitterRows[] =
{
	{ "SphereEmitter_MinRadius",	FXKEY_SPHEREEMITTER_MINRADIUS,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "SphereEmitter_MaxRadius",	FXKEY_SPHEREEMITTER_MAXRADIUS,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ nullptr,						0,								0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxSphereEmitterPropertySet::FxSphereEmitterPropertySet()
{
	CreateAnimatedSingleRamp(0.0f, minRadius);
	CreateAnimatedSingleRamp(1.0f, maxRadius);
}

GENRESULT FxSphereEmitterPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxEmitterPropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_sphereEmitterRows, callback, context);
}

GENRESULT FxSphereEmitterPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_SPHEREEMITTER_MINRADIUS:
		*value = minRadius;
		break;
	case FXKEY_SPHEREEMITTER_MAXRADIUS:
		*value = maxRadius;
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

void FxSphereEmitter::create_property_set()
{
	DAComponent<FxSphereEmitterPropertySet>* set = new DAComponent<FxSphereEmitterPropertySet>;
	propertySet = set;
	set->Release();
	propertyImp = set;
	properties = set;
	sphereProperties = set;
}

void FxSphereEmitter::copy_from(const FxSphereEmitter& other)
{
	ImpFxEmitter::copy_from(other);
	sphereProperties = other.sphereProperties;
}

GENRESULT FxSphereEmitter::clone(IFxNode** copy)
{
	DAComponent<FxSphereEmitter>* node = new DAComponent<FxSphereEmitter>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxSphereEmitter::update(float seconds)
{
	const float time = age + seconds;

	minRadius = sphereProperties->minRadius->sample(parameter, time);
	radiusRange = sphereProperties->maxRadius->sample(parameter, time) - minRadius;
	return ImpFxEmitter::update(seconds);
}

/*
 * One particle: a random direction, a random distance of the shell along it;
 * it moves along the direction at the pressure, has flown for its age, starts
 * from the emitter's place on its path and takes on the emitter's velocity.
 * Then into the appearance's space and to the appearance.
 */
GENRESULT FxSphereEmitter::emit(float particleAge, const Vector* position, const Vector* velocity)
{
	FxParticleMotion motion;
	FxRandomDirection(motion.velocity);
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

void RegisterFxSphereEmitter()
{
	FxRegisterClass<FxSphereEmitter>("FxSphereEmitter");
}
