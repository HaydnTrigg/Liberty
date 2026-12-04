#include "Emitters/FxCubeEmitter.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxCubeEmitter.cpp
 *
 * The "FxCubeEmitter" class (FxCubeEmitter.h).
 */

static const FxPropertyRow g_cubeEmitterRows[] =
{
	{ "CubeEmitter_Width",		FXKEY_CUBEEMITTER_WIDTH,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "CubeEmitter_Height",		FXKEY_CUBEEMITTER_HEIGHT,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "CubeEmitter_Depth",		FXKEY_CUBEEMITTER_DEPTH,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "CubeEmitter_MinSpread",	FXKEY_CUBEEMITTER_MINSPREAD,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	90.0f },
	{ "CubeEmitter_MaxSpread",	FXKEY_CUBEEMITTER_MAXSPREAD,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	90.0f },
	{ nullptr,					0,								0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxCubeEmitterPropertySet::FxCubeEmitterPropertySet()
{
	CreateAnimatedSingleRamp(5.0f, width);
	CreateAnimatedSingleRamp(5.0f, height);
	CreateAnimatedSingleRamp(5.0f, depth);
	CreateAnimatedSingleRamp(0.0f, minSpread);
	CreateAnimatedSingleRamp(15.0f, maxSpread);
}

GENRESULT FxCubeEmitterPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxEmitterPropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_cubeEmitterRows, callback, context);
}

GENRESULT FxCubeEmitterPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_CUBEEMITTER_WIDTH:
		*value = width;
		break;
	case FXKEY_CUBEEMITTER_HEIGHT:
		*value = height;
		break;
	case FXKEY_CUBEEMITTER_DEPTH:
		*value = depth;
		break;
	case FXKEY_CUBEEMITTER_MINSPREAD:
		*value = minSpread;
		break;
	case FXKEY_CUBEEMITTER_MAXSPREAD:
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

void FxCubeEmitter::create_property_set()
{
	DAComponent<FxCubeEmitterPropertySet>* set = new DAComponent<FxCubeEmitterPropertySet>;
	propertySet = set;
	set->Release();
	cubeProperties = set;
	properties = set;
	propertyImp = set;
}

void FxCubeEmitter::copy_from(const FxCubeEmitter& other)
{
	ImpFxEmitter::copy_from(other);
	cubeProperties = other.cubeProperties;
}

GENRESULT FxCubeEmitter::clone(IFxNode** copy)
{
	DAComponent<FxCubeEmitter>* node = new DAComponent<FxCubeEmitter>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxCubeEmitter::update(float seconds)
{
	const float time = age + seconds;

	width = cubeProperties->width->sample(parameter, time);
	height = cubeProperties->height->sample(parameter, time);
	depth = cubeProperties->depth->sample(parameter, time);
	minAngle = cubeProperties->minSpread->sample(parameter, time) * MUL_DEG_TO_RAD;
	angleRange = cubeProperties->maxSpread->sample(parameter, time) * MUL_DEG_TO_RAD - minAngle;
	return ImpFxEmitter::update(seconds);
}

/*
 * One particle: a random direction of the cone, a random point of the box
 * (up to Width, Height, Depth from the emitter along x, y, z; drawn y, x, z);
 * it moves along the direction at the pressure, has flown for its age, starts
 * from the emitter's place on its path and takes on the emitter's velocity.
 * Then into the appearance's space and to the appearance.
 */
GENRESULT FxCubeEmitter::emit(float particleAge, const Vector* position, const Vector* velocity)
{
	FxParticleMotion motion;
	motion.velocity = FxConeDirection(minAngle, angleRange);

	const float y = (FxRandom() - 0.5f) * height * 2.0f;
	const float x = (FxRandom() - 0.5f) * width * 2.0f;
	const float z = (FxRandom() - 0.5f) * depth * 2.0f;
	motion.position.set(x, y, z);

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

void RegisterFxCubeEmitter()
{
	FxRegisterClass<FxCubeEmitter>("FxCubeEmitter");
}
