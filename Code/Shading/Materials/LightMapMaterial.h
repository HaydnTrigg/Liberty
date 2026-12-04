#pragma once

#ifndef LIGHTMAPMATERIAL_H
#define LIGHTMAPMATERIAL_H

#include "IMaterialImpl.h"

/*
 * LightMapMaterial.h
 *
 * The DACOM "LightMapMaterial" component (material type "LightMap"): one
 * unlit texture multiplied into the frame buffer with DESTCOLOR / ZERO
 * blending, drawn with the depth test set to LESSEQUAL (which lets it pass
 * against geometry already in the depth buffer at the same depth). It always
 * reports itself as translucent.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( LightMapMaterial, IS_AGGREGATE ) in LightMapMaterial.cpp.
 */
#define CLSID_LightMapMaterial "LightMap"
struct LightMapMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(LightMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;
};

#endif // LIGHTMAPMATERIAL_H
