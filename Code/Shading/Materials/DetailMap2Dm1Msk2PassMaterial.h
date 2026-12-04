#pragma once

#ifndef DETAILMAP2DM1MSK2PASSMATERIAL_H
#define DETAILMAP2DM1MSK2PASSMATERIAL_H

#include "DetailMapMaterial.h"

/*
 * DetailMap2Dm1Msk2PassMaterial.h
 *
 * The DACOM "DetailMap2Dm1Msk2PassMaterial" component: a detail map material
 * whose diffuse texture alpha masks the detail texture, drawn in two alpha
 * tested passes. The first pass draws the diffuse texture with the detail
 * texture multiplied over it (as DetailMapMaterial does) where the alpha is
 * below 254; the second alpha blends the diffuse texture alone over that
 * where the alpha is above 1. When the hardware cannot verify the two passes,
 * or global material option 0 turns the detail texture off, the diffuse
 * texture is drawn in a single pass instead.
 *
 * apply does nothing: render sets up the state of each pass itself.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( DetailMap2Dm1Msk2PassMaterial, IS_AGGREGATE ) in
 * DetailMap2Dm1Msk2PassMaterial.cpp.
 */
#define CLSID_DetailMap2Dm1Msk2PassMaterial "DetailMap2Dm1Msk2PassMaterial"
struct DetailMap2Dm1Msk2PassMaterial : public DetailMapMaterialBase
{
	BEGIN_DACOM_MAP_INBOUND(DetailMap2Dm1Msk2PassMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	DetailMap2Dm1Msk2PassMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_num_passes)(U32* out_num_passes) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;

protected:

	// Sets the material, the texture stages and the render states of one pass
	// (0 or 1). Always returns true.
	bool apply_pass(U32 pass);

	U32		num_passes;			// 2, or 1 once verify has dropped the detail texture
	bool	detail_enabled;		// global material option 0, read in verify
	bool	use_detail_stage;	// the first pass sets up the detail texture stage
};

#endif // DETAILMAP2DM1MSK2PASSMATERIAL_H
