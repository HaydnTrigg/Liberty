#pragma once

#ifndef EXCLUSIONZONEMATERIAL_H
#define EXCLUSIONZONEMATERIAL_H

#include "StandardMaterial.h"

/*
 * ExclusionZoneMaterial.h
 *
 * The DACOM "ExclusionZoneMaterial" component: the shells of the nebulae's
 * exclusion zones. Its texture modulated by the lit material colour, alpha
 * blended, with a white ambient light; the instance's engine user data, an
 * AppearanceColor (IFLAppearance.h), gives the ambient colour and the
 * opacity.
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in ExclusionZoneMaterial.cpp.
 */

#define CLSID_ExclusionZoneMaterial "ExclusionZoneMaterial"

struct ExclusionZoneMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(ExclusionZoneMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // EXCLUSIONZONEMATERIAL_H
