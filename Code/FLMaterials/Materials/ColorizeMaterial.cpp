#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "ColorizeMaterial.h"

/*
 * ColorizeMaterial.cpp
 *
 * flmaterials.dll - the DACOM "ColorizeMaterial" component.
 */

enum
{
	OPTION_COLORIZE_OPTIONS = NUM_STANDARD_OPTIONS,

	NUM_OPTIONS
};

// The face group material's opacity option.
#define GROUP_OPTION_OPACITY	STANDARD_OPTION_OPACITY

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 ColorizeMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		SetStandardOptions(options, MOV_FLOAT4);

		MaterialOption_Set(&options[OPTION_COLORIZE_OPTIONS], MOV_U32, 0, "flcopt", "Colorize Options", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* ColorizeMaterial::get_material_option_ptr(U32 option_index)
{
	if (option_index == OPTION_COLORIZE_OPTIONS)
	{
		return &colorize_options;
	}
	return StandardMaterial::get_material_option_ptr(option_index);
}

/*
 * The ambient colour takes the RGB of "Ac" with an alpha of 1, the alpha of
 * an RGBA value goes to the material's opacity.
 */
BOOL ColorizeMaterial::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	switch (option_index)
	{
	case STANDARD_OPTION_AMBIENT_COLOR:
		d3d_material.Ambient.r = value->v[0];
		d3d_material.Ambient.g = value->v[1];
		d3d_material.Ambient.b = value->v[2];
		d3d_material.Ambient.a = 1.0f;
		if (value->type == MOV_FLOAT4)
		{
			alpha = value->v[3];
		}
		return TRUE;

	case OPTION_COLORIZE_OPTIONS:
		colorize_options = value->u;
		return TRUE;
	}

	return StandardMaterial::set_material_option(option_index, option, value);
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* ColorizeMaterial::get_type_name(void)
{
	return CLSID_ColorizeMaterial;
}

GENRESULT ColorizeMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend || alpha < 1.0f ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

// The texture is never connected.
GENRESULT ColorizeMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	return GR_OK;
}

GENRESULT ColorizeMaterial::apply(MaterialContext* context)
{
	float opacity = alpha;

	if ((colorize_options & COLORIZE_OWN_TEXTURE) == 0)
	{
		if (context == nullptr || context->material == nullptr)
		{
			return GR_GENERIC;
		}

		ApplyGroupMaterial(context);

		// The face group material's opacity, when it has one.
		MATERIAL_OPTION option = {};
		if (context->material->get_material_option(GROUP_OPTION_OPACITY, &option) == GR_OK && option.name[0] == 'O' && option.name[1] == 'c')
		{
			MATERIAL_OPTION_VALUE value = {};
			value.type = MOV_FLOAT;
			context->material->get_material_option_value(GROUP_OPTION_OPACITY, &value);
			opacity *= value.f;
			MaterialOptionValue_Clear(&value);
		}
		MaterialOptionValue_Clear(&option.default_value);
		MaterialOptionValue_Clear(&option.min_value);
		MaterialOptionValue_Clear(&option.max_value);
	}
	else
	{
		// As shipped: the texture is bound with stage 0 disabled.
		set_stage_texture(0, textures[0]);
		set_texture_stage_states(0, g_stageDisable);
		set_texture_stage_states(1, g_stageDisable);
	}

	d3d_material.Diffuse.a = opacity;
	render_pipeline->set_material(&d3d_material);

	set_render_states(d3d_material.Diffuse.a < 1.0f ? g_renderAlphaBlend : g_renderOpaque);

	return GR_OK;
}

GENRESULT ColorizeMaterial::unapply(MaterialContext* context)
{
	if (context != nullptr && context->material != nullptr)
	{
		UnapplyGroupMaterial(context);
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( ColorizeMaterial, IS_AGGREGATE );
