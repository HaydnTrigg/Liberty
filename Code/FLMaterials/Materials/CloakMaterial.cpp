#include <DACOM.h>
#include <bit>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "CloakMaterial.h"

/*
 * CloakMaterial.cpp
 *
 * flmaterials.dll - the DACOM "CloakMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 CloakMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_STANDARD_OPTIONS> table;

	if (!table.initialized())
	{
		SetStandardOptions(table.options, MOV_FLOAT4);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_STANDARD_OPTIONS;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* CloakMaterial::get_type_name(void)
{
	return CLSID_CloakMaterial;
}

GENRESULT CloakMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_TRANSLUCENT | IMF_UNKNOWN_08 | IMF_APPLY_PER_PRIMITIVE;
	return GR_OK;
}

// The texture is never connected.
GENRESULT CloakMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	return GR_OK;
}

GENRESULT CloakMaterial::apply(MaterialContext* context)
{
	float alpha = 1.0f;

	if (context != nullptr)
	{
		uintptr_t value;
		if (GetRootInstanceValue(context->inst_index, &value))
		{
			alpha = std::bit_cast<float>(static_cast<U32>(value));
		}
	}

	if (context != nullptr && context->material != nullptr)
	{
		// The face group's material sets its Direct3D material; its opacity
		// is taken over.
		ApplyGroupMaterial(context);
		render_pipeline->get_material(&d3d_material);
		alpha *= d3d_material.Diffuse.a;
	}
	else
	{
		// As shipped: the texture is bound with stage 0 disabled.
		set_stage_texture(0, textures[0]);
		set_texture_stage_states(0, g_stageDisable);
		set_texture_stage_states(1, g_stageDisable);
	}

	d3d_material.Diffuse.a = alpha;
	render_pipeline->set_material(&d3d_material);

	alpha_blend = alpha < 1.0f;
	set_render_states(alpha_blend ? g_renderAlphaBlend : g_renderOpaque);

	return GR_OK;
}

GENRESULT CloakMaterial::unapply(MaterialContext* context)
{
	if (context != nullptr && context->material != nullptr)
	{
		UnapplyGroupMaterial(context);
	}

	return GR_OK;
}

// A blended cloak skips the alpha test of the face group's material.
GENRESULT CloakMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (context == nullptr || context->material == nullptr)
	{
		return GR_OK;
	}

	if (alpha_blend)
	{
		im_rf_flags |= IM_RF_NO_ALPHA_TEST;
	}

	return RenderGroupMaterial(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( CloakMaterial, IS_AGGREGATE );
