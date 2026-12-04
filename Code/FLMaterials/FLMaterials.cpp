#include <DACOM.h>

#include "FLMaterials.h"

#include <Shading/IBatchedMaterial.h>

/*
 * FLMaterials.cpp
 *
 * flmaterials.dll - what the materials share: the forwarding of the override
 * materials to the face group's own material and the extra state lists.
 */

//--------------------------------------------------------------------------//
// State lists
//--------------------------------------------------------------------------//

const MaterialState g_renderUnlitOpaque[] =
{
	{ D3DRS_LIGHTING,			FALSE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	FALSE },
	{ 0, 0 }
};

const MaterialState g_renderUnlitAlphaBlend[] =
{
	{ D3DRS_LIGHTING,			FALSE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	TRUE },
	{ D3DRS_SRCBLEND,			D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND,			D3DBLEND_INVSRCALPHA },
	{ 0, 0 }
};

const MaterialState g_stageModulateCurrent[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_MODULATE },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP,	D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_CURRENT },
	{ 0, 0 }
};

//--------------------------------------------------------------------------//
// The face group's own material
//--------------------------------------------------------------------------//

bool IsBatchedMaterial(IMaterial* material)
{
	COMPTR<IBatchedMaterial> batched;
	return material->QueryInterface(IID_IBatchedMaterial, batched) >= GR_OK;
}

GENRESULT ApplyGroupMaterial(MaterialContext* context)
{
	COMPTR<IBatchedMaterial> batched;
	if (context->material->QueryInterface(IID_IBatchedMaterial, batched) < GR_OK)
	{
		return context->material->apply(context);
	}
	return batched->super_apply(context);
}

GENRESULT UnapplyGroupMaterial(MaterialContext* context)
{
	COMPTR<IBatchedMaterial> batched;
	if (context->material->QueryInterface(IID_IBatchedMaterial, batched) < GR_OK)
	{
		return context->material->unapply(context);
	}
	return batched->super_unapply(context);
}

GENRESULT RenderGroupMaterial(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	COMPTR<IBatchedMaterial> batched;
	if (context->material->QueryInterface(IID_IBatchedMaterial, batched) < GR_OK)
	{
		return context->material->render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	}
	return batched->super_render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}
