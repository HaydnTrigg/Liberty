#include "Fields/FxTurbulenceField.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxTurbulenceField.cpp
 *
 * The "FxTurbulenceField" class (FxTurbulenceField.h).
 */

static const FxPropertyRow g_turbulenceFieldRows[] =
{
	{ "TurbulenceField_Magnitude",	FXKEY_TURBULENCEFIELD_MAGNITUDE,	FXPROP_ANIMATED_SINGLE_RAMP,	-FLT_MAX,	FLT_MAX },
	{ "TurbulenceField_Approach",	FXKEY_TURBULENCEFIELD_APPROACH,		FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,		2.0f },
	{ nullptr,						0,									0,								0.0f,		1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxTurbulenceFieldPropertySet::FxTurbulenceFieldPropertySet()
{
	CreateAnimatedSingleRamp(1.0f, approach);
	CreateAnimatedSingleRamp(10.0f, magnitude);
}

GENRESULT FxTurbulenceFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_turbulenceFieldRows, callback, context);
}

GENRESULT FxTurbulenceFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_TURBULENCEFIELD_APPROACH:
		*value = approach;
		break;
	case FXKEY_TURBULENCEFIELD_MAGNITUDE:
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

void FxTurbulenceField::create_property_set()
{
	DAComponent<FxTurbulenceFieldPropertySet>* set = new DAComponent<FxTurbulenceFieldPropertySet>;
	properties = set;
	propertyImp = set;
	propertySet = set;
	set->Release();
}

void FxTurbulenceField::copy_from(const FxTurbulenceField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
}

GENRESULT FxTurbulenceField::clone(IFxNode** copy)
{
	DAComponent<FxTurbulenceField>* node = new DAComponent<FxTurbulenceField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxTurbulenceField::update(float seconds)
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

GENRESULT FxTurbulenceField::affect(FxParticleMotion* particle, float* particleAge)
{
	// A random direction drawn as FxRandomDirection draws it (a point of the
	// cube [-1, 1]^3, drawn y, x, z), normalised with its squared length
	// summed y * y + (x * x + z * z).
	const float y = (FxRandom() - 0.5f) * 2.0f;
	const float x = (FxRandom() - 0.5f) * 2.0f;
	const float z = (FxRandom() - 0.5f) * 2.0f;
	Vector direction(x, y, z);
	direction *= fast_inv_sqrt(y * y + (x * x + z * z));

	// Of a random speed; the velocity moves towards it by the share.
	direction *= FxRandom() * magnitude;
	particle->velocity = lerp(particle->velocity, direction, share);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxTurbulenceField()
{
	FxRegisterClass<FxTurbulenceField>("FxTurbulenceField");
}
