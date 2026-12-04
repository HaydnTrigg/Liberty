#include <DACOM.h>

#include <FLMaterials/IFLAppearance.h>
#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "ExclusionZoneMaterial.h"

/*
 * ExclusionZoneMaterial.cpp
 *
 * flmaterials.dll - the DACOM "ExclusionZoneMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* ExclusionZoneMaterial::get_type_name(void)
{
	return CLSID_ExclusionZoneMaterial;
}

GENRESULT ExclusionZoneMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08 | IMF_APPLY_PER_PRIMITIVE;
	return GR_OK;
}

// The Direct3D material is set by render.
GENRESULT ExclusionZoneMaterial::apply(MaterialContext* context)
{
	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);
	set_render_states(g_renderAlphaBlend);

	return GR_OK;
}

// Draws as IMaterialImpl does and reports GR_OK whatever happened.
GENRESULT ExclusionZoneMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	ScopedRenderState ambient(render_pipeline, D3DRS_AMBIENT, 0xFFFFFFFF);

	IEngine* engine = GetAppearanceEngine();
	if (engine != nullptr)
	{
		const AppearanceColor* color = reinterpret_cast<const AppearanceColor*>(engine->get_user_data(context->inst_index));
		if (color != nullptr)
		{
			d3d_material.Diffuse.a = color->opacity;
			d3d_material.Ambient.r = color->r;
			d3d_material.Ambient.g = color->g;
			d3d_material.Ambient.b = color->b;
		}
	}

	render_pipeline->set_material(&d3d_material);

	draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( ExclusionZoneMaterial, IS_AGGREGATE );
