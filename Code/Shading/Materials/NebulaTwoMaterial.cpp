#include <DACOM.h>
#include "Material.h"
#include "NebulaTwoMaterial.h"

/*
 * NebulaTwoMaterial.cpp
 *
 * shading.dll - the DACOM "NebulaTwoMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* NebulaTwoMaterial::get_type_name(void)
{
	return CLSID_NebulaTwoMaterial;
}

/*
 * Always translucent and two-sided. As in NebulaMaterial, the shipped code
 * still ORs in IMF_TRANSLUCENT when alpha_blend is set.
 */
GENRESULT NebulaTwoMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_TRANSLUCENT | IMF_TWO_SIDED;
	return GR_OK;
}

GENRESULT NebulaTwoMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return draw_two_sided(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

DECLARE_MATERIAL( NebulaTwoMaterial, IS_AGGREGATE );
