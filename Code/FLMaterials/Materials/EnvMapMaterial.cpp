#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "EnvMapMaterial.h"
#include "GlassMaterial.h"

/*
 * EnvMapMaterial.cpp
 *
 * flmaterials.dll - the DACOM "EnvMapMaterial" component.
 */

// The map of the glass.
#define ENVMAP_GLASS_TEXTURE	"envmapglass"

EnvMapMaterial::~EnvMapMaterial()
{
	release_texture();
	texture_crc = 0;
}

void EnvMapMaterial::release_texture(void)
{
	if (texture_library != nullptr && texture_id != 0)
	{
		texture_library->release_texture_id(texture_id);
	}
	texture_id = 0;
}

void EnvMapMaterial::set_envmap(void)
{
	U32 stage = 0;
	U32 colorop = D3DTOP_DISABLE;

	render_pipeline->get_texture_stage_state(0, D3DTSS_COLOROP, &colorop);
	if (colorop != D3DTOP_DISABLE)
	{
		stage = 1;
		render_pipeline->get_texture_stage_state(1, D3DTSS_COLOROP, &colorop);
		if (colorop != D3DTOP_DISABLE)
		{
			return;
		}
	}

	set_texture_stage_states(stage, g_stageDetail);
	set_texture_stage_states(stage + 1, g_stageDisable);
	render_pipeline->set_texture_stage_texture(stage, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(rp_texture_id)));
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXCOORDINDEX, D3DTSS_TCI_CAMERASPACEREFLECTIONVECTOR);
	render_pipeline->set_render_state(D3DRS_LOCALVIEWER, TRUE);
	render_pipeline->set_render_state(D3DRS_NORMALIZENORMALS, TRUE);
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* EnvMapMaterial::get_type_name(void)
{
	return CLSID_EnvMapMaterial;
}

GENRESULT EnvMapMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * The map's texture is looked up again only when its name changes. A
 * batched face group material is never taken for glass.
 */
GENRESULT EnvMapMaterial::apply(MaterialContext* context)
{
	const char* map_name = nullptr;

	is_glass = false;

	if (context != nullptr && context->material != nullptr)
	{
		if (!IsBatchedMaterial(context->material))
		{
			static const U32 glass_crc = DACOM_CRC::GetCRC32(CLSID_GlassMaterial);
			is_glass = (glass_crc == DACOM_CRC::GetCRC32(context->material->get_type_name()));
		}

		ApplyGroupMaterial(context);

		if (is_glass)
		{
			map_name = ENVMAP_GLASS_TEXTURE;
		}
		else
		{
			// The value is a pointer to the name.
			uintptr_t value = 0;
			if (GetRootInstanceValue(context->inst_index, &value))
			{
				map_name = reinterpret_cast<const char*>(value);
			}
		}
	}

	rp_texture_id = 0;

	if (map_name == nullptr)
	{
		release_texture();
		texture_crc = 0;
	}
	else
	{
		const U32 crc = DACOM_CRC::GetCRC32(map_name);
		if (texture_crc != crc)
		{
			release_texture();
			texture_crc = crc;

			if (crc != 0)
			{
				CRCString crc_name = { map_name, crc };
				texture_library->get_texture_id2(&crc_name, &texture_id);
			}
		}
	}

	if (texture_id != 0)
	{
		ITL_TEXTUREFRAME_IRP frame;
		if (texture_library->get_texture_frame(texture_id, 0, &frame) >= GR_OK)
		{
			rp_texture_id = frame.rp_texture_id;
		}
	}

	// The glass gets its map in render, on the second pass.
	if (!is_glass && rp_texture_id != 0)
	{
		set_envmap();
	}

	return GR_OK;
}

GENRESULT EnvMapMaterial::unapply(MaterialContext* context)
{
	if (texture_id != 0)
	{
		render_pipeline->set_render_state(D3DRS_NORMALIZENORMALS, FALSE);
		render_pipeline->set_render_state(D3DRS_LOCALVIEWER, FALSE);
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
		render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 1);
	}

	if (context != nullptr && context->material != nullptr)
	{
		UnapplyGroupMaterial(context);
	}

	return GR_OK;
}

/*
 * As shipped: the context is not checked. A face group that is not glass is
 * drawn by its material (a batched one directly, not queued in the batcher).
 * Glass is drawn as GlassMaterial draws itself: the back faces first, then
 * the front faces blended, with the map. (Handled in port: the shipped glass
 * path returns an uninitialised variable, in effect num_vertices; GR_OK
 * here.)
 */
GENRESULT EnvMapMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (context->material == nullptr)
	{
		return GR_GENERIC;
	}

	if (!is_glass)
	{
		return RenderGroupMaterial(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}

	render_pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CCW);
	const GENRESULT result = IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	render_pipeline->set_render_state(D3DRS_CULLMODE, D3DCULL_CW);

	if (result < GR_OK)
	{
		return GR_OK;
	}

	if (rp_texture_id != 0)
	{
		set_envmap();
	}

	set_render_states(g_renderAlphaBlend);
	IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( EnvMapMaterial, IS_AGGREGATE );
