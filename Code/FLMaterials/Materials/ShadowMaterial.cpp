#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "ShadowMaterial.h"

/*
 * ShadowMaterial.cpp
 *
 * flmaterials.dll - the DACOM "ShadowMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* ShadowMaterial::get_type_name(void)
{
	return CLSID_ShadowMaterial;
}

// Never translucent.
GENRESULT ShadowMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_08;
	return GR_OK;
}

// As shipped: reports GR_GENERIC even when the face group's material applied.
GENRESULT ShadowMaterial::apply(MaterialContext* context)
{
	shadow.init(texture_library);

	if (context != nullptr && context->material != nullptr)
	{
		context->material->get_num_passes(&num_passes);
		ApplyGroupMaterial(context);
	}

	return GR_GENERIC;
}

GENRESULT ShadowMaterial::unapply(MaterialContext* context)
{
	if (context == nullptr || context->material == nullptr)
	{
		return GR_GENERIC;
	}

	return UnapplyGroupMaterial(context);
}

/*
 * The shadow texture goes on stage 1 over a single pass material and on stage
 * 0 (as shipped: under the material's own first pass as well) when the
 * material has more passes, followed by a second, unlit pass of this
 * material's own.
 */
GENRESULT ShadowMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	GENRESULT result = GR_GENERIC;

	U32 old_zfunc;
	render_pipeline->get_render_state(D3DRS_ZFUNC, &old_zfunc);

	const U32 stage = (num_passes <= 1) ? 1 : 0;

	render_pipeline->set_texture_stage_texture(stage, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(shadow.texture)));
	if (stage == 1)
	{
		set_texture_stage_states(1, g_stageModulateCurrent);
	}
	render_pipeline->set_texture_stage_state(stage, D3DTSS_ADDRESSU, D3DTADDRESS_CLAMP);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_ADDRESSV, D3DTADDRESS_CLAMP);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXCOORDINDEX, D3DTSS_TCI_CAMERASPACEPOSITION);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_COUNT3 | D3DTTFF_PROJECTED);

	if (context != nullptr && context->material != nullptr)
	{
		result = RenderGroupMaterial(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	if (num_passes > 1)
	{
		render_pipeline->set_render_state(D3DRS_LIGHTING, FALSE);
		render_pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		result = IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXCOORDINDEX, stage);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	render_pipeline->set_render_state(D3DRS_ZFUNC, old_zfunc);
	render_pipeline->set_render_state(D3DRS_LIGHTING, TRUE);

	return result;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( ShadowMaterial, IS_AGGREGATE );
