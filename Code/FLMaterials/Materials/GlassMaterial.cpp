#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "GlassMaterial.h"

/*
 * GlassMaterial.cpp
 *
 * flmaterials.dll - the DACOM "GlassMaterial", "HighGlassMaterial" and
 * "GFGlassMaterial" components.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* GlassMaterial::get_type_name(void)
{
	return CLSID_GlassMaterial;
}

// Never translucent: render blends the second pass itself.
GENRESULT GlassMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_08;
	return GR_OK;
}

// A lower opacity is raised for good.
GENRESULT GlassMaterial::apply(MaterialContext* context)
{
	if (d3d_material.Diffuse.a < GLASS_MIN_OPACITY)
	{
		d3d_material.Diffuse.a = GLASS_MIN_OPACITY;
		d3d_material.Ambient.a = GLASS_MIN_OPACITY;
	}

	IMaterialImpl::apply(context);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);
	set_render_states(g_renderOpaque);

	return GR_OK;
}

GENRESULT GlassMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	render_pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CCW);
	GENRESULT result = IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	render_pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);

	if (result >= GR_OK)
	{
		set_render_states(g_renderAlphaBlend);
		result = IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	return result;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( GlassMaterial, IS_AGGREGATE );
DECLARE_MATERIAL_WITH_IMPL( HighGlassMaterial, GlassMaterial, IS_AGGREGATE );
DECLARE_MATERIAL_WITH_IMPL( GFGlassMaterial, GlassMaterial, IS_AGGREGATE );
