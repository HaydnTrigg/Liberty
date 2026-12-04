#include <DACOM.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL

#include "VisibleCounterMaterial.h"

/*
 * VisibleCounterMaterial.cpp
 *
 * flmaterials.dll - the DACOM "VisibleCounterMaterial" component.
 */

// What every VisibleCounterMaterial was asked to draw since the last reset.
static U32 g_visibleCalls;
static U32 g_visibleIndices;
static U32 g_visibleVertices;

void ResetVisibleCounts(void)
{
	g_visibleCalls = 0;
	g_visibleIndices = 0;
	g_visibleVertices = 0;
}

void GetVisibleCounts(U32* counts)
{
	counts[0] = g_visibleCalls;
	counts[1] = g_visibleIndices;
	counts[2] = g_visibleVertices;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* VisibleCounterMaterial::get_type_name(void)
{
	return CLSID_VisibleCounterMaterial;
}

GENRESULT VisibleCounterMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

GENRESULT VisibleCounterMaterial::apply(MaterialContext* context)
{
	return GR_OK;
}

GENRESULT VisibleCounterMaterial::unapply(MaterialContext* context)
{
	return GR_OK;
}

GENRESULT VisibleCounterMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	g_visibleCalls++;
	g_visibleIndices += num_indices;
	g_visibleVertices += num_vertices;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( VisibleCounterMaterial, IS_AGGREGATE );
