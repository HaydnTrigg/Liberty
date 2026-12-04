#include <DACOM.h>
#include <string.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "BackdropMaterial.h"

/*
 * BackdropMaterial.cpp
 *
 * flmaterials.dll - the DACOM "BackdropMaterial" and "StarsphereMaterial"
 * components.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

GENRESULT BackdropMaterial::init(AGGDESC* desc)
{
	is_backdrop = strcmp(desc->interface_name, CLSID_BackdropMaterial) == 0;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* BackdropMaterial::get_type_name(void)
{
	return is_backdrop ? CLSID_BackdropMaterial : CLSID_StarsphereMaterial;
}

// Never translucent.
GENRESULT BackdropMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_08;
	return GR_OK;
}

// As shipped: reports GR_GENERIC even when the face group's material applied.
GENRESULT BackdropMaterial::apply(MaterialContext* context)
{
	if (context != nullptr && context->material != nullptr)
	{
		ApplyGroupMaterial(context);
	}

	return GR_GENERIC;
}

GENRESULT BackdropMaterial::unapply(MaterialContext* context)
{
	if (context == nullptr || context->material == nullptr)
	{
		return GR_GENERIC;
	}

	return UnapplyGroupMaterial(context);
}

GENRESULT BackdropMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (context == nullptr || context->material == nullptr)
	{
		return GR_GENERIC;
	}

	ScopedRenderState zenable(render_pipeline, D3DRS_ZENABLE, FALSE);
	ScopedRenderState zwriteenable(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);
	ScopedRenderState zfunc(render_pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);

	return RenderGroupMaterial(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( BackdropMaterial, IS_AGGREGATE );
DECLARE_MATERIAL_WITH_IMPL( StarsphereMaterial, BackdropMaterial, IS_AGGREGATE );
