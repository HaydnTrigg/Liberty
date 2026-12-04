#include "Fields/FLDustField.h"

#include <float.h>

#include "ALIL/ImpFxCurves.h"
#include "Emitters/FxSphereEmitter.h"

/*
 * FLDustField.cpp
 *
 * The "FLDustField" class (FLDustField.h).
 */

static const FxPropertyRow g_dustFieldRows[] =
{
	{ "SphereEmitter_MaxRadius",	FXKEY_SPHEREEMITTER_MAXRADIUS,	FXPROP_ANIMATED_SINGLE_RAMP,	60.1f,	FLT_MAX },
	{ nullptr,						0,								0,								0.0f,	1.0f }
};

//--------------------------------------------------------------------------//
// The property set
//--------------------------------------------------------------------------//

FLDustFieldPropertySet::FLDustFieldPropertySet()
{
	CreateAnimatedSingleRamp(60.1f, radius);
}

GENRESULT FLDustFieldPropertySet::enumerate(ENUMPROC callback, void* context)
{
	const GENRESULT result = ImpFxNodePropertySet::enumerate(callback, context);
	if (result != GR_OK)
	{
		return result;
	}
	return enumerate_rows(g_dustFieldRows, callback, context);
}

GENRESULT FLDustFieldPropertySet::get_animated_single_ramp(U32 key, IAnimatedSingleRamp** value)
{
	if (key != FXKEY_SPHEREEMITTER_MAXRADIUS)
	{
		return GR_DATA_NOT_FOUND;
	}
	*value = radius;
	radius->AddRef();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The field
//--------------------------------------------------------------------------//

void FLDustField::create_property_set()
{
	DAComponent<FLDustFieldPropertySet>* set = new DAComponent<FLDustFieldPropertySet>;
	properties = set;
	propertyImp = set;
	propertySet = set;
	set->Release();
}

void FLDustField::copy_from(const FLDustField& other)
{
	ImpFxField::copy_from(other);
	properties = other.properties;
}

GENRESULT FLDustField::clone(IFxNode** copy)
{
	DAComponent<FLDustField>* node = new DAComponent<FLDustField>;
	node->copy_from(*this);
	*copy = node;
	return GR_OK;
}

GENRESULT FLDustField::update(float seconds)
{
	advance(seconds);
	radius = properties->radius->sample(parameter, age);
	radiusSquared = radius * radius;
	return GR_OK;
}

GENRESULT FLDustField::affect(FxParticleMotion* particle, float* particleAge)
{
	// As shipped: the particle's position (in the appearance's space) is
	// taken into the field's space through the field's world transform, not
	// through its transform relative to the appearance.
	const Vector local = world.inverse_rotate_translate(particle->position);

	const float distanceSquared = local.z * local.z + local.x * local.x + local.y * local.y;
	if (distanceSquared > radiusSquared)
	{
		*particleAge = FLT_MAX;
		return GR_GENERIC;
	}

	const float front = static_cast<float>(1.0 - (radius - local.z) / (radius + radius));
	float edge = 1.0f;
	if (local.z < 0.0f)
	{
		const float inner = radiusSquared * 0.8f;
		if (distanceSquared > inner)
		{
			edge = 1.0f - (distanceSquared - inner) / (radiusSquared - inner);
		}
	}
	*particleAge = front * edge * 10.0f;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Registration
//--------------------------------------------------------------------------//

void RegisterFLDustField()
{
	FxRegisterClass<FLDustField>("FLDustField");
}
