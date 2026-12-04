#include "Fields/FxAirField.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxAirField.cpp
 *
 * The "FxAirField" class (FxAirField.h).
 */

static const FxPropertyRow g_airFieldRows[] =
{
	{ "AirField_Magnitude",	FXKEY_AIRFIELD_MAGNITUDE,	FXPROP_ANIMATED_SINGLE_RAMP,	-FLT_MAX,	FLT_MAX },
	{ "AirField_Approach",	FXKEY_AIRFIELD_APPROACH,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,		2.0f },
	{ nullptr,				0,							0,								0.0f,		1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxAirFieldPropertySet::FxAirFieldPropertySet()
{
	CreateAnimatedSingleRamp(1.0f, approach);
	CreateAnimatedSingleRamp(1.0f, magnitude);
}

GENRESULT FxAirFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_airFieldRows, callback, context);
}

GENRESULT FxAirFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_AIRFIELD_APPROACH:
		*value = approach;
		break;
	case FXKEY_AIRFIELD_MAGNITUDE:
		*value = magnitude;
		break;
	default:
		return GR_DATA_NOT_FOUND;
	}
	(*value)->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The field
//--------------------------------------------------------------------------//

void FxAirField::create_property_set()
{
	DAComponent<FxAirFieldPropertySet>* set = new DAComponent<FxAirFieldPropertySet>;
	properties = set;
	propertyImp = set;
	propertySet = set;
	set->Release();
}

void FxAirField::copy_from(const FxAirField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
	target = other.target;
}

GENRESULT FxAirField::clone(IFxNode** copy)
{
	DAComponent<FxAirField>* node = new DAComponent<FxAirField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxAirField::update(float seconds)
{
	advance(seconds);
	const float approach = properties->approach->sample(parameter, age);
	magnitude = properties->magnitude->sample(parameter, age);
	share = seconds * approach * 4.0f;
	if (share > 1.0f)
	{
		share = 1.0f;
	}
	return GR_OK;
}

GENRESULT FxAirField::prepare(IFxAppearance* appearance)
{
	Transform toAppearance;
	get_relative_transform(appearance, &toAppearance);
	target = toAppearance.rotate(Vector(0.0f, magnitude, 0.0f));
	return GR_OK;
}

GENRESULT FxAirField::affect(FxParticleMotion* particle, float* particleAge)
{
	particle->velocity = lerp(particle->velocity, target, share);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxAirField()
{
	FxRegisterClass<FxAirField>("FxAirField");
}
