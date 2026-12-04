#include <string.h>

#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <RendComp/IMesh.h>
#include <RendComp/VMesh/IVMesh.h>
#include <RP9/RenderPipeline.h>
#include <RP9/VertexBufferDesc.h>
#include <RP9/VertexBufferManager.h>
#include <x86math/3dMath.h>

#include "cmn/CachedWire.h"
#include "cmn/RenderStates.h"
#include "cmn/VertexFormat.h"

/*
 * cmn/cached_wire.cpp
 *
 * The wireframe of a model for the HUD's target views. Init collects the
 * lines of the root instance and of each of its children in model space (the
 * root's transform is the identity meanwhile): a part's VMeshWire node if it
 * has one, otherwise the sharp edges of its mesh (edge angle above 0.1). The
 * vertices carry the part's colour. Draw puts the visible parts into one
 * vertex buffer and draws them as a line list.
 */

namespace
{
	// The most indices a wireframe may have.
	const int MAX_WIRE_INDICES = 16000;

	// The edges of a mesh whose angle is not above this are not drawn.
	const float SHARP_EDGE_ANGLE = 0.1f;

	// A map entry of a vertex not taken yet.
	const U16 UNMAPPED = 0xFFFF;

	// A vertex of the wireframe (D3DFVF_XYZ | D3DFVF_DIFFUSE).
	struct WireVertex
	{
		Vector pos;
		DWORD color;
	};

	const U32 WIRE_VERTEX_FORMAT = D3DFVF_XYZ | D3DFVF_DIFFUSE;
}

// The lines of one instance (the root or one of its children).
struct CachedWire::Part
{
	Part() = default;

	~Part()
	{
		delete[] vertices;
		delete[] indices;
	}

	Part(const Part&) = delete;
	Part& operator=(const Part&) = delete;

	// The lines of the instance in a colour.
	void load(INSTANCE_INDEX inst, DWORD part_color)
	{
		IEngine* engine = DALib::Engine;
		color = part_color;
		instance = inst;
		all_edges = false;

		const Transform xform = engine->get_transform(inst);

		COMPTR<IVMeshWire> wire;
		if (engine->query_instance_interface(instance, IID_IVMeshWire, reinterpret_cast<IDAComponent**>(&wire)) >= 0)
		{
			build(wire, xform);
		}
		else
		{
			COMPTR<IMesh> mesh;
			if (engine->query_instance_interface(instance, IID_IMesh, reinterpret_cast<IDAComponent**>(&mesh)) >= 0)
			{
				build(mesh, xform);
			}
		}
	}

	void build(IVMeshWire* wire, const Transform& xform);

	// The sharp edges of a mesh: counted, then collected.
	void build(IMesh* mesh, const Transform& xform)
	{
		num_indices = build_edges(mesh, xform);
		build_edges(mesh, xform);
	}

	int build_edges(IMesh* mesh, const Transform& xform);

	// The part's lines as indices of the whole wireframe's vertices.
	void copy_indices(U16* dst, int base) const
	{
		for (int j = 0; j < num_indices; j++)
		{
			dst[j] = static_cast<U16>(indices[j] + base);
		}
	}

	int num_vertices = 0;
	WireVertex* vertices = nullptr;
	int num_indices = 0;
	U16* indices = nullptr;
	INSTANCE_INDEX instance = INVALID_INSTANCE_INDEX;
	DWORD color = 0xFFFFFFFF;
	bool marked = false;
	bool visible = true;
	bool all_edges = false;			// the mesh's edges whatever their angle
};

// The lines of a VMeshWire node: its indices refer to the vertices of a
// mesh; the vertices used are copied (in model space) and the lines
// renumbered.
void CachedWire::Part::build(IVMeshWire* wire, const Transform& xform)
{
	const VMeshDataHeader* mesh = wire->get_mesh_data();
	const VWireData* data = wire->get_wire_data();
	if (!mesh || !data)
	{
		return;
	}

	num_vertices = data->num_vertices;
	if (!num_vertices)
	{
		return;
	}

	const U32 vertex_size = fvf_sizeof(mesh->vertex_format);
	vertices = new WireVertex[num_vertices];
	num_indices = data->num_indices;
	indices = new U16[num_indices];

	// The mesh's vertices behind its groups and indices.
	const U8* points = reinterpret_cast<const U8*>(mesh + 1) + mesh->num_groups * sizeof(VMeshGroup) + mesh->num_indices * sizeof(U16);

	// The wireframe's vertex of each mesh vertex.
	const U32 map_size = mesh->num_vertices;
	U16* map = new U16[map_size];
	memset(map, 0xFF, map_size * sizeof(U16));

	U16 next = 0;
	const U16* src = data->get_indices();
	for (int i = 0; i < num_indices; i++)
	{
		const U16 index = src[i];
		U16& mapped = map[index];
		if (mapped == UNMAPPED)
		{
			mapped = next++;
			const U32 offset = static_cast<U16>(index + data->start_vertex) * vertex_size;
			const Vector& point = *reinterpret_cast<const Vector*>(points + offset);
			vertices[mapped].pos = xform.rotate_translate(point);
			vertices[mapped].color = color;
		}

		indices[i] = mapped;
	}

	delete[] map;
}

// The number of indices of the mesh's edges whose angle is above
// SHARP_EDGE_ANGLE (all of them: all_edges); with num_indices set, it
// collects them as well.
int CachedWire::Part::build_edges(IMesh* mesh, const Transform& xform)
{
	int result = 0;
	U32 count = 0;
	int next = 0;
	U16* map = nullptr;
	const Vector* points = nullptr;

	if (num_indices && !indices)
	{
		indices = new U16[num_indices];
		mesh->lock_facegroup(0, IM_LM_READ);
		mesh->lock_facegroup_data(IM_E_EDGES);
		U32 stride, size, num_points;
		mesh->get_facegroup_data(IM_E_EDGES, reinterpret_cast<const void**>(&points), &stride, &size, &num_points);
		vertices = new WireVertex[num_points];
		mesh->unlock_facegroup();
		map = new U16[num_points];
		memset(map, 0xFF, num_points * sizeof(U16));
	}

	U32 num_groups = 0;
	mesh->get_num_facegroups(&num_groups);
	for (U32 group = 0; group < num_groups; group++)
	{
		if (mesh->lock_facegroup(group, IM_LM_READ) < 0)
		{
			continue;
		}

		if (mesh->lock_facegroup_data(IM_E_EDGES | IM_E_EDGE_ANGLES) == GR_DATA_NOT_FOUND)
		{
			mesh->unlock_facegroup();
			return 0;
		}

		mesh->lock_facegroup_indices(IM_E_EDGES | IM_E_EDGE_ANGLES);

		const float* angles;
		U32 stride, size, num_angles;
		mesh->get_facegroup_data(IM_E_EDGE_ANGLES, reinterpret_cast<const void**>(&angles), &stride, &size, &num_angles);
		const U16* angle_indices;
		U32 num_angle_indices;
		mesh->get_facegroup_indices(IM_E_EDGE_ANGLES, &angle_indices, &num_angle_indices);
		const U16* edge_indices;
		U32 num_edge_indices;
		mesh->get_facegroup_indices(IM_E_EDGES, &edge_indices, &num_edge_indices);

		// The edges come sharpest first: the first flat one ends the group.
		for (U32 edge = 0; edge < num_edge_indices / 2; edge++)
		{
			if (!all_edges && angles[angle_indices[edge]] <= SHARP_EDGE_ANGLE)
			{
				break;
			}

			if (indices)
			{
				for (int end = 0; end < 2; end++)
				{
					const U16 index = edge_indices[edge * 2 + end];
					U16 v = map[index];
					if (v == UNMAPPED)
					{
						v = static_cast<U16>(count++);
						map[index] = v;
						vertices[v].pos = xform.rotate_translate(points[index]);
						vertices[v].color = color;
					}

					indices[next++] = v;
				}
			}

			result += 2;
		}

		mesh->unlock_facegroup();
	}

	if (vertices)
	{
		num_vertices = count;
	}

	delete[] map;
	return result;
}

CachedWire::CachedWire() : parts(nullptr), num_parts(0), num_indices(0), num_vertices(0), indices(nullptr)
{
}

void CachedWire::Clear()
{
	delete[] parts;
	parts = nullptr;
	num_parts = 0;
	num_indices = 0;
	num_vertices = 0;
	delete[] indices;
	indices = nullptr;
}

void CachedWire::Mark(INSTANCE_INDEX inst, bool children)
{
	for (int i = 0; i < num_parts; i++)
	{
		if (parts[i].instance == inst)
		{
			parts[i].marked = true;
			break;
		}
	}

	if (!children)
	{
		return;
	}

	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(inst, 0, INVALID_INSTANCE_INDEX); child != INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(inst, 0, child))
	{
		for (int i = 0; i < num_parts; i++)
		{
			if (parts[i].instance == child)
			{
				parts[i].marked = true;
				break;
			}
		}
	}
}

void CachedWire::HideMarked()
{
	for (int i = 1; i < num_parts; i++)
	{
		if (parts[i].marked)
		{
			parts[i].visible = false;
		}
	}
}

bool CachedWire::Show(INSTANCE_INDEX inst, bool children, DWORD color)
{
	// The part of an instance shown, recoloured.
	auto show = [this, color](INSTANCE_INDEX instance)
	{
		for (int i = 0; i < num_parts; i++)
		{
			Part& part = parts[i];
			if (part.instance != instance)
			{
				continue;
			}

			part.visible = true;
			if (color != part.color)
			{
				part.color = color;
				for (int j = 0; j < part.num_vertices; j++)
				{
					part.vertices[j].color = color;
				}
			}

			return true;
		}

		return false;
	};

	bool found = show(inst);

	if (children)
	{
		for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(inst, 0, INVALID_INSTANCE_INDEX); child != INVALID_INSTANCE_INDEX;
			child = DALib::Engine->get_instance_child_next(inst, 0, child))
		{
			if (show(child))
			{
				found = true;
			}
		}
	}

	return found;
}

bool CachedWire::Init(INSTANCE_INDEX root, DWORD color)
{
	if (root == INVALID_INSTANCE_INDEX)
	{
		return false;
	}

	Clear();

	// In model space.
	const Transform saved = DALib::Engine->get_transform(root);
	DALib::Engine->set_transform(root, Transform());
	DALib::Engine->update_instance(root, 0, 0);

	num_parts = 1;
	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(root, 0, INVALID_INSTANCE_INDEX); child != INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(root, 0, child))
	{
		num_parts++;
	}

	parts = new Part[num_parts];
	num_vertices = 0;
	num_indices = 0;

	Part* part = parts;
	part->load(root, color);
	num_indices += part->num_indices;
	num_vertices += part->num_vertices;
	part++;

	for (INSTANCE_INDEX child = DALib::Engine->get_instance_child_next(root, 0, INVALID_INSTANCE_INDEX); child != INVALID_INSTANCE_INDEX;
		child = DALib::Engine->get_instance_child_next(root, 0, child))
	{
		part->load(child, color);
		num_indices += part->num_indices;
		num_vertices += part->num_vertices;
		part++;
	}

	DALib::Engine->set_transform(root, saved);
	DALib::Engine->update_instance(root, 0, 0);

	if (num_indices > MAX_WIRE_INDICES)
	{
		GENERAL_TRACE_1("way too many indicies in the wireframe object");
		Clear();
		return false;
	}

	indices = new U16[num_indices];
	return true;
}

void CachedWire::Draw(ICamera* camera, const Transform& xform)
{
	set_render_states(DALib::Pipeline, unlit_opaque_states);
	DALib::Pipeline->set_texture_stage_texture(0, nullptr);
	set_render_states(DALib::Pipeline, vertex_color_states);

	if (!num_vertices)
	{
		return;
	}

	VertexBufferDesc desc = {};
	desc.flags = VBD_F_AOS;
	desc.Ps.size = sizeof(Vector);
	desc.Ps.stride = sizeof(WireVertex);
	desc.Ps.indices = nullptr;
	desc.C0s.size = sizeof(DWORD);
	desc.C0s.stride = sizeof(WireVertex);
	desc.C0s.indices = nullptr;
	desc.vertex_format = WIRE_VERTEX_FORMAT;

	int base = 0;
	U32 count = 0;
	VertexBufferAcquire vb;
	DALib::VertexBuffer->acquire_vertex_buffer(static_cast<D3DFORMAT>(WIRE_VERTEX_FORMAT), num_vertices, &vb);
	const U32 vertex_size = fvf_sizeof(vb.vertex_format);

	for (int i = 0; i < num_parts; i++)
	{
		Part& part = parts[i];
		if (!part.visible)
		{
			continue;
		}

		part.copy_indices(indices + count, base);
		count += part.num_indices;

		const int n = part.num_vertices;
		WireVertex* v = part.vertices;
		desc.Ps.data = v;
		desc.Ps.count = n;
		desc.C0s.data = &v->color;
		desc.C0s.count = n;
		desc.num_vertices = n;
		DALib::VertexBuffer->copy_vertex_data(static_cast<char*>(vb.lockptr) + base * vertex_size, vb.vertex_format, &desc, 0, n);
		base += n;
	}

	DALib::VertexBuffer->release_vertex_buffer(&vb);
	set_texture_stage_states(DALib::Pipeline, 0, disabled_stage_states);

	U32 viewspace_lights = 1;
	DALib::Pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace_lights);
	if (viewspace_lights)
	{
		const Transform modelview = camera->get_inverse_transform() * xform;
		DALib::Pipeline->set_modelview(modelview);
	}
	else
	{
		DALib::Pipeline->set_world(xform);
		DALib::Pipeline->set_view(camera->get_inverse_transform());
	}

	DALib::Pipeline->draw_indexed_primitive_vb(D3DPT_LINELIST, vb.vertex_buffer, vb.lock_offset, base, indices, count, 0);
	set_render_states(DALib::Pipeline, no_vertex_color_states);
}
