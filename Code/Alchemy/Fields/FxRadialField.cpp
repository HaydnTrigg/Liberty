#include "Fields/FxRadialField.h"

#include <float.h>
#include <math.h>

#include "ALIL/ImpFxCurves.h"
#include "ALIL/ImpFxRamp.h"

/*
 * FxRadialField.cpp
 *
 * The "FxRadialField" class (FxRadialField.h).
 */

static const FxPropertyRow g_radialFieldRows[] =
{
	{ "RadialField_Radius",			FXKEY_RADIALFIELD_RADIUS,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,		FLT_MAX },
	{ "RadialField_Attenuation",	FXKEY_RADIALFIELD_ATTENUATION,	FXPROP_RAMP_SINGLE_RAMP,		-1.0f,		1.0f },
	{ "RadialField_Magnitude",		FXKEY_RADIALFIELD_MAGNITUDE,	FXPROP_ANIMATED_SINGLE_RAMP,	-FLT_MAX,	FLT_MAX },
	{ "RadialField_Approach",		FXKEY_RADIALFIELD_APPROACH,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,		10.0f },
	{ nullptr,						0,								0,								0.0f,		1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxRadialFieldPropertySet::FxRadialFieldPropertySet()
{
	CreateAnimatedSingleRamp(10.0f, magnitude);
	CreateAnimatedSingleRamp(0.3f, approach);
	CreateAnimatedSingleRamp(50.0f, radius);
	CreateRampSingleRamp(1.0f, attenuation);

	// The attenuation eases from 1 at the centre to 0.001 at the radius.
	COMPTR<IRampSingle> curve;
	attenuation->get_key_curve(0, curve);
	const float edge = 0.001f;
	curve->add_key(1.0f, &edge);
	curve->set_easing(FXEASE_OUT);
}

GENRESULT FxRadialFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_radialFieldRows, callback, context);
}

GENRESULT FxRadialFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_RADIALFIELD_RADIUS:
		*value = radius;
		break;
	case FXKEY_RADIALFIELD_MAGNITUDE:
		*value = magnitude;
		break;
	case FXKEY_RADIALFIELD_APPROACH:
		*value = approach;
		break;
	default:
		return GR_DATA_NOT_FOUND;
	}
	(*value)->AddRef();
	return GR_OK;
}

GENRESULT FxRadialFieldPropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	if (key != FXKEY_RADIALFIELD_ATTENUATION)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = attenuation;
	attenuation->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The field
//--------------------------------------------------------------------------//

void FxRadialField::create_property_set()
{
	DAComponent<FxRadialFieldPropertySet>* set = new DAComponent<FxRadialFieldPropertySet>;
	propertySet = set;
	set->Release();
	properties = set;
	propertyImp = set;
}

void FxRadialField::copy_from(const FxRadialField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
}

GENRESULT FxRadialField::clone(IFxNode** copy)
{
	DAComponent<FxRadialField>* node = new DAComponent<FxRadialField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxRadialField::update(float seconds)
{
	advance(seconds);

	float radius = properties->radius->sample(parameter, age);
	if (radius < 0.001)
	{
		radius = 0.001f;
	}
	invRadius = 1.0f / radius;

	const float approach = properties->approach->sample(parameter, age);
	negMagnitude = -properties->magnitude->sample(parameter, age);

	blend = seconds * approach * 4.0f;
	if (blend > 1.0f)
	{
		blend = 1.0f;
	}
	return GR_OK;
}

GENRESULT FxRadialField::prepare(IFxAppearance* appearance)
{
	Transform toAppearance;
	get_relative_transform(appearance, &toAppearance);
	center = toAppearance.translation;
	return GR_OK;
}

GENRESULT FxRadialField::affect(FxParticleMotion* particle, float* particleAge)
{
	Vector offset = center - particle->position;
	float distance = sqrtf(dot_product(offset, offset)) * invRadius;
	if (distance > 1.0f)
	{
		distance = 1.0f;
	}

	offset *= properties->attenuation->sample(parameter, distance) * negMagnitude;
	particle->velocity = lerp(particle->velocity, offset, blend);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxRadialField()
{
	FxRegisterClass<FxRadialField>("FxRadialField");
}
