#include <DACOM.h>
#include "Material.h"
#include "DetailMapMaterial.h"

#include <MaterialLibrary.h>	// IsMaterialGlobalOptionSet

/*
 * DetailMapMaterial.cpp
 *
 * shading.dll - the DACOM "DetailMapMaterial" component, and the option
 * storage it shares with DetailMap2Dm1Msk2PassMaterial.
 */

//--------------------------------------------------------------------------//
// DetailMapMaterialBase
//--------------------------------------------------------------------------//

/*
 * The shipped constructors leave these three unset; initialize() gives them
 * their option defaults.
 */
DetailMapMaterialBase::DetailMapMaterialBase() :
	tile_rate(0.0f),
	flip_u(0),
	flip_v(0)
{
}

/*
 * The flip options are booleans kept in a U32: any value above zero (as a
 * signed number) is stored as 1, anything else as 0.
 */
BOOL DetailMapMaterialBase::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	const BOOL result = IMaterialImpl::set_material_option(option_index, option, value);

	if (option_index == OPTION_FLIP_U)
	{
		flip_u = static_cast<S32>(flip_u) > 0;
	}
	else if (option_index == OPTION_FLIP_V)
	{
		flip_v = static_cast<S32>(flip_v) > 0;
	}

	return result;
}

void DetailMapMaterialBase::fill_material_options(MATERIAL_OPTION* options, const char* detail_name_file, const char* detail_flags_file)
{
	MaterialOption_Set(&options[OPTION_AMBIENT_COLOR],				MOV_FLOAT3, 0, "Ac", "Ambient Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],				MOV_FLOAT3, 0, "Dc", "Diffuse Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionColorMax);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Diffuse Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Diffuse Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Diffuse Texture U Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Diffuse Texture V Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_FLIP_U],						MOV_U32, 0, "flip u", "Flip U ", nullptr, nullptr, MATERIAL_OPTION_U32(1));
	MaterialOption_Set(&options[OPTION_FLIP_V],						MOV_U32, 0, "flip v", "Flip V ", nullptr, nullptr, MATERIAL_OPTION_U32(1));
	MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, detail_name_file, "Detail Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, detail_flags_file, "Detail Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, detail_flags_file, "Detail Texture U Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, detail_flags_file, "Detail Texture V Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_TILE_RATE],					MOV_FLOAT, 0, "TileRate", "Tile Rate ", &g_materialOptionTileRate, g_materialOptionFloatMin, g_materialOptionFloatMax);
}

void* DetailMapMaterialBase::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_AMBIENT_COLOR:				return &d3d_material.Ambient;
	case OPTION_DIFFUSE_COLOR:				return &d3d_material.Diffuse;
	case OPTION_DIFFUSE_TEXTURE_NAME:		return &textures[TEXTURE_DIFFUSE].name;
	case OPTION_DIFFUSE_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DIFFUSE].wrap_mode;
	case OPTION_DIFFUSE_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DIFFUSE].address_u;
	case OPTION_DIFFUSE_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DIFFUSE].address_v;
	case OPTION_FLIP_U:						return &flip_u;
	case OPTION_FLIP_V:						return &flip_v;
	case OPTION_DETAIL_TEXTURE_NAME:		return &textures[TEXTURE_DETAIL].name;
	case OPTION_DETAIL_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DETAIL].wrap_mode;
	case OPTION_DETAIL_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DETAIL].address_u;
	case OPTION_DETAIL_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DETAIL].address_v;
	case OPTION_TILE_RATE:					return &tile_rate;
	}

	return nullptr;
}

/*
 * Stage 1 goes back to disabled, untransformed and on its own texture
 * coordinate set. Unlike IMaterialImpl::unapply this leaves per-vertex colour on.
 */
GENRESULT DetailMapMaterialBase::unapply(MaterialContext* context)
{
	reset_detail_stage();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// DetailMapMaterial
//--------------------------------------------------------------------------//

DetailMapMaterial::DetailMapMaterial() :
	detail_enabled(true),
	use_detail_stage(true)
{
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 DetailMapMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		fill_material_options(table.options, "Dm_name", "Dm_flags");
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* DetailMapMaterial::get_type_name(void)
{
	return CLSID_DetailMapMaterial;
}

GENRESULT DetailMapMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * The two-stage setup is tried first. When it does not verify, or the detail
 * texture is turned off globally, the detail texture is disconnected and the
 * material falls back to the diffuse stage alone.
 */
GENRESULT DetailMapMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	detail_enabled = IsMaterialGlobalOptionSet(GLOBAL_OPTION_DETAIL_TEXTURE);

	verify_textures();

	use_detail_stage = true;
	apply(nullptr);
	GENRESULT result = render_pipeline->verify_state();
	use_detail_stage = (result >= GR_OK);

	if (!use_detail_stage || !detail_enabled)
	{
		disconnect_texture(textures[TEXTURE_DETAIL]);

		// As shipped: the flags are only cleared after this apply, so when the
		// detail stage verified but is turned off globally, the state verified
		// here still includes it.
		apply(nullptr);
		use_detail_stage = false;
		detail_enabled = false;
		result = render_pipeline->verify_state();
	}

	unapply(nullptr);
	return result;
}

/*
 * Always opaque: alpha_blend only shows in get_flags.
 */
GENRESULT DetailMapMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
	set_texture_stage_states(0, g_stageModulate);

	U32 next_stage = 1;
	if (use_detail_stage)
	{
		set_stage_texture(1, textures[TEXTURE_DETAIL]);
		set_texture_stage_states(1, g_stageDetail);

		// The detail texture tiles over the first texture coordinate set,
		// whatever its own wrap mode says.
		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
		set_stage_tile_rate(1, tile_rate);

		next_stage = 2;
	}

	set_texture_stage_states(next_stage, g_stageDisable);
	set_render_states(g_renderOpaque);
	return GR_OK;
}

DECLARE_MATERIAL( DetailMapMaterial, IS_AGGREGATE );
