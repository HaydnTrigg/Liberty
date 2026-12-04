#pragma once

#ifndef CLOAKMATERIAL_H
#define CLOAKMATERIAL_H

#include "StandardMaterial.h"

/*
 * CloakMaterial.h
 *
 * The DACOM "CloakMaterial" component: the override material of a cloaking
 * object (IFLAppearance::get_material APPEARANCE_CLOAK). It draws a face group
 * with its own material (MaterialContext::material), its opacity multiplied
 * by the cloak's opacity, the value IFLAppearance::set_value gave the
 * object's root (a float), and alpha blended as soon as that falls below 1.
 * Without a face group material it draws its own texture.
 *
 * The standard options with an RGBA ambient colour. An aggregate DACOM
 * component; the registration hooks are emitted by DECLARE_MATERIAL in
 * CloakMaterial.cpp.
 */

#define CLSID_CloakMaterial "CloakMaterial"

struct CloakMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(CloakMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
};

#endif // CLOAKMATERIAL_H
