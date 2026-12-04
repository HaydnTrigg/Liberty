#pragma once

#ifndef DETAILMAPMATERIAL_H
#define DETAILMAPMATERIAL_H

#include "IMaterialImpl.h"

/*
 * DetailMapMaterial.h
 *
 * The DACOM "DetailMapMaterial" component: a lit diffuse texture with a detail
 * texture multiplied over it (MODULATE2X) in a second texture stage. The
 * detail texture uses the first texture coordinate set, scaled by the
 * "TileRate" option. The detail stage is dropped when the hardware cannot
 * verify it or when global material option 0 turns it off.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( DetailMapMaterial, IS_AGGREGATE ) in DetailMapMaterial.cpp.
 */

/*
 * What DetailMapMaterial and DetailMap2Dm1Msk2PassMaterial have in common: the
 * same thirteen options (only the file names of the detail texture options
 * differ) stored in the same members, and the same unapply. The shipped
 * vtables of the two classes share set_material_option and
 * get_material_option_ptr.
 */
struct DetailMapMaterialBase : public IMaterialImpl
{
	// The options, in table order.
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
		OPTION_DETAIL_TEXTURE_NAME,
		OPTION_DETAIL_TEXTURE_WRAP_MODE,
		OPTION_DETAIL_TEXTURE_ADDRESS_U,
		OPTION_DETAIL_TEXTURE_ADDRESS_V,
		OPTION_TILE_RATE,

		NUM_OPTIONS
	};

	// The textures, in option order.
	enum
	{
		TEXTURE_DIFFUSE,
		TEXTURE_DETAIL
	};

	DetailMapMaterialBase();

	// *** IMaterial methods ***

	DEFMETHOD(unapply)(MaterialContext* context) override;

	// *** IMaterialImpl methods ***

	BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	// Fills a class's option table; each class keeps a table of its own. The
	// detail texture options are stored in the two files named.
	static void fill_material_options(MATERIAL_OPTION* options, const char* detail_name_file, const char* detail_flags_file);

	float	tile_rate;		// "TileRate": scale of the detail texture coordinates
	U32		flip_u;			// "flip u" / "flip v": kept as 0 or 1; neither material reads them
	U32		flip_v;
};

#define CLSID_DetailMapMaterial "DetailMapMaterial"
struct DetailMapMaterial : public DetailMapMaterialBase
{
	BEGIN_DACOM_MAP_INBOUND(DetailMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	DetailMapMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;

protected:

	bool	detail_enabled;		// global material option 0, read in verify
	bool	use_detail_stage;	// apply sets up the detail texture stage
};

#endif // DETAILMAPMATERIAL_H
