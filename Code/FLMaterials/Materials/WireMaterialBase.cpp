#include <DACOM.h>

#include <RendComp/IMesh.h>

#include "WireMaterialBase.h"

/*
 * WireMaterialBase.cpp
 *
 * flmaterials.dll - what the wire materials share.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

GENRESULT WireMaterialBase::init(AGGDESC* desc)
{
	color[0] = color[1] = color[2] = color[3] = 1.0f;
	color32 = 0xFFFFFFFF;
	return GR_OK;
}

U32 WireMaterialBase::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<1> table;

	if (!table.initialized())
	{
		MaterialOption_Set(&table.options[0], MOV_FLOAT4, 0, "Dc", "Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return 1;
}

void* WireMaterialBase::get_material_option_ptr(U32 option_index)
{
	return (option_index == 0) ? color : nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

GENRESULT WireMaterialBase::get_flags(U32* out_flags)
{
	*out_flags = IMF_APPLY_PER_PRIMITIVE | IMF_UNKNOWN_80;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Helpers
//--------------------------------------------------------------------------//

void WireMaterialBase::set_color(const MATERIAL_OPTION_VALUE* value)
{
	color32 = D3DCOLOR_ARGB(color_byte(value->v[3]), color_byte(value->v[0]), color_byte(value->v[1]), color_byte(value->v[2]));
	facegroup = 0;
}

bool WireMaterialBase::lock_edges(IMesh* mesh, WireEdges* edges)
{
	if (mesh->lock_facegroup(facegroup, IM_LM_READ) != GR_OK)
	{
		facegroup = 0;
		if (mesh->lock_facegroup(0, IM_LM_READ) < GR_OK)
		{
			return false;
		}
	}
	facegroup++;

	if (mesh->lock_facegroup_data(IM_E_EDGES | IM_E_EDGE_ANGLES) == GR_DATA_NOT_FOUND)
	{
		mesh->unlock_facegroup();
		return false;
	}
	mesh->lock_facegroup_indices(IM_E_EDGES | IM_E_EDGE_ANGLES);

	U32 stride, size, count, num_angle_indices;
	mesh->get_facegroup_data(IM_E_EDGE_ANGLES, reinterpret_cast<const void**>(&edges->angles), &stride, &size, &count);
	mesh->get_facegroup_indices(IM_E_EDGE_ANGLES, &edges->angle_indices, &num_angle_indices);
	mesh->get_facegroup_data(IM_E_EDGES, reinterpret_cast<const void**>(&edges->points), &stride, &size, &count);
	mesh->get_facegroup_indices(IM_E_EDGES, &edges->point_indices, &edges->num_point_indices);
	return true;
}

void WireMaterialBase::unlock_edges(IMesh* mesh)
{
	mesh->unlock_facegroup_indices();
	mesh->unlock_facegroup_data();
	mesh->unlock_facegroup();
}
