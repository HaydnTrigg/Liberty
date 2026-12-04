#include "ALIL/ImpFxField.h"

/*
 * ImpFxField.cpp
 *
 * The field base (ImpFxField.h) and the property set of the fields that have
 * no properties of their own.
 */

// The class-less field property set: the node's properties only.
class FxFieldPropertySet : public ImpFxNodePropertySet
{
};

void ImpFxField::create_property_set()
{
	DAComponent<FxFieldPropertySet>* set = new DAComponent<FxFieldPropertySet>;
	propertyImp = set;
	propertySet = set;
	set->Release();
}
