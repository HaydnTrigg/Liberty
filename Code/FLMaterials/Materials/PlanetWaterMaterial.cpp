#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL
#include <x86math/Matrix4.h>

#include "PlanetWaterMaterial.h"

/*
 * PlanetWaterMaterial.cpp
 *
 * flmaterials.dll - the DACOM "PlanetWaterMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* PlanetWaterMaterial::get_type_name(void)
{
	return CLSID_PlanetWaterMaterial;
}

// Never translucent.
GENRESULT PlanetWaterMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_08;
	return GR_OK;
}

// The animation is started again.
GENRESULT PlanetWaterMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	COMPTR<IMatAnimLibrary> animation_library;
	if (render_pipeline->QueryInterface(IID_IMatAnimLibrary, animation_library) >= GR_OK)
	{
		CRCString crc_name = { name, DACOM_CRC::GetCRC32(name) };
		animation_library->create_instance(MAT_ANIM_ALL_LIBRARIES, &crc_name, animation);
	}

	return IMaterialImpl::verify(max_num_passes, max_detail_level);
}

GENRESULT PlanetWaterMaterial::apply(MaterialContext* context)
{
	IMaterialImpl::apply(context);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);
	set_render_states(alpha_blend ? g_renderAlphaBlend : g_renderOpaque);

	float transform[16];
	if (animation != nullptr && animation->get_transform(transform))
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_COUNT2);
		render_pipeline->set_texture_stage_transform(0, *reinterpret_cast<const Matrix4*>(transform));
	}

	return GR_OK;
}

GENRESULT PlanetWaterMaterial::unapply(MaterialContext* context)
{
	if (animation != nullptr)
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	}

	return IMaterialImpl::unapply(context);
}

GENRESULT PlanetWaterMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	ScopedRenderState zwriteenable(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);
	ScopedRenderState zfunc(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

	return IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( PlanetWaterMaterial, IS_AGGREGATE );
