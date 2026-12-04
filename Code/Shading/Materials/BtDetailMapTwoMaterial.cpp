#include <DACOM.h>
#include "Material.h"
#include "BtDetailMapTwoMaterial.h"

/*
 * BtDetailMapTwoMaterial.cpp
 *
 * shading.dll - the DACOM "BtDetailMapTwoMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* BtDetailMapTwoMaterial::get_type_name(void)
{
	return CLSID_BtDetailMapTwoMaterial;
}

GENRESULT BtDetailMapTwoMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_40 | IMF_TWO_SIDED;
	return GR_OK;
}

GENRESULT BtDetailMapTwoMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return draw_two_sided(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

DECLARE_MATERIAL( BtDetailMapTwoMaterial, IS_AGGREGATE );
