#include <DACOM.h>
#include "Material.h"
#include "NullMaterial.h"

/*
 * NullMaterial.cpp
 *
 * shading.dll - the DACOM "NullMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* NullMaterial::get_type_name(void)
{
	return CLSID_NullMaterial;
}

GENRESULT NullMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_08;
	return GR_OK;
}

GENRESULT NullMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	return GR_OK;
}

GENRESULT NullMaterial::apply(MaterialContext* context)
{
	return GR_OK;
}

GENRESULT NullMaterial::unapply(MaterialContext* context)
{
	return GR_OK;
}

GENRESULT NullMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return GR_OK;
}

DECLARE_MATERIAL( NullMaterial, IS_AGGREGATE );
