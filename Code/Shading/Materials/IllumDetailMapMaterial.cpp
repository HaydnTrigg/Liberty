#include <DACOM.h>
#include "Material.h"
#include "IllumDetailMapMaterial.h"

#include <MaterialLibrary.h>	// IsMaterialGlobalOptionSet

/*
 * IllumDetailMapMaterial.cpp
 *
 * shading.dll - the DACOM "IllumDetailMapMaterial" component, and
 * TwoPassDetailMapMaterial, the base it shares with Masked2DetailMapMaterial.
 */

// Render states of the second pass: unlit, SRCALPHA / INVSRCALPHA blending.
static const MaterialState g_renderUnlitAlphaBlend[] =
{
	{ D3DRS_LIGHTING,			FALSE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	TRUE },
	{ D3DRS_SRCBLEND,			D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND,			D3DBLEND_INVSRCALPHA },
	{ 0, 0 }
};

//--------------------------------------------------------------------------//
// TwoPassDetailMapMaterial
//--------------------------------------------------------------------------//

/*
 * The option members are left for initialize to set from the option defaults.
 */
TwoPassDetailMapMaterial::TwoPassDetailMapMaterial() :
	tile_rate0(0.0f),
	tile_rate1(0.0f),
	flip_u(0),
	flip_v(0),
	num_passes(2),
	use_detail_maps(true),
	use_detail_stage(true)
{
}

void TwoPassDetailMapMaterial::fill_material_options(MATERIAL_OPTION* options)
{
	MaterialOption_Set(&options[OPTION_AMBIENT_COLOR],				MOV_FLOAT3, 0, "Ac", "Ambient Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],				MOV_FLOAT3, 0, "Dc", "Diffuse Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Diffuse Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Diffuse Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Diffuse Texture U Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Diffuse Texture V Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_FLIP_U],						MOV_U32, 0, "flip u", "Flip U ", nullptr, nullptr, MATERIAL_OPTION_U32(1));
	MaterialOption_Set(&options[OPTION_FLIP_V],						MOV_U32, 0, "flip v", "Flip V ", nullptr, nullptr, MATERIAL_OPTION_U32(1));
	MaterialOption_Set(&options[OPTION_DETAIL0_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dm0_name", "Detail Texture Alpha0 Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL0_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dm0_flags", "Detail Texture Alpha0 Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL0_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dm0_flags", "Detail Texture Alpha0 U Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL0_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dm0_flags", "Detail Texture Alpha0 V Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_TILE_RATE0],					MOV_FLOAT, 0, "TileRate0", "Tile Rate Alpha0", &g_materialOptionTileRate, g_materialOptionFloatMin, g_materialOptionFloatMax);
	MaterialOption_Set(&options[OPTION_DETAIL1_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dm1_name", "Detail Texture Alpha1 Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL1_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dm1_flags", "Detail Texture Alpha1 Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL1_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dm1_flags", "Detail Texture Alpha1 U Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_DETAIL1_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dm1_flags", "Detail Texture Alpha1 V Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[OPTION_TILE_RATE1],					MOV_FLOAT, 0, "TileRate1", "Tile Rate Alpha1", &g_materialOptionTileRate, g_materialOptionFloatMin, g_materialOptionFloatMax);
}

void* TwoPassDetailMapMaterial::get_material_option_ptr(U32 option_index)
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
	case OPTION_DETAIL0_TEXTURE_NAME:		return &textures[TEXTURE_DETAIL0].name;
	case OPTION_DETAIL0_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DETAIL0].wrap_mode;
	case OPTION_DETAIL0_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DETAIL0].address_u;
	case OPTION_DETAIL0_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DETAIL0].address_v;
	case OPTION_TILE_RATE0:					return &tile_rate0;
	case OPTION_DETAIL1_TEXTURE_NAME:		return &textures[TEXTURE_DETAIL1].name;
	case OPTION_DETAIL1_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DETAIL1].wrap_mode;
	case OPTION_DETAIL1_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DETAIL1].address_u;
	case OPTION_DETAIL1_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DETAIL1].address_v;
	case OPTION_TILE_RATE1:					return &tile_rate1;
	}

	return nullptr;
}

/*
 * The flip options are normalised to 0 / 1 after the usual store. The shipped
 * method returns nothing meaningful; no caller looks at the result.
 */
BOOL TwoPassDetailMapMaterial::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	const BOOL result = IMaterialImpl::set_material_option(option_index, option, value);

	if (option_index == OPTION_FLIP_U)
	{
		flip_u = (flip_u > 0);
	}
	else if (option_index == OPTION_FLIP_V)
	{
		flip_v = (flip_v > 0);
	}

	return result;
}

void TwoPassDetailMapMaterial::update_use_detail_maps(void)
{
	use_detail_maps = IsMaterialGlobalOptionSet(GLOBAL_OPTION_DETAIL_TEXTURE);
}

GENRESULT TwoPassDetailMapMaterial::get_num_passes(U32* out_num_passes)
{
	*out_num_passes = num_passes;
	return GR_OK;
}

GENRESULT TwoPassDetailMapMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_40 | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * Nothing to set up front: render applies the state of each pass itself.
 */
GENRESULT TwoPassDetailMapMaterial::apply(MaterialContext* context)
{
	return GR_OK;
}

/*
 * Undoes what the passes leave behind on the stages: the detail stage, the
 * texture transforms and the texcoord set of stage 1. (The shipped DLL has one
 * copy of this per class, each with its own copy of the stage-disable list.)
 */
GENRESULT TwoPassDetailMapMaterial::unapply(MaterialContext* context)
{
	reset_detail_stage();
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 IllumDetailMapMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		fill_material_options(table.options);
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

const char* IllumDetailMapMaterial::get_type_name(void)
{
	return CLSID_IllumDetailMapMaterial;
}

/*
 * Pass 0 is the lit diffuse texture, with the Dm0 detail texture in stage 1
 * when use_detail_stage is set. Pass 1 leaves the diffuse texture bound and
 * draws it unlit, alpha blended, with the Dm1 detail texture in stage 1.
 *
 * The detail stage of pass 0 always reads texcoord set 0; pass 1 keeps the
 * set chosen by the Dm1 wrap mode.
 */
bool IllumDetailMapMaterial::apply_pass(U32 pass)
{
	switch (pass)
	{
	case 0:
	{
		render_pipeline->set_material(&d3d_material);

		set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
		set_texture_stage_states(0, g_stageModulate);

		U32 next_stage = 1;
		if (use_detail_stage)
		{
			set_stage_texture(1, textures[TEXTURE_DETAIL0]);
			set_texture_stage_states(1, g_stageDetail);
			render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
			set_stage_tile_rate(1, tile_rate0);
			next_stage = 2;
		}

		set_texture_stage_states(next_stage, g_stageDisable);
		set_render_states(g_renderOpaque);
		break;
	}

	case 1:
		set_texture_stage_states(0, g_stageSelectTexture);
		set_texture_stage_states(1, g_stageDetail);
		set_texture_stage_states(2, g_stageDisable);
		set_render_states(g_renderUnlitAlphaBlend);

		set_stage_texture(1, textures[TEXTURE_DETAIL1]);
		set_stage_tile_rate(1, tile_rate1);
		break;
	}

	return true;
}

/*
 * Works out how much of the material the hardware can do. Both passes verify:
 * two passes. Only pass 0 verifies: that pass alone, detail stage included.
 * Otherwise, or when the detail maps are turned off, the Dm0 texture is
 * disconnected and the material is the plain diffuse texture; only then is
 * the verify result reported, the other two outcomes return GR_OK.
 */
GENRESULT IllumDetailMapMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	GENRESULT result = GR_OK;

	num_passes = 2;
	update_use_detail_maps();

	verify_textures();

	bool pass0_ok = false;
	bool pass1_ok = false;

	use_detail_stage = true;
	if (use_detail_maps)
	{
		apply_pass(0);
		pass0_ok = render_pipeline->verify_state() >= GR_OK;

		apply_pass(1);
		pass1_ok = render_pipeline->verify_state() >= GR_OK;
	}
	use_detail_stage = pass0_ok && pass1_ok;

	if (!pass0_ok || !pass1_ok || !use_detail_maps)
	{
		num_passes = 1;
		use_detail_stage = pass0_ok;

		if (!pass0_ok || !use_detail_maps)
		{
			disconnect_texture(textures[TEXTURE_DETAIL0]);

			use_detail_stage = false;
			use_detail_maps = false;

			apply_pass(0);
			result = render_pipeline->verify_state();
		}
	}

	unapply(nullptr);
	return result;
}

/*
 * The second pass goes over the first at the same depth (ZFUNC LESSEQUAL, no
 * depth write); its alpha test skips the pixels the blend would leave as they
 * are. The draw results are not looked at: render always reports success.
 */
GENRESULT IllumDetailMapMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (num_passes == 1)
	{
		ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, FALSE);

		apply_pass(0);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}
	else
	{
		ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, FALSE);

		apply_pass(0);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);

		render_pipeline->set_render_state(D3DRS_ALPHATESTENABLE, TRUE);
		ScopedRenderState alpha_ref(render_pipeline, D3DRS_ALPHAREF, 1);
		ScopedRenderState alpha_func(render_pipeline, D3DRS_ALPHAFUNC, D3DCMP_GREATER);
		ScopedRenderState z_func(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		ScopedRenderState z_write(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);

		apply_pass(1);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	unapply(nullptr);
	return GR_OK;
}

DECLARE_MATERIAL( IllumDetailMapMaterial, IS_AGGREGATE );
