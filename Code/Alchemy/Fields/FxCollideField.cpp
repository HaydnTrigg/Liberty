#include "Fields/FxCollideField.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"

/*
 * FxCollideField.cpp
 *
 * The "FxCollideField" class (FxCollideField.h).
 */

static const FxPropertyRow g_collideFieldRows[] =
{
	{ "CollideField_Reflectivity",	FXKEY_COLLIDEFIELD_REFLECTIVITY,	FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	1.0f },
	{ "CollideField_Width",			FXKEY_COLLIDEFIELD_WIDTH,			FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ "CollideField_Height",		FXKEY_COLLIDEFIELD_HEIGHT,			FXPROP_ANIMATED_SINGLE_RAMP,	0.0f,	FLT_MAX },
	{ nullptr,						0,									0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FxCollideFieldPropertySet::FxCollideFieldPropertySet()
{
	CreateAnimatedSingleRamp(0.7f, reflectivity);
	CreateAnimatedSingleRamp(10.0f, width);
	CreateAnimatedSingleRamp(10.0f, height);
}

GENRESULT FxCollideFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_collideFieldRows, callback, context);
}

GENRESULT FxCollideFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	switch (key)
	{
	case FXKEY_COLLIDEFIELD_REFLECTIVITY:
	case FXKEY_COLLIDEFIELD_REFLECTIVITY_ALIAS:
		*value = reflectivity;
		break;
	case FXKEY_COLLIDEFIELD_WIDTH:
	case FXKEY_COLLIDEFIELD_WIDTH_ALIAS:
		*value = width;
		break;
	case FXKEY_COLLIDEFIELD_HEIGHT:
	case FXKEY_COLLIDEFIELD_HEIGHT_ALIAS:
		*value = height;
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

void FxCollideField::create_property_set()
{
	DAComponent<FxCollideFieldPropertySet>* set = new DAComponent<FxCollideFieldPropertySet>;
	properties = set;
	propertyImp = set;
	propertySet = set;
	set->Release();
}

void FxCollideField::copy_from(const FxCollideField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
}

GENRESULT FxCollideField::clone(IFxNode** copy)
{
	DAComponent<FxCollideField>* node = new DAComponent<FxCollideField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FxCollideField::update(float seconds)
{
	advance(seconds);
	reflectivity = properties->reflectivity->sample(parameter, age);
	lastSeconds = seconds;
	return GR_OK;
}

GENRESULT FxCollideField::prepare(IFxAppearance* appearance)
{
	Transform toAppearance;
	get_relative_transform(appearance, &toAppearance);
	normal = toAppearance.rotate(Vector(0.0f, 1.0f, 0.0f));
	normal.normalize();
	point = toAppearance.rotate_translate(Vector(1.0f, 0.0f, 1.0f));
	offset = normal * 5.0f;
	return GR_OK;
}

/*
 * A particle bounces when the path from 5 units above it (along the normal)
 * to where this update's step takes it crosses the plane from above: it is
 * put where that path meets the plane, its velocity is mirrored at the plane
 * and scaled by the reflectivity, and it is moved against the new velocity
 * for the rest of the step. A particle moving along the normal (away from
 * the plane) is left alone.
 */
GENRESULT FxCollideField::affect(FxParticleMotion* particle, float* particleAge)
{
	const Vector raised = particle->position + offset;
	const float before = dot_product(raised - point, normal);
	if (before < 0.0f)
	{
		return GR_OK;
	}

	const Vector step = particle->velocity * lastSeconds;
	if (dot_product(step, normal) > 0.0f)
	{
		return GR_OK;
	}

	const Vector lowered = step - offset;
	const float after = dot_product(raised + lowered - point, normal);
	if (after > 0.0f)
	{
		return GR_OK;
	}

	const float crossing = before / (before - after);
	particle->position = lowered * crossing + raised;

	const float speed = particle->velocity.magnitude();
	if (speed > 0.001)
	{
		particle->velocity = reflection(normal, particle->velocity / speed);
		particle->velocity *= -(speed * reflectivity);
		particle->position -= particle->velocity * ((1.0f - crossing) * lastSeconds);
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFxCollideField()
{
	FxRegisterClass<FxCollideField>("FxCollideField");
}
