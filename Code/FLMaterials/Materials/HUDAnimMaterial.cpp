#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL
#include <x86math/Matrix4.h>

#include "HUDAnimMaterial.h"

/*
 * HUDAnimMaterial.cpp
 *
 * flmaterials.dll - the DACOM "HUDAnimMaterial" component.
 */

void HUDAnimMaterial::refresh_animation(void)
{
	DWORD enabled;
	if (material_library != nullptr && material_library->get_global_option(GLOBAL_OPTION_HUD_ANIMATION, &enabled) >= GR_OK)
	{
		animate = enabled >= 1;
	}

	COMPTR<IMatAnimLibrary> animation_library;
	if (render_pipeline->QueryInterface(IID_IMatAnimLibrary, animation_library) < GR_OK)
	{
		return;
	}

	if (!animate)
	{
		animation.free();
	}
	else if (animation == nullptr)
	{
		CRCString crc_name = { name, DACOM_CRC::GetCRC32(name) };
		animation_library->create_instance(MAT_ANIM_ALL_LIBRARIES, &crc_name, animation);
	}
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

// As shipped: the material library is released without a check that it was
// found.
GENRESULT HUDAnimMaterial::initialize(IDAComponent* system_container)
{
	const GENRESULT result = IMaterialImpl::initialize(system_container);
	if (result >= GR_OK && system_container->QueryInterface(IID_IMaterialLibrary, (void**)&material_library) >= GR_OK)
	{
		material_library->Release();
	}

	return result;
}

GENRESULT HUDAnimMaterial::update(float dt)
{
	IMaterialImpl::update(dt);
	refresh_animation();
	return GR_OK;
}

const char* HUDAnimMaterial::get_type_name(void)
{
	return CLSID_HUDAnimMaterial;
}

GENRESULT HUDAnimMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

GENRESULT HUDAnimMaterial::apply(MaterialContext* context)
{
	if (!animate)
	{
		return GR_OK;
	}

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

GENRESULT HUDAnimMaterial::unapply(MaterialContext* context)
{
	if (!animate)
	{
		return GR_OK;
	}

	if (animation != nullptr)
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	}

	return IMaterialImpl::unapply(context);
}

GENRESULT HUDAnimMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (!animate || (im_rf_flags & IM_RF_PREBOUND) == 0)
	{
		return GR_OK;
	}

	return IMaterialImpl::render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( HUDAnimMaterial, IS_AGGREGATE );
