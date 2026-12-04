#include <DACOM.h>
#include "Material.h"
#include "DcDtEtMaterial.h"

#include <MaterialLibrary.h>	// IsMaterialGlobalOptionSet

/*
 * DcDtEtMaterial.cpp
 *
 * shading.dll - the DACOM "DcDtEt" component.
 */

enum
{
	OPTION_DIFFUSE_COLOR,
	OPTION_DIFFUSE_TEXTURE_NAME,
	OPTION_DIFFUSE_TEXTURE_WRAP_MODE,
	OPTION_DIFFUSE_TEXTURE_ADDRESS_U,
	OPTION_DIFFUSE_TEXTURE_ADDRESS_V,
	OPTION_EMISSIVE_TEXTURE_NAME,
	OPTION_EMISSIVE_TEXTURE_WRAP_MODE,
	OPTION_EMISSIVE_TEXTURE_ADDRESS_U,
	OPTION_EMISSIVE_TEXTURE_ADDRESS_V,

	NUM_OPTIONS
};

enum
{
	TEXTURE_DIFFUSE,
	TEXTURE_EMISSIVE
};

// Stage 1: add the emissive texture to the lit diffuse result.
static const MaterialState g_stageAddEmissive[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_ADD },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP,	D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_CURRENT },
	{ 0, 0 }
};

DcDtEtMaterial::DcDtEtMaterial() :
	use_emissive_texture(true)
{
}

void DcDtEtMaterial::update_use_emissive_texture(void)
{
	use_emissive_texture = IsMaterialGlobalOptionSet(GLOBAL_OPTION_EMISSIVE_TEXTURE);
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 DcDtEtMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],				MOV_FLOAT3, 0, "Dc", "Diffuse Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Diffuse Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Diffuse Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Diffuse Texture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Diffuse Texture V Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_EMISSIVE_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Et_name", "Emissive Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_EMISSIVE_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Et_flags", "Emissive Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_EMISSIVE_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Et_flags", "Emissive Texture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_EMISSIVE_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Et_flags", "Emissive Texture V Address Mode", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* DcDtEtMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_DIFFUSE_COLOR:				return &d3d_material.Diffuse;
	case OPTION_DIFFUSE_TEXTURE_NAME:		return &textures[TEXTURE_DIFFUSE].name;
	case OPTION_DIFFUSE_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_DIFFUSE].wrap_mode;
	case OPTION_DIFFUSE_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_DIFFUSE].address_u;
	case OPTION_DIFFUSE_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_DIFFUSE].address_v;
	case OPTION_EMISSIVE_TEXTURE_NAME:		return &textures[TEXTURE_EMISSIVE].name;
	case OPTION_EMISSIVE_TEXTURE_WRAP_MODE:	return &textures[TEXTURE_EMISSIVE].wrap_mode;
	case OPTION_EMISSIVE_TEXTURE_ADDRESS_U:	return &textures[TEXTURE_EMISSIVE].address_u;
	case OPTION_EMISSIVE_TEXTURE_ADDRESS_V:	return &textures[TEXTURE_EMISSIVE].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* DcDtEtMaterial::get_type_name(void)
{
	return CLSID_DcDtEtMaterial;
}

GENRESULT DcDtEtMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_40 | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * When the two-stage setup does not verify, or the emissive stage is turned
 * off, the emissive texture is disconnected so apply falls back to the
 * diffuse stage alone.
 */
GENRESULT DcDtEtMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	update_use_emissive_texture();

	verify_textures();

	apply(nullptr);
	GENRESULT result = render_pipeline->verify_state();

	if (result < GR_OK || !use_emissive_texture)
	{
		disconnect_texture(textures[TEXTURE_EMISSIVE]);

		if (use_emissive_texture)
		{
			apply(nullptr);
			result = render_pipeline->verify_state();
		}
	}

	unapply(nullptr);
	return result;
}

GENRESULT DcDtEtMaterial::update(float dt)
{
	IMaterialImpl::update(dt);
	update_use_emissive_texture();
	return GR_OK;
}

GENRESULT DcDtEtMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_render_states(g_renderOpaque);

	set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
	set_texture_stage_states(0, g_stageModulate);

	U32 next_stage = 1;
	if (use_emissive_texture && textures[TEXTURE_EMISSIVE].ref != ITL_INVALID_REF_ID)
	{
		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
		set_stage_texture(1, textures[TEXTURE_EMISSIVE]);
		set_texture_stage_states(1, g_stageAddEmissive);
		next_stage = 2;
	}

	set_texture_stage_states(next_stage, g_stageDisable);
	return GR_OK;
}

DECLARE_MATERIAL( DcDtEtMaterial, IS_AGGREGATE );
