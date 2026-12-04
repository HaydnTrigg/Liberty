#pragma once

#ifndef MASKED2DETAILMAPMATERIAL_H
#define MASKED2DETAILMAPMATERIAL_H

#include "IllumDetailMapMaterial.h"		// TwoPassDetailMapMaterial

/*
 * Masked2DetailMapMaterial.h
 *
 * The DACOM "Masked2DetailMapMaterial" component: a lit diffuse texture whose
 * alpha masks between two tiled detail textures. The first pass draws the
 * surface with the first detail texture, the second blends the surface with
 * the second detail texture over it by the alpha. Falls back to the diffuse
 * texture alone in a single pass.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( Masked2DetailMapMaterial, IS_AGGREGATE ) in
 * Masked2DetailMapMaterial.cpp.
 */
#define CLSID_Masked2DetailMapMaterial "Masked2DetailMapMaterial"
struct Masked2DetailMapMaterial : public TwoPassDetailMapMaterial
{
	BEGIN_DACOM_MAP_INBOUND(Masked2DetailMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;

protected:

	// Sets the texture stages and render states of pass 0 or 1; with a single
	// pass, those of the fallback whatever the pass. Always returns true.
	bool apply_pass(U32 pass);
};

#endif // MASKED2DETAILMAPMATERIAL_H
