#include <DACOM.h>
#include "Material.h"
#include "DetailMap2Dm1Msk2PassMaterial.h"

#include <MaterialLibrary.h>	// IsMaterialGlobalOptionSet

/*
 * DetailMap2Dm1Msk2PassMaterial.cpp
 *
 * shading.dll - the DACOM "DetailMap2Dm1Msk2PassMaterial" component.
 */

DetailMap2Dm1Msk2PassMaterial::DetailMap2Dm1Msk2PassMaterial() :
	num_passes(2),
	detail_enabled(true),
	use_detail_stage(true)
{
}

/*
 * With a single pass (the detail texture was dropped) this is the diffuse
 * texture alone. Otherwise pass 0 is the opaque detail mapped surface and
 * pass 1 turns the detail stage back off and switches to alpha blending for
 * the diffuse texture drawn over it.
 */
bool DetailMap2Dm1Msk2PassMaterial::apply_pass(U32 pass)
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

	if (pass == 0)
	{
		render_pipeline->set_material(&d3d_material);

		set_stage_texture(0, textures[TEXTURE_DIFFUSE]);
		set_texture_stage_states(0, g_stageModulate);

		U32 next_stage = 1;
		if (use_detail_stage)
		{
			set_stage_texture(1, textures[TEXTURE_DETAIL]);
			set_texture_stage_states(1, g_stageDetail);

			// The detail texture tiles over the first texture coordinate set,
			// whatever its own wrap mode says.
			render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 0);
			set_stage_tile_rate(1, tile_rate);

			next_stage = 2;
		}

		set_texture_stage_states(next_stage, g_stageDisable);
		set_render_states(g_renderOpaque);
	}
	else if (pass == 1 && use_detail_stage)
	{
		set_texture_stage_states(1, g_stageDisable);
		set_render_states(g_renderAlphaBlend);
		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	}

	return true;
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 DetailMap2Dm1Msk2PassMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		fill_material_options(table.options, "Dm1_name", "Dm1_flags");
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

const char* DetailMap2Dm1Msk2PassMaterial::get_type_name(void)
{
	return CLSID_DetailMap2Dm1Msk2PassMaterial;
}

GENRESULT DetailMap2Dm1Msk2PassMaterial::get_num_passes(U32* out_num_passes)
{
	*out_num_passes = num_passes;
	return GR_OK;
}

GENRESULT DetailMap2Dm1Msk2PassMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_40 | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * Both passes have to verify. When either does not, or the detail texture is
 * turned off globally, the detail texture is disconnected and the material
 * falls back to a single pass.
 */
GENRESULT DetailMap2Dm1Msk2PassMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	num_passes = 2;
	detail_enabled = IsMaterialGlobalOptionSet(GLOBAL_OPTION_DETAIL_TEXTURE);

	verify_textures();

	use_detail_stage = true;
	apply_pass(0);
	const bool first_pass_ok = render_pipeline->verify_state() >= GR_OK;

	apply_pass(1);
	GENRESULT result = render_pipeline->verify_state();
	use_detail_stage = first_pass_ok && result >= GR_OK;

	if (!use_detail_stage || !detail_enabled)
	{
		disconnect_texture(textures[TEXTURE_DETAIL]);

		use_detail_stage = false;
		detail_enabled = false;
		num_passes = 1;

		apply_pass(0);
		result = render_pipeline->verify_state();
	}

	unapply(nullptr);
	return result;
}

// Nothing to set here: render applies the state of each pass.
GENRESULT DetailMap2Dm1Msk2PassMaterial::apply(MaterialContext* context)
{
	return GR_OK;
}

/*
 * Each pass is applied, drawn and then unapplied here. As shipped the result
 * of the draw calls is dropped: render always returns GR_OK.
 */
GENRESULT DetailMap2Dm1Msk2PassMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (num_passes == 1)
	{
		// No detail texture: the diffuse texture alone, without an alpha test.
		{
			ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, FALSE);

			apply_pass(0);
			draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
		}

		unapply(nullptr);
		return GR_OK;
	}

	{
		// First pass: the detail mapped surface, wherever the diffuse texture
		// alpha is below 254.
		ScopedRenderState alpha_test(render_pipeline, D3DRS_ALPHATESTENABLE, TRUE);
		ScopedRenderState alpha_ref(render_pipeline, D3DRS_ALPHAREF, 254);
		ScopedRenderState alpha_func(render_pipeline, D3DRS_ALPHAFUNC, D3DCMP_LESS);

		apply_pass(0);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);

		// Second pass: the diffuse texture alone, alpha blended wherever its
		// alpha is above 1. LESSEQUAL lets it land on the first pass.
		render_pipeline->set_render_state(D3DRS_ALPHAREF, 1);
		render_pipeline->set_render_state(D3DRS_ALPHAFUNC, D3DCMP_GREATER);
		ScopedRenderState z_func(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);

		apply_pass(1);
		draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	unapply(nullptr);
	return GR_OK;
}

DECLARE_MATERIAL( DetailMap2Dm1Msk2PassMaterial, IS_AGGREGATE );
