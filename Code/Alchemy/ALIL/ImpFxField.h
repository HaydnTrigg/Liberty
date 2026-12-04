#pragma once

#ifndef IMPFXFIELD_H
#define IMPFXFIELD_H

#include "ALIL/ImpFxNode.h"

/*
 * ImpFxField.h
 *
 * The base of the field classes (FxAirField, FxCollideField, FxGravityField,
 * FxRadialField, FxTurbulenceField, FLBeamField, FLDustField). A field is
 * attached to appearances; before an appearance passes its particles through
 * the field's affect it calls prepare with itself, after them end_pass.
 * (ImpFxField.cpp)
 */

class ImpFxField : public ImpFxNode<IFxField>
{
public:
	BEGIN_DACOM_MAP_INBOUND(ImpFxField)
	DACOM_INTERFACE_ENTRY2(IID_IFxField, IFxField)
	DACOM_INTERFACE_ENTRY2(IID_IFxNode, IFxField)
	DACOM_INTERFACE_ENTRY2(IID_IDAComponent, IFxField)
	END_DACOM_MAP()

	ImpFxField()
	{
		kindField = 1;
	}

	// The node's property set of another field (a clone's start).
	void copy_from(const ImpFxField& other)
	{
		copy_property_set(other);
	}

	// The class-less field property set (the node's properties only).
	void create_property_set() override;

	// IFxNode
	int DACOM_API get_class_id() override { return 200; }

	// IFxField
	GENRESULT DACOM_API end_pass() override { return GR_OK; }
};

#endif // IMPFXFIELD_H
