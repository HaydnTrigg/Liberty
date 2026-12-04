#pragma once

#ifndef SHADOWMATERIAL_H
#define SHADOWMATERIAL_H

#include "../FLMaterials.h"
#include "../ShadowTexture.h"

/*
 * ShadowMaterial.h
 *
 * The DACOM "ShadowMaterial" component: an override material
 * (IFLAppearance::get_material APPEARANCE_SHADOW) that draws a face group
 * with its own material (MaterialContext::material) with the shadow texture
 * projected on it (camera space positions): on the second texture stage of a
 * single pass material, else in a second, unlit pass over the first.
 *
 * No options. An aggregate DACOM component; the registration hooks are
 * emitted by DECLARE_MATERIAL in ShadowMaterial.cpp.
 */

#define CLSID_ShadowMaterial "ShadowMaterial"

struct ShadowMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(ShadowMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

protected:

	U32				num_passes = 0;		// the passes of the face group's material
	ShadowTexture	shadow;
};

#endif // SHADOWMATERIAL_H
