#include <DACOM.h>
#include "Material.h"
#include "EcEtMaterial.h"

/*
 * EcEtMaterial.cpp
 *
 * shading.dll - the DACOM "EcEtMaterial" component.
 */

enum
{
	OPTION_EMISSIVE_COLOR,
	OPTION_EMISSIVE_TEXTURE_NAME,
	OPTION_EMISSIVE_TEXTURE_WRAP_MODE,
	OPTION_EMISSIVE_TEXTURE_ADDRESS_U,
	OPTION_EMISSIVE_TEXTURE_ADDRESS_V,

	NUM_OPTIONS
};

// Render states: lit, no specular, additive (ONE / ONE) blending.
static const MaterialState g_renderAdditive[] =
{
	{ D3DRS_LIGHTING,			TRUE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	TRUE },
	{ D3DRS_SRCBLEND,			D3DBLEND_ONE },
	{ D3DRS_DESTBLEND,			D3DBLEND_ONE },
	{ 0, 0 }
};

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 EcEtMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_EMISSIVE_COLOR],				MOV_FLOAT3, MOF_REQUIRED, "Ec", "Emissive Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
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

void* EcEtMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_EMISSIVE_COLOR:				return &d3d_material.Emissive;
	case OPTION_EMISSIVE_TEXTURE_NAME:		return &textures[0].name;
	case OPTION_EMISSIVE_TEXTURE_WRAP_MODE:	return &textures[0].wrap_mode;
	case OPTION_EMISSIVE_TEXTURE_ADDRESS_U:	return &textures[0].address_u;
	case OPTION_EMISSIVE_TEXTURE_ADDRESS_V:	return &textures[0].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* EcEtMaterial::get_type_name(void)
{
	return CLSID_EcEtMaterial;
}

GENRESULT EcEtMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * The render states are always the additive ones, whatever alpha_blend says.
 */
GENRESULT EcEtMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);

	set_render_states(g_renderAdditive);
	return GR_OK;
}

DECLARE_MATERIAL( EcEtMaterial, IS_AGGREGATE );
