#include <DACOM.h>
#include "Material.h"
#include "LightMapMaterial.h"

/*
 * LightMapMaterial.cpp
 *
 * shading.dll - the DACOM "LightMapMaterial" component.
 */

enum
{
	OPTION_TEXTURE_NAME,
	OPTION_TEXTURE_WRAP_MODE,
	OPTION_TEXTURE_ADDRESS_U,
	OPTION_TEXTURE_ADDRESS_V,

	NUM_OPTIONS
};

// Render states: unlit, no specular, multiplied into the frame buffer.
static const MaterialState g_renderMultiply[] =
{
	{ D3DRS_LIGHTING,			FALSE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	TRUE },
	{ D3DRS_SRCBLEND,			D3DBLEND_DESTCOLOR },
	{ D3DRS_DESTBLEND,			D3DBLEND_ZERO },
	{ 0, 0 }
};

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 LightMapMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Texture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Texture V Address Mode", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* LightMapMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_TEXTURE_NAME:		return &textures[0].name;
	case OPTION_TEXTURE_WRAP_MODE:	return &textures[0].wrap_mode;
	case OPTION_TEXTURE_ADDRESS_U:	return &textures[0].address_u;
	case OPTION_TEXTURE_ADDRESS_V:	return &textures[0].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* LightMapMaterial::get_type_name(void)
{
	return CLSID_LightMapMaterial;
}

/*
 * Always translucent. The shipped code still ORs in IMF_TRANSLUCENT when
 * alpha_blend is set, as the other materials do, although the constant part
 * already carries it.
 */
GENRESULT LightMapMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_TRANSLUCENT | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * As shipped, per-vertex colour is switched on by the usual set_color_vertex
 * and then unconditionally off again by the material's own state list.
 */
GENRESULT LightMapMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_render_states(g_renderNoColorVertex);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageSelectTexture);
	set_texture_stage_states(1, g_stageDisable);

	set_render_states(g_renderMultiply);
	return GR_OK;
}

/*
 * The depth test is relaxed to LESSEQUAL around the draw, so the light map
 * passes against geometry already in the depth buffer at the same depth. The
 * shipped code drops the draw result: render always succeeds.
 */
GENRESULT LightMapMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	ScopedRenderState z_func(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

	draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	return GR_OK;
}

DECLARE_MATERIAL( LightMapMaterial, IS_AGGREGATE );
