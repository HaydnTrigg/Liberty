#include <DACOM.h>
#include <string.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "EngineGlowMaterial.h"

/*
 * EngineGlowMaterial.cpp
 *
 * flmaterials.dll - the DACOM "EngineGlowMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* EngineGlowMaterial::get_type_name(void)
{
	return CLSID_EngineGlowMaterial;
}

GENRESULT EngineGlowMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

// The Direct3D material is replaced by the glow's: black but for an emissive
// (0.75, 0.7, 0.7) and an opacity of 1.
GENRESULT EngineGlowMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	memset(&d3d_material, 0, sizeof(d3d_material));
	d3d_material.Diffuse.a = 1.0f;
	d3d_material.Emissive.r = 0.75f;
	d3d_material.Emissive.g = 0.7f;
	d3d_material.Emissive.b = 0.7f;
	d3d_material.Emissive.a = 1.0f;

	return IMaterialImpl::verify(max_num_passes, max_detail_level);
}

GENRESULT EngineGlowMaterial::apply(MaterialContext* context)
{
	IMaterialImpl::apply(context);

	set_texture_stage_states(0, g_stageDisable);
	set_render_states(g_renderOpaque);

	render_pipeline->set_material(&d3d_material);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( EngineGlowMaterial, IS_AGGREGATE );
