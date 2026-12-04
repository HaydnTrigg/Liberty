#include "Fields/FxGravityField.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxGravityField.cpp
 *
 * The "FxGravityField" class (FxGravityField.h).
 */

static const FxPropertyRow g_gravityFieldRows[] =
{
	{ "GravityField_Gravity",	FXKEY_GRAVITYFIELD_GRAVITY,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ nullptr,					0,							0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxGravityFieldPropertySet::FxGravityFieldPropertySet()
{
	CreateAnimatedSingleRamp(9.8f, gravity);
}

GENRESULT FxGravityFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_gravityFieldRows, callback, context);
}

GENRESULT FxGravityFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	if (key != FXKEY_GRAVITYFIELD_GRAVITY)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = gravity;
	gravity->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The field
//--------------------------------------------------------------------------//

void FxGravityField::create_property_set()
{
	DAComponent<FxGravityFieldPropertySet>* set = new DAComponent<FxGravityFieldPropertySet>;
	properties = set;
	propertyImp = set;
	propertySet = set;
	set->Release();
}

void FxGravityField::copy_from(const FxGravityField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
}

GENRESULT FxGravityField::clone(IFxNode** copy)
{
	DAComponent<FxGravityField>* node = new DAComponent<FxGravityField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxGravityField::update(float seconds)
{
	advance(seconds);
	impulse = properties->gravity->sample(parameter, age) * seconds;
	return GR_OK;
}

GENRESULT FxGravityField::prepare(IFxAppearance* appearance)
{
	Transform toAppearance;
	get_relative_transform(appearance, &toAppearance);
	localGravity = toAppearance.rotate(Vector(0.0f, -impulse, 0.0f));
	return GR_OK;
}

GENRESULT FxGravityField::affect(FxParticleMotion* particle, float* particleAge)
{
	particle->velocity += localGravity;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxGravityField()
{
	FxRegisterClass<FxGravityField>("FxGravityField");
}
