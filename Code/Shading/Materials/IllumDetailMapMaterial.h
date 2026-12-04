#pragma once

#ifndef ILLUMDETAILMAPMATERIAL_H
#define ILLUMDETAILMAPMATERIAL_H

#include "IMaterialImpl.h"

/*
 * IllumDetailMapMaterial.h
 *
 * The DACOM "IllumDetailMapMaterial" component: a lit diffuse texture with a
 * tiled detail texture modulated over it, followed by a second, unlit pass
 * that blends the diffuse texture (with a second tiled detail texture) back
 * on top by its alpha - the self-illuminated parts of the surface.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( IllumDetailMapMaterial, IS_AGGREGATE ) in
 * IllumDetailMapMaterial.cpp.
 *
 * Also declares TwoPassDetailMapMaterial, the base it shares with
 * Masked2DetailMapMaterial.
 */

//--------------------------------------------------------------------------//
// TwoPassDetailMapMaterial
//--------------------------------------------------------------------------//

/*
 * What IllumDetailMapMaterial and Masked2DetailMapMaterial have in common: the
 * options (a diffuse texture "Dt" and two tiled detail textures "Dm0" and
 * "Dm1"), the members those are stored in and the pass count. Both draw in
 * two passes and set the state of each pass from render instead of apply;
 * verify drops them to a single pass when the hardware cannot verify both or
 * when global material option 0 turns the detail maps off.
 *
 * Not a component. The shipped vtables of the two classes point at the same
 * get_num_passes, get_flags, set_material_option and get_material_option_ptr.
 */
struct TwoPassDetailMapMaterial : public IMaterialImpl
{
	TwoPassDetailMapMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(get_num_passes)(U32* out_num_passes) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;

	// *** IMaterialImpl methods ***

	BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	enum
	{
		OPTION_AMBIENT_COLOR,
		OPTION_DIFFUSE_COLOR,
		OPTION_DIFFUSE_TEXTURE_NAME,
		OPTION_DIFFUSE_TEXTURE_WRAP_MODE,
		OPTION_DIFFUSE_TEXTURE_ADDRESS_U,
		OPTION_DIFFUSE_TEXTURE_ADDRESS_V,
		OPTION_FLIP_U,
		OPTION_FLIP_V,
		OPTION_DETAIL0_TEXTURE_NAME,
		OPTION_DETAIL0_TEXTURE_WRAP_MODE,
		OPTION_DETAIL0_TEXTURE_ADDRESS_U,
		OPTION_DETAIL0_TEXTURE_ADDRESS_V,
		OPTION_TILE_RATE0,
		OPTION_DETAIL1_TEXTURE_NAME,
		OPTION_DETAIL1_TEXTURE_WRAP_MODE,
		OPTION_DETAIL1_TEXTURE_ADDRESS_U,
		OPTION_DETAIL1_TEXTURE_ADDRESS_V,
		OPTION_TILE_RATE1,

		NUM_OPTIONS
	};

	enum
	{
		TEXTURE_DIFFUSE,
		TEXTURE_DETAIL0,
		TEXTURE_DETAIL1
	};

	// Fills a class's option table; each class keeps a table of its own.
	static void fill_material_options(MATERIAL_OPTION* options);

	// Reads global material option 0 into use_detail_maps.
	void update_use_detail_maps(void);

	float	tile_rate0;			// "TileRate0": texture coordinate scale of the Dm0 detail texture
	float	tile_rate1;			// "TileRate1": texture coordinate scale of the Dm1 detail texture
	S32		flip_u;				// "flip u" / "flip v": kept as 0 / 1, not used by either material
	S32		flip_v;
	U32		num_passes;			// 2, or 1 once verify has fallen back to a single pass
	bool	use_detail_maps;	// global material option 0; cleared when verify gives up on the detail maps
	bool	use_detail_stage;	// the Dm0 detail stage verified (only IllumDetailMapMaterial reads it)
};

//--------------------------------------------------------------------------//
// IllumDetailMapMaterial
//--------------------------------------------------------------------------//

#define CLSID_IllumDetailMapMaterial "IllumDetailMapMaterial"
struct IllumDetailMapMaterial : public TwoPassDetailMapMaterial
{
	BEGIN_DACOM_MAP_INBOUND(IllumDetailMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;

protected:

	// Sets the texture stages and render states of pass 0 or 1. Always returns
	// true.
	bool apply_pass(U32 pass);
};

#endif // ILLUMDETAILMAPMATERIAL_H
