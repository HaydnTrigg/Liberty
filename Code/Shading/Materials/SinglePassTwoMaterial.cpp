#include <DACOM.h>
#include "Material.h"
#include "SinglePassTwoMaterial.h"

/*
 * SinglePassTwoMaterial.cpp
 *
 * shading.dll - the DACOM "SinglePassTwoMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* SinglePassTwoMaterial::get_type_name(void)
{
	return CLSID_SinglePassTwoMaterial;
}

GENRESULT SinglePassTwoMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_TWO_SIDED;
	return GR_OK;
}

GENRESULT SinglePassTwoMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	const GENRESULT result = draw_alpha_tested(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	if (result < GR_OK || context->vertices == nullptr)
	{
		return result;
	}

	return draw_back_faces(context, type, start_vertex, num_vertices, start_index, num_indices);
}

DECLARE_MATERIAL( SinglePassTwoMaterial, IS_AGGREGATE);

#define CLSID_DcDtTwoMaterial "DcDtTwo"
DECLARE_MATERIAL_WITH_IMPL( DcDtTwoMaterial, SinglePassTwoMaterial, IS_AGGREGATE);

#define CLSID_DcDtEcTwoMaterial "DcDtEcTwo"
DECLARE_MATERIAL_WITH_IMPL( DcDtEcTwoMaterial, SinglePassTwoMaterial, IS_AGGREGATE);

#define CLSID_DcDtOcOtTwoMaterial "DcDtOcOtTwo"
DECLARE_MATERIAL_WITH_IMPL( DcDtOcOtTwoMaterial, SinglePassTwoMaterial, IS_AGGREGATE);

#define CLSID_DcDtEcOcOtTwoMaterial "DcDtEcOcOtTwo"
DECLARE_MATERIAL_WITH_IMPL( DcDtEcOcOtTwoMaterial, SinglePassTwoMaterial, IS_AGGREGATE);
