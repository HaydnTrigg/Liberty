#include <DACOM.h>

#include <RendComp/IMesh.h>
#include <RendComp/VMesh/IVMesh.h>		// IVMeshWire
#include <Shading/Material.h>			// DECLARE_MATERIAL
#include <x86math/3dMath.h>

#include "WireMaterial.h"

/*
 * WireMaterial.cpp
 *
 * flmaterials.dll - the DACOM "WireMaterial" component.
 */

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

// The colour is also the ambient colour and the opacity of the material (the
// alpha of the ambient colour is the diffuse one's, as "Dc" sets it).
BOOL WireMaterial::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	const BOOL result = IMaterialImpl::set_material_option(option_index, option, value);

	if (option_index == 0)
	{
		set_color(value);
		d3d_material.Ambient.r = color[0];
		d3d_material.Ambient.g = color[1];
		d3d_material.Ambient.b = color[2];
		d3d_material.Diffuse.a = color[3];
	}

	return result;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* WireMaterial::get_type_name(void)
{
	return CLSID_WireMaterial;
}

GENRESULT WireMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);

	set_render_states(color[3] < 0.99 ? g_renderUnlitAlphaBlend : g_renderUnlitOpaque);

	render_pipeline->set_texture_stage_texture(0, nullptr);
	set_texture_stage_states(0, g_stageDisable);

	return GR_OK;
}

GENRESULT WireMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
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

	COMPTR<IVMeshWire> wire;
	if (engine->query_instance_interface(context->inst_index, IID_IVMeshWire, (IDAComponent**)&wire.ptr) >= GR_OK)
	{
		if (start_vertex == 0)
		{
			ScopedRenderState lighting(render_pipeline, D3DRS_LIGHTING, TRUE);
			ScopedRenderState ambient(render_pipeline, D3DRS_AMBIENT, color32);
			wire->draw();
		}
		return GR_OK;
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

	// One line per edge.
	VertexBufferAcquire acquire;
	if (vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(D3DFVF_XYZ | D3DFVF_DIFFUSE), edges.num_point_indices, &acquire) >= GR_OK)
	{
		const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
		U8* position = static_cast<U8*>(acquire.lockptr);
		U8* diffuse = position + MaterialFVF_ColorOffset(acquire.vertex_format);
		U32 num_written = 0;

		for (U32 i = 0; i < edges.num_point_indices / 2; i++)
		{
			if (edges.angles[edges.angle_indices[i]] <= WIRE_EDGE_MIN_ANGLE)
			{
				break;
			}

			for (U32 end = 0; end < 2; end++)
			{
				*reinterpret_cast<Vector*>(position) = edges.points[edges.point_indices[i * 2 + end]];
				*reinterpret_cast<U32*>(diffuse) = color32;
				position += vertex_size;
				diffuse += vertex_size;
			}
			num_written += 2;
		}

		vbuffer_manager->release_vertex_buffer(&acquire);

		if (num_written > 0)
		{
			render_pipeline->draw_primitive_vb(D3DPT_LINELIST, acquire.vertex_buffer, acquire.lock_offset, num_written, 0);
		}
	}

	unlock_edges(mesh);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( WireMaterial, IS_AGGREGATE );
