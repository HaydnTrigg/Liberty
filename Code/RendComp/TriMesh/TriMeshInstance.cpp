#include "TriMeshInstance.h"
#include "VertexBufferDescUtil.h"

#include <stddef.h>
#include <string.h>

/*
 * TriMeshInstance.cpp
 *
 * rendcomp.dll - the instances of the TriMesh render component.
 *
 * Ported from the shipped rendcomp.dll, 0x6C292B0 - 0x6C29ADF (dalibs
 * Src/RendComp/TriMesh/TriMeshInstance.cpp; an older version is in the
 * Conquest tree).
 */

// The UV0s of the archetype while one of its instances draws with its own,
// animated ones.
static VertexBufferItemDesc saved_uv0s;

// The vertex buffer the vertices are put in is handed to the materials as it
// was acquired.
static_assert(offsetof(VertexBufferAcquire, vertex_buffer) == offsetof(MaterialContextVB, handle));
static_assert(offsetof(VertexBufferAcquire, lock_offset) == offsetof(MaterialContextVB, base_vertex));

//--------------------------------------------------------------------------//
// TriMeshInstance
//--------------------------------------------------------------------------//

TriMeshInstance::TriMeshInstance()
{
	current_archetype = NULL;
	loaded_archetype = NULL;
	inst_index = INVALID_INSTANCE_INDEX;
	uv0s = NULL;
	uv0_time = 0.0f;
}

TriMeshInstance::~TriMeshInstance()
{
	cleanup();
}

GENRESULT TriMeshInstance::initialize(TriMeshArchetype* _loaded_archetype, INSTANCE_INDEX _inst_index)
{
	current_archetype = _loaded_archetype;
	loaded_archetype = _loaded_archetype;
	inst_index = _inst_index;

	if (_loaded_archetype->uv0_anim.num_lookups > 0)
	{
		uv0s = new VertexBufferItemDesc;
		CopyVertexBufferItemDesc(_loaded_archetype->vertex_buffer_desc.MCs[0], *uv0s, _loaded_archetype->vertex_buffer_desc.num_vertices);
	}

	return GR_OK;
}

GENRESULT TriMeshInstance::cleanup(void)
{
	current_archetype = NULL;
	loaded_archetype = NULL;
	inst_index = INVALID_INSTANCE_INDEX;

	if (uv0s)
	{
		FreeVertexBufferItemDesc(*uv0s);
		delete uv0s;
		uv0s = NULL;
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// ITriMeshAnim
//--------------------------------------------------------------------------//

/*
 * Plays the UV0 animation of the archetype into the UV0s of the instance. An
 * interpolated animation is blended from frame to frame on every update; one
 * that is not only writes the coordinates when the frame changes.
 */
void TriMeshInstance::update(float dt)
{
	if (uv0s == NULL)
	{
		return;
	}

	TexCoord* uv = static_cast<TexCoord*>(uv0s->data);
	const TriMeshUVAnim& anim = current_archetype->uv0_anim;

	if (anim.num_lookups == 0)
	{
		return;
	}

	uv0_time += dt;
	if (uv0_time >= anim.duration)
	{
		uv0_time -= anim.duration;
	}

	// (the frame time is cut down to 32 bits the way the shipped code does it)
	const float frame_time = uv0_time * anim.fps;
	const int frame = static_cast<int>(static_cast<U32>(static_cast<S64>(frame_time)) % (anim.frame_count - 1));
	const float fraction = frame_time - frame;

	if (anim.interpolate)
	{
		const TexCoord* f0 = anim.frames + frame * anim.num_lookups;
		const TexCoord* f1 = f0 + anim.num_lookups;

		for (U32 i = 0; i < anim.num_lookups; i++)
		{
			const U32 id = anim.lookup[i];
			if (id != 0xFFFFFFFF)
			{
				uv[id].u = (f1[i].u - f0[i].u) * fraction + f0[i].u;
				uv[id].v = (f1[i].v - f0[i].v) * fraction + f0[i].v;
			}
		}
	}
	else
	{
		const int last_frame = static_cast<int>(static_cast<S64>((uv0_time - dt) * anim.fps));

		if (frame != last_frame)
		{
			const TexCoord* f = anim.frames + frame * anim.num_lookups;

			for (U32 i = 0; i < anim.num_lookups; i++, f++)
			{
				const U32 id = anim.lookup[i];
				if (id != 0xFFFFFFFF)
				{
					uv[id] = *f;
				}
			}
		}
	}
}

//--------------------------------------------------------------------------//
// Rendering
//--------------------------------------------------------------------------//

bool TriMeshInstance::render(ICamera* camera, U32 rf_flags, const Transform* transform, IMaterial* material)
{
	if (current_archetype == NULL || inst_index == INVALID_INSTANCE_INDEX)
	{
		return false;
	}

	const Transform* world_to_view = &camera->get_inverse_transform();
	const Transform* object_to_world = &g_engine->get_transform(inst_index);

	U32 use_modelview = 1;
	g_renderpipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &use_modelview);

	if (use_modelview)
	{
		if (transform)
		{
			const Transform modified = (*transform) * (*object_to_world);
			g_renderpipeline->set_modelview((*world_to_view) * modified);
		}
		else
		{
			g_renderpipeline->set_modelview((*world_to_view) * (*object_to_world));
		}
	}
	else
	{
		// (the shipped code works out the transformed object-to-world
		// transform here too, but does not use it)
		g_renderpipeline->set_world(*object_to_world);
	}

	U32 flags = rf_flags | IM_RF_PERSISTENT_VERTICES | IM_RF_PERSISTENT_INDICES;

	VertexBufferDesc* vbd = &current_archetype->vertex_buffer_desc;

	if (uv0s)
	{
		saved_uv0s = vbd->MCs[0];
		vbd->MCs[0] = *uv0s;
		flags &= ~IM_RF_PERSISTENT_VERTICES;
	}

	// The vertices of the archetype go into a vertex buffer for the face
	// groups that are on its shared data.
	VertexBufferAcquire vb;

	vb.vertex_buffer = 0;
	vb.lock_offset = 0;

	if (vbd->flags && !(flags & TM_RF_NO_VB))
	{
		if (!current_archetype->get_vertex_buffer(&vb.vertex_buffer))
		{
			if (SUCCEEDED(g_vbuffermanager->acquire_vertex_buffer(static_cast<D3DFORMAT>(vbd->vertex_format), vbd->num_vertices, &vb)))
			{
				g_vbuffermanager->copy_vertex_data(vb.lockptr, vb.vertex_format, vbd, 0, vbd->num_vertices);
				g_vbuffermanager->release_vertex_buffer(&vb);
			}
		}
	}

	// inst_index is the engine instance, material the material of the face
	// group when another one draws it and unknown20 the context the
	// application gave the face group. (index_buffer is not set at all by the
	// shipped code.)
	MaterialContext context;

	memset(&context, 0, sizeof(context));

	context.inst_index = inst_index;
	context.object_to_world = object_to_world;
	context.world_to_view = world_to_view;
	context.vertex_buffer = reinterpret_cast<MaterialContextVB*>(&vb);

	for (TriMeshFaceGroup* fg : current_archetype->facegroups)
	{
		if (fg->current_vertex_desc != fg->shared_vertex_desc)
		{
			context.vertex_buffer = NULL;
		}

		context.vertices = fg->current_vertex_desc;
		context.indices = fg->face_indices;

		IMaterial* mat = fg->material;

		context.unknown20 = reinterpret_cast<uintptr_t>(fg->extended_context);
		context.material = nullptr;

		if (material)
		{
			// the material of the group goes along with the one that replaces it
			context.material = mat;
			mat = material;
		}

		if (fg->num_face_indices > 0 && mat)
		{
			mat->apply(&context);
			mat->render(&context, fg->primitive_type, fg->min_vertex_index, fg->max_vertex_index - fg->min_vertex_index + 1, 0, fg->num_face_indices, flags);
			mat->unapply(&context);

			if (fg->render_order >= TM_RO_TWO_SIDED)
			{
				context.vertex_buffer = NULL;
			}
		}
	}

	if (uv0s)
	{
		vbd->MCs[0] = saved_uv0s;
	}

	return true;
}

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

GENRESULT TriMeshInstance::hook_up(void)
{
	return current_archetype->hook_up();
}

//--------------------------------------------------------------------------//
// IMesh: everything goes to the archetype the instance draws
//--------------------------------------------------------------------------//

GENRESULT TriMeshInstance::initialize(void)
{
	return current_archetype->initialize();
}

GENRESULT TriMeshInstance::verify(void)
{
	return current_archetype->verify();
}

GENRESULT TriMeshInstance::optimize(IM_OPTIMIZE_FLAG_BIT operations_mask)
{
	return current_archetype->optimize(operations_mask);
}

GENRESULT TriMeshInstance::acquire_unique(U32 flags)
{
	return GR_NOT_IMPLEMENTED;
}

GENRESULT TriMeshInstance::release_unique(void)
{
	return GR_NOT_IMPLEMENTED;
}

GENRESULT TriMeshInstance::get_num_facegroups(U32* out_num_facegroups)
{
	return current_archetype->get_num_facegroups(out_num_facegroups);
}

GENRESULT TriMeshInstance::lock_facegroup(U32 facegroup_num, IM_LOCK_MODE lock_mode)
{
	return current_archetype->lock_facegroup(facegroup_num, lock_mode);
}

GENRESULT TriMeshInstance::unlock_facegroup(void)
{
	return current_archetype->unlock_facegroup();
}

GENRESULT TriMeshInstance::add_facegroup(D3DPRIMITIVETYPE primitive_type)
{
	return current_archetype->add_facegroup(primitive_type);
}

GENRESULT TriMeshInstance::remove_facegroup(U32 facegroup_num)
{
	return current_archetype->remove_facegroup(facegroup_num);
}

GENRESULT TriMeshInstance::get_facegroup_primitive_type(D3DPRIMITIVETYPE* out_primitive_type)
{
	return current_archetype->get_facegroup_primitive_type(out_primitive_type);
}

GENRESULT TriMeshInstance::get_facegroup_material(IMaterial** out_material)
{
	return current_archetype->get_facegroup_material(out_material);
}

GENRESULT TriMeshInstance::set_facegroup_material(IMaterial* material)
{
	return current_archetype->set_facegroup_material(material);
}

GENRESULT TriMeshInstance::get_facegroup_material_context(void** out_extended_context)
{
	return current_archetype->get_facegroup_material_context(out_extended_context);
}

GENRESULT TriMeshInstance::set_facegroup_material_context(void* extended_context)
{
	return current_archetype->set_facegroup_material_context(extended_context);
}

GENRESULT TriMeshInstance::lock_facegroup_data(IM_ELEMENT element_mask)
{
	return current_archetype->lock_facegroup_data(element_mask);
}

GENRESULT TriMeshInstance::unlock_facegroup_data(void)
{
	return current_archetype->unlock_facegroup_data();
}

GENRESULT TriMeshInstance::lock_facegroup_indices(IM_ELEMENT element_mask)
{
	return current_archetype->lock_facegroup_indices(element_mask);
}

GENRESULT TriMeshInstance::unlock_facegroup_indices(void)
{
	return current_archetype->unlock_facegroup_indices();
}

GENRESULT TriMeshInstance::get_facegroup_data(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count)
{
	return current_archetype->get_facegroup_data(element_bit, out_data, out_stride, out_size, out_count);
}

GENRESULT TriMeshInstance::set_facegroup_data(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count)
{
	return current_archetype->set_facegroup_data(element_bit, data, stride, size, count);
}

GENRESULT TriMeshInstance::get_facegroup_indices(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count)
{
	return current_archetype->get_facegroup_indices(element_bit, out_indices, out_count);
}

GENRESULT TriMeshInstance::set_facegroup_indices(IM_ELEMENT element_bit, const U16* indices, U32 count)
{
	return current_archetype->set_facegroup_indices(element_bit, indices, count);
}

GENRESULT TriMeshInstance::get_facegroup_indices_count(IM_INDEX_TYPE index_type, U32* out_num_indices)
{
	return current_archetype->get_facegroup_indices_count(index_type, out_num_indices);
}

GENRESULT TriMeshInstance::set_facegroup_indices_count(IM_INDEX_TYPE index_type, U32 num_indices)
{
	return current_archetype->set_facegroup_indices_count(index_type, num_indices);
}

GENRESULT TriMeshInstance::add_elements(IM_ELEMENT element_bits)
{
	return current_archetype->add_elements(element_bits);
}

GENRESULT TriMeshInstance::remove_elements(IM_ELEMENT element_bits)
{
	return current_archetype->remove_elements(element_bits);
}

//--------------------------------------------------------------------------//
// IDAComponent
//--------------------------------------------------------------------------//

GENRESULT TriMeshInstance::QueryInterface(const C8* interface_name, void** instance)
{
	if (strcmp(interface_name, IID_IMesh) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IMatHookUp) == 0)
	{
		*instance = static_cast<IMatHookUp*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IDAComponent) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_ITriMeshAnim) == 0)
	{
		*instance = static_cast<ITriMeshAnim*>(this);
		return GR_OK;
	}

	return GR_GENERIC;
}

U32 TriMeshInstance::AddRef(void)
{
	return 1;	// artificially ref counted.
}

U32 TriMeshInstance::Release(void)
{
	return 1;
}
