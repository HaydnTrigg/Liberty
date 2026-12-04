#include <DACOM.h>

#include <FLMaterials/IFLAppearance.h>
#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "HUDIconMaterial.h"

/*
 * HUDIconMaterial.cpp
 *
 * flmaterials.dll - the DACOM "HUDIconMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* HUDIconMaterial::get_type_name(void)
{
	return CLSID_HUDIconMaterial;
}

GENRESULT HUDIconMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08 | IMF_APPLY_PER_PRIMITIVE;
	return GR_OK;
}

// The colour stays in the material for the instances drawn after this one.
GENRESULT HUDIconMaterial::apply(MaterialContext* context)
{
	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);

	IEngine* engine = GetAppearanceEngine();
	if (context != nullptr && engine != nullptr)
	{
		const AppearanceColor* color = reinterpret_cast<const AppearanceColor*>(engine->get_user_data(context->inst_index));
		if (color != nullptr)
		{
			d3d_material.Ambient.r = color->r;
			d3d_material.Ambient.g = color->g;
			d3d_material.Ambient.b = color->b;
			d3d_material.Ambient.a = color->a;
			d3d_material.Diffuse.a = color->opacity;
		}
	}

	render_pipeline->set_material(&d3d_material);
	set_render_states(d3d_material.Diffuse.a < 1.0f || alpha_blend ? g_renderAlphaBlend : g_renderOpaque);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( HUDIconMaterial, IS_AGGREGATE );
