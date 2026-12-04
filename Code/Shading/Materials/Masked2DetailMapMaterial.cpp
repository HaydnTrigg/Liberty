#include <DACOM.h>
#include "Material.h"
#include "Masked2DetailMapMaterial.h"

/*
 * Masked2DetailMapMaterial.cpp
 *
 * shading.dll - the DACOM "Masked2DetailMapMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 Masked2DetailMapMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		fill_material_options(table.options);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* Masked2DetailMapMaterial::get_type_name(void)
{
	return CLSID_Masked2DetailMapMaterial;
}

/*
 * Pass 0 is the lit diffuse texture with the Dm0 detail texture in stage 1.
 * Pass 1 only swaps stage 1 over to the Dm1 detail texture and turns alpha
 * blending on; stage 0 stays as pass 0 left it. Both detail stages read
 * texcoord set 0.
 *
 * Once verify has fallen back to a single pass there is no detail stage at
 * all, whichever pass is asked for.
 */
bool Masked2DetailMapMaterial::apply_pass(U32 pass)
{
	if (num_passes == 1)
	{
		render_pipeline->set_material(&d3d_material);

		set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
		set_texture_stage_states(0, g_stageModulate);
		set_texture_stage_states(1, g_stageDisable);
		set_render_states(g_renderOpaque);
		return true;
	}

	switch (pass)
	{
	case 0:
		render_pipeline->set_material(&d3d_material);

		set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
		set_stage_texture(1, textures[TEXTURE_DETAIL0]);
		set_texture_stage_states(0, g_stageModulate);
		set_texture_stage_states(1, g_stageDetail);
		set_texture_stage_states(2, g_stageDisable);
		set_render_states(g_renderOpaque);

		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
		set_stage_tile_rate(1, tile_rate0);
		break;

	case 1:
		set_texture_stage_states(1, g_stageDetail);
		set_texture_stage_states(2, g_stageDisable);
		set_render_states(g_renderAlphaBlend);

		set_stage_texture(1, textures[TEXTURE_DETAIL1]);
		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
		set_stage_tile_rate(1, tile_rate1);
		break;
	}

	return true;
}

/*
 * The two passes are used when both verify and the detail maps are turned on.
 * Otherwise the Dm0 texture is disconnected (Dm1 is not) and the material is
 * the plain diffuse texture in a single pass.
 *
 * use_detail_stage is maintained as shipped, but nothing in this class reads
 * it.
 */
GENRESULT Masked2DetailMapMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	num_passes = 2;
	update_use_detail_maps();

	verify_textures();

	use_detail_stage = true;

	apply_pass(0);
	const bool pass0_ok = render_pipeline->verify_state() >= GR_OK;

	apply_pass(1);
	GENRESULT result = render_pipeline->verify_state();
	const bool pass1_ok = result >= GR_OK;

	use_detail_stage = pass0_ok && pass1_ok;

	if (!pass0_ok || !pass1_ok || !use_detail_maps)
	{
		disconnect_texture(textures[TEXTURE_DETAIL0]);

		use_detail_stage = false;
		use_detail_maps = false;
		num_passes = 1;

		apply_pass(0);
		result = render_pipeline->verify_state();
	}

	unapply(nullptr);
	return result;
}

/*
 * The first pass skips the pixels the second one covers completely (alpha of
 * 254 and up); the second goes over it at the same depth (ZFUNC LESSEQUAL) and
 * skips the pixels its blend would leave as they are. The draw results are not
 * looked at: render always reports success.
 */
GENRESULT Masked2DetailMapMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (num_passes == 1)
	{
		ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, FALSE);

		apply_pass(0);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}
	else
	{
		ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, TRUE);
		ScopedRenderState alpha_ref(render_pipeline, D3DRS_ALPHAREF, 254);
		ScopedRenderState alpha_func(render_pipeline, D3DRS_ALPHAFUNC, D3DCMP_LESS);

		apply_pass(0);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);

		render_pipeline->set_render_state(D3DRS_ALPHAREF, 1);
		render_pipeline->set_render_state(D3DRS_ALPHAFUNC, D3DCMP_GREATER);
		ScopedRenderState z_func(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

		apply_pass(1);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	unapply(nullptr);
	return GR_OK;
}

DECLARE_MATERIAL( Masked2DetailMapMaterial, IS_AGGREGATE );
