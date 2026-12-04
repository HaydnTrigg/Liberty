#include <algorithm>

#include "ALIL/ImpFxAppearance.h"
#include "ALIL/ImpFxCurves.h"

/*
 * ImpFxAppearance.cpp
 *
 * The appearance base (ImpFxAppearance.h): the attached fields, the emission
 * protocol that passes new particles through them, and the property set every
 * appearance's set derives from.
 */

//--------------------------------------------------------------------------//
// ImpFxAppearancePropertySet
//--------------------------------------------------------------------------//

ImpFxAppearancePropertySet::ImpFxAppearancePropertySet()
{
	CreateRampSingleRamp(1.0f, lodCurve);
}

GENRESULT ImpFxAppearancePropertySet::get_ramp_single_ramp(U32 key, IRampSingleRamp** value)
{
	if (key == FXKEY_BASICAPP_LODCURVE)
	{
		*value = lodCurve;
		(*value)->AddRef();
		return GR_OK;
	}
	return GR_DATA_NOT_FOUND;
}

GENRESULT ImpFxAppearancePropertySet::enumerate(ENUMPROC callback, void* context)
{
	return ImpFxNodePropertySet::enumerate(callback, context);
}

//--------------------------------------------------------------------------//
// ImpFxAppearance
//--------------------------------------------------------------------------//

void ImpFxAppearance::copy_from(const ImpFxAppearance& other)
{
	copy_property_set(other);
	appearanceProperties = other.appearanceProperties;
	fields = other.fields;
}

GENRESULT ImpFxAppearance::attach_field(IFxField* field)
{
	fields.push_back(COMPTR<IFxField>(field));
	return GR_OK;
}

// The first attachment of the field goes (and its reference with it). (The
// shipped code erased through an iterator to a local copy of the pointer
// instead of one into the vector, which writes over the stack: see BUGS.md.)
GENRESULT ImpFxAppearance::detach_field(IFxField* field)
{
	const auto attached = std::find_if(fields.begin(), fields.end(), [field](const COMPTR<IFxField>& entry)
	{
		return static_cast<IFxField*>(entry) == field;
	});
	if (attached != fields.end())
	{
		fields.erase(attached);
	}
	return GR_OK;
}

GENRESULT ImpFxAppearance::get_field(int index, IFxField** field)
{
	if (index >= 0 && index < static_cast<int>(fields.size()))
	{
		*field = fields[index];
		(*field)->AddRef();
		return GR_OK;
	}

	GENERAL_ERROR("Index range over.\n");
	return GR_GENERIC;
}

GENRESULT ImpFxAppearance::begin_emission()
{
	for (const COMPTR<IFxField>& field : fields)
	{
		field->prepare(this);
	}
	return GR_OK;
}

GENRESULT ImpFxAppearance::admit_particle(const FxParticleMotion* motion, float age, float lifeSpan)
{
	if (lifeSpan < 0.01)
	{
		return GR_GENERIC;
	}

	FxParticleMotion particle = *motion;
	float fieldAge = age;
	for (const COMPTR<IFxField>& field : fields)
	{
		field->affect(&particle, &fieldAge);
		if (fieldAge != age && fieldAge > lifeSpan)
		{
			return GR_GENERIC;
		}
	}
	return GR_OK;
}

GENRESULT ImpFxAppearance::end_emission()
{
	for (const COMPTR<IFxField>& field : fields)
	{
		field->end_pass();
	}
	return GR_OK;
}
