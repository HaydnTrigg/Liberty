#include <DACOM.h>
#include "Material.h"
#include "BtDetailMapMaterial.h"

#include <MaterialLibrary.h>	// IsMaterialGlobalOptionSet

/*
 * BtDetailMapMaterial.cpp
 *
 * shading.dll - the DACOM "BtDetailMapMaterial" component.
 */

enum
{
	OPTION_AMBIENT_COLOR,
	OPTION_DIFFUSE_COLOR,
	OPTION_EMISSIVE_COLOR,
	OPTION_SPECULAR_COLOR,
	OPTION_SPECULAR_POWER,
	OPTION_OPACITY,
	OPTION_TEXTURE_NAME,
	OPTION_TEXTURE_WRAP_MODE,
	OPTION_TEXTURE_ADDRESS_U,
	OPTION_TEXTURE_ADDRESS_V,
	OPTION_DETAIL_TEXTURE_NAME,
	OPTION_DETAIL_TEXTURE_WRAP_MODE,
	OPTION_DETAIL_TEXTURE_ADDRESS_U,

	NUM_OPTIONS,

	// Not in the table (see get_material_options), but get_material_option_ptr
	// still answers for it.
	OPTION_DETAIL_TEXTURE_ADDRESS_V = NUM_OPTIONS
};

enum
{
	TEXTURE_DIFFUSE,
	TEXTURE_DETAIL
};

BtDetailMapMaterial::BtDetailMapMaterial() :
	detail_enabled(true),
	detail_stage(true)
{
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

/*
 * The shipped table has room for 13 options and 13 is the count returned, yet
 * a fourteenth ("Bt_flags", "DetailTexture V Address Mode", MOV_ADDRESS_MODE,
 * MOF_ADDRESS_V) is written past its end, over the head of the Atmosphere
 * material's table (which then rebuilds itself on its next use). That stray
 * write is not reproduced; what it amounts to is kept: the detail texture has
 * no V address mode option, so that mode is never loaded and stays at wrap.
 */
U32 BtDetailMapMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_AMBIENT_COLOR],				MOV_FLOAT3, 0, "Ac", "Ambient Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],				MOV_FLOAT3, 0, "Dc", "Diffuse Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_EMISSIVE_COLOR],				MOV_FLOAT3, 0, "Ec", "Emissive Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_SPECULAR_COLOR],				MOV_FLOAT3, 0, "Sc", "Specular Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_SPECULAR_POWER],				MOV_FLOAT, 0, "Sp", "Specular Power",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_OPACITY],					MOV_FLOAT, 0, "Oc", "Opacity ",		g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_TEXTURE_NAME],				MOV_TEXTURE_NAME, 0, "Dt_name", "Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_WRAP_MODE],			MOV_WRAP_MODE, 0, "Dt_flags", "Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_U],			MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Texture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_V],			MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Texture V Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Bt_name", "DetailTexture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Bt_flags", "DetailTexture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DETAIL_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Bt_flags", "DetailTexture U Address Mode", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* BtDetailMapMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_AMBIENT_COLOR:				return &d3d_material.Ambient;
	case OPTION_DIFFUSE_COLOR:				return &d3d_material.Diffuse;
	case OPTION_EMISSIVE_COLOR:				return &d3d_material.Emissive;
	case OPTION_SPECULAR_COLOR:				return &d3d_material.Specular;
	case OPTION_SPECULAR_POWER:				return &d3d_material.Power;
	case OPTION_OPACITY:					return &d3d_material.Diffuse.a;
	case OPTION_TEXTURE_NAME:				return &textures[TEXTURE_DIFFUSE].name;
	case OPTION_TEXTURE_WRAP_MODE:			return &textures[TEXTURE_DIFFUSE].wrap_mode;
	case OPTION_TEXTURE_ADDRESS_U:			return &textures[TEXTURE_DIFFUSE].address_u;
	case OPTION_TEXTURE_ADDRESS_V:			return &textures[TEXTURE_DIFFUSE].address_v;
	case OPTION_DETAIL_TEXTURE_NAME:		return &textures[TEXTURE_DETAIL].name;
	case OPTION_DETAIL_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DETAIL].wrap_mode;
	case OPTION_DETAIL_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DETAIL].address_u;
	case OPTION_DETAIL_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DETAIL].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* BtDetailMapMaterial::get_type_name(void)
{
	return CLSID_BtDetailMapMaterial;
}

GENRESULT BtDetailMapMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_40 | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * The two-stage setup is tried first. When it does not verify, or global
 * option 0 turns the detail texture off, the detail texture is disconnected
 * and apply falls back to the diffuse stage alone.
 */
GENRESULT BtDetailMapMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	detail_enabled = IsMaterialGlobalOptionSet(GLOBAL_OPTION_DETAIL_TEXTURE);

	verify_textures();

	detail_stage = true;
	apply(nullptr);
	GENRESULT result = render_pipeline->verify_state();
	detail_stage = (result >= GR_OK);

	if (!detail_stage || !detail_enabled)
	{
		disconnect_texture(textures[TEXTURE_DETAIL]);

		// As shipped: the states are applied again before detail_stage is
		// cleared, so when only the global option turned the detail texture
		// off it is the two-stage setup that gets verified a second time.
		apply(nullptr);
		detail_stage = false;
		detail_enabled = false;
		result = render_pipeline->verify_state();
	}

	unapply(nullptr);
	return result;
}

/*
 * The render states are always the opaque ones: alpha_blend only shows in
 * get_flags.
 */
GENRESULT BtDetailMapMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_render_states(g_renderOpaque);

	set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
	set_texture_stage_states(0, g_stageModulate);

	U32 next_stage = 1;
	if (detail_stage)
	{
		set_stage_texture(1, textures[TEXTURE_DETAIL]);
		set_texture_stage_states(1, g_stageDetail);
		next_stage = 2;
	}

	set_texture_stage_states(next_stage, g_stageDisable);
	return GR_OK;
}

GENRESULT BtDetailMapMaterial::unapply(MaterialContext* context)
{
	set_texture_stage_states(1, g_stageDisable);

	set_color_vertex(context, FALSE);
	return GR_OK;
}

DECLARE_MATERIAL( BtDetailMapMaterial, IS_AGGREGATE );
