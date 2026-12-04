#include <DACOM.h>

#include <initializer_list>

#include <Core/TempStr.h>
#include <RendComp/IMesh.h>
#include <Shading/Material.h>			// DECLARE_MATERIAL
#include <x86math/3dMath.h>

#include "WireMaterial2.h"

/*
 * WireMaterial2.cpp
 *
 * flmaterials.dll - the DACOM "WireMaterial2" component.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

GENRESULT WireMaterial2::init(AGGDESC* desc)
{
	WireMaterialBase::init(desc);
	color16 = 0xFFFFFFFF;
	return GR_OK;
}

BOOL WireMaterial2::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	const BOOL result = IMaterialImpl::set_material_option(option_index, option, value);

	if (option_index == 0)
	{
		set_color(value);

		const U32 r = color_byte(value->v[0]);
		const U32 g = color_byte(value->v[1]);
		const U32 b = color_byte(value->v[2]);
		color16 = ((((r & ~7u) << 8) | (g & ~7u)) << 5) | (b >> 3);
	}

	return result;
}

// Unlit, blended, untextured.
GENRESULT WireMaterial2::set_states(void)
{
	set_render_states(g_renderUnlitAlphaBlend);
	render_pipeline->set_texture_stage_texture(0, nullptr);
	set_texture_stage_states(0, g_stageDisable);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* WireMaterial2::get_type_name(void)
{
	return CLSID_WireMaterial2;
}

// The textures are not connected.
GENRESULT WireMaterial2::verify(U32 max_num_passes, float max_detail_level)
{
	set_states();

	const GENRESULT result = render_pipeline->verify_state();
	if (result != GR_OK)
	{
		GENERAL_NOTICE(TEMPSTR("failed to verify material %s", name));
	}

	return result;
}

GENRESULT WireMaterial2::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (context->vertices == nullptr || num_vertices == 0 || num_indices == 0)
	{
		return GR_GENERIC;
	}

	IEngine* engine = GetAppearanceEngine();
	if (engine == nullptr)
	{
		return GR_GENERIC;
	}

	COMPTR<IMesh> mesh;
	if (engine->query_instance_interface(context->inst_index, IID_IMesh, (IDAComponent**)&mesh.ptr) < GR_OK)
	{
		return GR_GENERIC;
	}

	WireEdges edges;
	if (!lock_edges(mesh, &edges))
	{
		return GR_OK;
	}

	// Four triangles per edge.
	VertexBufferAcquire acquire;
	if (vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(D3DFVF_XYZ | D3DFVF_DIFFUSE), 6 * edges.num_point_indices, &acquire) >= GR_OK)
	{
		const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
		U8* position = static_cast<U8*>(acquire.lockptr);
		U8* diffuse = position + MaterialFVF_ColorOffset(acquire.vertex_format);
		U32 num_written = 0;

		// A vertex at an end of the edge, moved by shift in x and y.
		auto write = [&](const Vector& point, U32 vertex_color, float shift)
		{
			Vector& vertex = *reinterpret_cast<Vector*>(position);
			vertex = point;
			vertex.x += shift;
			vertex.y += shift;
			*reinterpret_cast<U32*>(diffuse) = vertex_color;
			position += vertex_size;
			diffuse += vertex_size;
		};

		for (U32 i = 0; i < edges.num_point_indices / 2; i++)
		{
			if (edges.angles[edges.angle_indices[i]] <= WIRE_EDGE_MIN_ANGLE)
			{
				break;
			}

			const Vector& p0 = edges.points[edges.point_indices[i * 2]];
			const Vector& p1 = edges.points[edges.point_indices[i * 2 + 1]];

			for (float shift : { -WIRE2_EDGE_WIDTH, WIRE2_EDGE_WIDTH })
			{
				write(p0, color32, 0.0f);
				write(p1, color32, 0.0f);
				write(p1, color16, shift);
				write(p0, color32, 0.0f);
				write(p0, color16, shift);
				write(p1, color16, shift);
			}
			num_written += 12;
		}

		vbuffer_manager->release_vertex_buffer(&acquire);

		if (num_written > 0)
		{
			render_pipeline->draw_primitive_vb(D3DPT_TRIANGLELIST, acquire.vertex_buffer, acquire.lock_offset, num_written, 0);
		}
	}

	unlock_edges(mesh);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( WireMaterial2, IS_AGGREGATE );
