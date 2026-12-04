#include "RendComp.h"

#include "VMPartArch.h"
#include "VMeshBufferGroup.h"

/*
 * VMPartArch.cpp
 *
 * rendcomp.dll - the archetype of the VMesh render component.
 *
 * Ported from the shipped rendcomp.dll, 0x6C308C0 - 0x6C31E40 (dalibs
 * Src/RendComp/VMesh/VMPartArch.cpp).
 */

#define VMESHREF_FILE	"VMeshRef"

//--------------------------------------------------------------------------//
// Construction
//--------------------------------------------------------------------------//

/*
 * The shipped constructor leaves vertex_buffer_desc as it comes from the
 * heap; it is cleared here so that a part without a mesh describes no
 * vertices.
 */
VMPartArch::VMPartArch(void) :
	locked_facegroup(-1),
	instance_count(0),
	mesh_ref(NULL)
{
	memset(&vertex_buffer_desc, 0, sizeof(vertex_buffer_desc));

	initialize();
}

VMPartArch::~VMPartArch(void)
{
	cleanup();
}

/*
 * Never fails. A part without a (readable) "VMeshRef" file is not caught
 * here: as in the shipped DLL, hook_up then runs into the missing mesh_ref.
 */
GENRESULT VMPartArch::load(IFileSystem* filesys)
{
	DAFILEDESC desc(VMESHREF_FILE);

	HANDLE file = filesys->OpenChild(&desc);
	if (file != INVALID_HANDLE_VALUE)
	{
		// The block holds whole records only. The shipped DLL reads the full
		// file size into it all the same; the read is cut down to the block
		// here.
		DWORD size = filesys->GetFileSize(file, NULL);
		DWORD data_size = (size / sizeof(VMeshRef)) * sizeof(VMeshRef);
		VMeshRef* data = static_cast<VMeshRef*>(::operator new(data_size));

		DWORD bytes_read;
		if (filesys->ReadFile(file, data, data_size, &bytes_read, NULL))
		{
			mesh_ref = data;
		}
		else
		{
			::operator delete(data);
		}

		filesys->CloseHandle(file);
	}

	hook_up();

	return GR_OK;
}

GENRESULT VMPartArch::clone(const VMPartArch* archetype, VMPartArch** out_archetype)
{
	unused(archetype);
	unused(out_archetype);

	GENERAL_NOTICE("VMPartArch clone: not implemented");
	return GR_NOT_IMPLEMENTED;
}

/*
 * The materials of the groups live in the mesh, which the parts share: the
 * ones of this part's groups are released here.
 */
GENRESULT VMPartArch::cleanup(void)
{
	unlock_facegroup();

	if (mesh.ptr != NULL)
	{
		for (U32 i = 0; i < mesh_ref->num_groups; ++i)
		{
			IMaterial*& material = mesh->materials[mesh_ref->start_group + i];
			if (material != NULL)
			{
				material->Release();
				material = NULL;
			}
		}

		mesh.free();
	}

	::operator delete(mesh_ref);
	mesh_ref = NULL;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Queries of the component
//--------------------------------------------------------------------------//

GENRESULT VMPartArch::get_bounding_box(SINGLE out_box[6]) const
{
	memcpy(out_box, mesh_ref->bounding_box, sizeof(mesh_ref->bounding_box));
	return GR_OK;
}

GENRESULT VMPartArch::get_bounding_sphere(Vector* out_center, SINGLE* out_radius) const
{
	*out_center = mesh_ref->center;
	*out_radius = mesh_ref->radius;
	return GR_OK;
}

GENRESULT VMPartArch::get_centroid(Vector* out_centroid) const
{
	*out_centroid = mesh_ref->center;
	return GR_OK;
}

U32 VMPartArch::get_num_mesh_faces(void) const
{
	U32 num_faces = 0;

	const VMeshGroup* group = mesh->get_groups() + mesh_ref->start_group;
	for (U32 i = 0; i < mesh_ref->num_groups; ++i, ++group)
	{
		num_faces += group->num_indices / 3;
	}

	return num_faces;
}

U32 VMPartArch::get_num_mesh_vertices(void) const
{
	return mesh_ref->num_vertices;
}

//--------------------------------------------------------------------------//
// IDAComponent
//--------------------------------------------------------------------------//

GENRESULT VMPartArch::QueryInterface(const C8* interface_name, void** instance)
{
	// The archetype's own interface goes by the id of IVMeshLibrary (see
	// IVMesh.h).
	if (strcmp(interface_name, IID_IVMeshLibrary) == 0)
	{
		*instance = static_cast<IVMeshPart*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IMesh) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IMatHookUp) == 0)
	{
		*instance = static_cast<IMatHookUp*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IRenderableMesh) == 0)
	{
		*instance = static_cast<IRenderableMesh*>(this);
		return GR_OK;
	}
	else if (strcmp(interface_name, IID_IDAComponent) == 0)
	{
		*instance = static_cast<IMesh*>(this);
		return GR_OK;
	}

	return GR_GENERIC;
}

U32 VMPartArch::AddRef(void)
{
	return 1;	// artificially ref counted.
}

U32 VMPartArch::Release(void)
{
	return 1;
}

//--------------------------------------------------------------------------//
// IVMeshPart
//--------------------------------------------------------------------------//

bool VMPartArch::render(ICamera* camera, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material)
{
	if (mesh.ptr == NULL)
	{
		return false;
	}

	const Transform& world_to_view = camera->get_inverse_transform();
	const Transform& object_to_world = g_engine->get_transform(inst_index);

	if (!(flags & VMP_RF_KEEP_TRANSFORMS))
	{
		U32 viewspace_lights = 1;
		g_renderpipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace_lights);

		if (viewspace_lights)
		{
			if (tr != NULL)
			{
				g_renderpipeline->set_modelview(world_to_view.multiply(tr->multiply(object_to_world)));
			}
			else
			{
				g_renderpipeline->set_modelview(world_to_view.multiply(object_to_world));
			}
		}
		else if (tr != NULL)
		{
			// The shipped DLL multiplies tr and object_to_world here too but
			// does not use the product, and sets no view transform.
			g_renderpipeline->set_world(object_to_world);
		}
		else
		{
			g_renderpipeline->set_world(object_to_world);
			g_renderpipeline->set_view(world_to_view);
		}
	}

	flags |= IM_RF_PREBOUND | IM_RF_PERSISTENT_INDICES | IM_RF_PERSISTENT_VERTICES;

	const VMeshDataHeader* header = mesh->header;
	const VMeshGroup* groups = mesh->get_groups();

	MaterialContextVB vertex_buffer;
	MaterialContextIB index_buffer;

	MaterialContext context;
	context.inst_index = inst_index;		// the instance being drawn
	context.object_to_world = &object_to_world;
	context.world_to_view = &world_to_view;
	context.vertices = &vertex_buffer_desc;
	context.indices = mesh->get_indices() + mesh_ref->start_index;
	context.vertex_buffer = &vertex_buffer;
	context.index_buffer = &index_buffer;
	context.unknown20 = 0;

	const U32 num_groups = mesh_ref->num_groups;
	U32 start_index = 0;

	for (U32 i = 0; i < num_groups; ++i)
	{
		const U32 group_num = mesh_ref->start_group + i;
		const VMeshGroup& group = groups[group_num];

		IMaterial* group_material = mesh->materials[group_num];

		// The material of the group goes along with the one that replaces it.
		context.material = nullptr;
		if (material != NULL)
		{
			context.material = group_material;
			group_material = material;
		}

		if (group_material != NULL)
		{
			if (!get_buffers(&vertex_buffer, &index_buffer))
			{
				return false;
			}

			group_material->apply(&context);
			group_material->render(&context,
				static_cast<D3DPRIMITIVETYPE>(header->primitive_type),
				group.start_vertex,
				static_cast<U16>(group.end_vertex - group.start_vertex + 1),
				start_index,
				group.num_indices,
				flags);
			group_material->unapply(&context);
		}

		start_index += group.num_indices;
	}

	return true;
}

bool VMPartArch::get_buffers(MaterialContextVB* out_vertex_buffer, MaterialContextIB* out_index_buffer)
{
	if (mesh.ptr == NULL || mesh->group == NULL)
	{
		return false;
	}

	VMeshBufferGroup* group = mesh->group;

	if (FAILED(group->select_vertex_buffer()))
	{
		return false;
	}

	*out_vertex_buffer = mesh->vertex_buffer;
	out_vertex_buffer->base_vertex += mesh_ref->start_vertex;

	if (FAILED(group->select_index_buffer(out_vertex_buffer->base_vertex)))
	{
		return false;
	}

	out_index_buffer->handle = mesh->index_buffer.handle;
	out_index_buffer->base_index = mesh->index_buffer.base_index + mesh_ref->start_index;

	return true;
}

const VMeshRef* VMPartArch::get_mesh_ref(void)
{
	return mesh_ref;
}

const VMeshDataHeader* VMPartArch::get_mesh_data(void)
{
	if (mesh.ptr == NULL)
	{
		return NULL;
	}

	return mesh->header;
}

//--------------------------------------------------------------------------//
// IMesh
//--------------------------------------------------------------------------//

GENRESULT VMPartArch::initialize(void)
{
	return GR_OK;
}

GENRESULT VMPartArch::verify(void)
{
	return GR_OK;
}

GENRESULT VMPartArch::optimize(IM_OPTIMIZE_FLAG_BIT operations_mask)
{
	unused(operations_mask);

	return GR_OK;
}

GENRESULT VMPartArch::acquire_unique(U32 flags)
{
	unused(flags);

	return GR_GENERIC;
}

GENRESULT VMPartArch::release_unique(void)
{
	return GR_GENERIC;
}

// The face groups of the part are its groups of the mesh.
GENRESULT VMPartArch::get_num_facegroups(U32* out_num_facegroups)
{
	*out_num_facegroups = mesh_ref->num_groups;
	return GR_OK;
}

GENRESULT VMPartArch::lock_facegroup(U32 facegroup_num, IM_LOCK_MODE lock_mode)
{
	unused(lock_mode);

	if (locked_facegroup >= 0)
	{
		return GR_GENERIC;
	}

	if (facegroup_num >= mesh_ref->num_groups)
	{
		return GR_GENERIC;
	}

	locked_facegroup = facegroup_num;

	return GR_OK;
}

GENRESULT VMPartArch::unlock_facegroup(void)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	unlock_facegroup_data();
	unlock_facegroup_indices();

	locked_facegroup = -1;

	return GR_OK;
}

GENRESULT VMPartArch::add_facegroup(D3DPRIMITIVETYPE primitive_type)
{
	unused(primitive_type);

	GENERAL_NOTICE("VMPartArch add_facegroup: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::remove_facegroup(U32 facegroup_num)
{
	unused(facegroup_num);

	GENERAL_NOTICE("VMPartArch remove_facegroup: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::get_facegroup_primitive_type(D3DPRIMITIVETYPE* out_primitive_type)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	*out_primitive_type = static_cast<D3DPRIMITIVETYPE>(mesh->header->primitive_type);

	return GR_OK;
}

GENRESULT VMPartArch::get_facegroup_material(IMaterial** out_material)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	IMaterial* material = mesh->materials[mesh_ref->start_group + locked_facegroup];

	*out_material = material;
	if (material != NULL)
	{
		material->AddRef();
	}

	return GR_OK;
}

GENRESULT VMPartArch::set_facegroup_material(IMaterial* material)
{
	unused(material);

	GENERAL_NOTICE("VMPartArch set_facegroup_material: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::get_facegroup_material_context(void** out_extended_context)
{
	unused(out_extended_context);

	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	GENERAL_NOTICE("VMPartArch get_facegroup_material_context: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::set_facegroup_material_context(void* extended_context)
{
	unused(extended_context);

	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	GENERAL_NOTICE("VMPartArch set_facegroup_material_context: not implemented");
	return GR_NOT_IMPLEMENTED;
}

// Nothing is locked; the call only tells whether the mesh has the element.
GENRESULT VMPartArch::lock_facegroup_data(IM_ELEMENT element_mask)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	return VMeshHasElement(mesh->header->vertex_format, element_mask) ? GR_OK : GR_DATA_NOT_FOUND;
}

GENRESULT VMPartArch::unlock_facegroup_data(void)
{
	return (locked_facegroup >= 0) ? GR_OK : GR_GENERIC;
}

GENRESULT VMPartArch::lock_facegroup_indices(IM_ELEMENT element_mask)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	return VMeshHasElement(mesh->header->vertex_format, element_mask) ? GR_OK : GR_DATA_NOT_FOUND;
}

GENRESULT VMPartArch::unlock_facegroup_indices(void)
{
	return (locked_facegroup >= 0) ? GR_OK : GR_GENERIC;
}

// The data is that of the whole part, whichever face group is locked.
GENRESULT VMPartArch::get_facegroup_data(IM_ELEMENT element_bit, void const** out_data, U32* out_stride, U32* out_size, U32* out_count)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	VertexBufferItemDesc item;
	if (!mesh->get_element_desc(element_bit, mesh_ref->start_vertex, mesh_ref->num_vertices, &item))
	{
		return GR_GENERIC;
	}

	*out_data = item.data;
	*out_stride = item.stride;
	*out_count = item.count;
	*out_size = item.size;

	return GR_OK;
}

GENRESULT VMPartArch::set_facegroup_data(IM_ELEMENT element_bit, const void* data, U32 stride, U32 size, U32 count)
{
	unused(element_bit);
	unused(data);
	unused(stride);
	unused(size);
	unused(count);

	GENERAL_NOTICE("VMPartArch set_facegroup_data: not implemented");
	return GR_NOT_IMPLEMENTED;
}

/*
 * As in the shipped DLL the indices handed out start three indices per face
 * group into the index list (counting the groups in front, in the whole
 * mesh), not at the first index of the locked group.
 */
GENRESULT VMPartArch::get_facegroup_indices(IM_ELEMENT element_bit, U16 const** out_indices, U32* out_count)
{
	unused(element_bit);

	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	const U32 group_num = mesh_ref->start_group + locked_facegroup;

	*out_count = mesh->get_groups()[group_num].num_indices;
	*out_indices = mesh->get_indices() + group_num * 3;

	return GR_OK;
}

GENRESULT VMPartArch::set_facegroup_indices(IM_ELEMENT element_bit, const U16* indices, U32 count)
{
	unused(element_bit);
	unused(indices);
	unused(count);

	GENERAL_NOTICE("VMPartArch set_facegroup_indices: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::get_facegroup_indices_count(IM_INDEX_TYPE index_type, U32* out_num_indices)
{
	if (locked_facegroup < 0)
	{
		return GR_GENERIC;
	}

	if (index_type != IM_IT_FACES)
	{
		return GR_GENERIC;
	}

	*out_num_indices = mesh->get_groups()[mesh_ref->start_group + locked_facegroup].num_indices;

	return GR_OK;
}

GENRESULT VMPartArch::set_facegroup_indices_count(IM_INDEX_TYPE index_type, U32 num_indices)
{
	unused(index_type);
	unused(num_indices);

	GENERAL_NOTICE("VMPartArch set_facegroup_indices_count: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::add_elements(IM_ELEMENT element_bits)
{
	unused(element_bits);

	GENERAL_NOTICE("VMPartArch add_elements: not implemented");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT VMPartArch::remove_elements(IM_ELEMENT element_bits)
{
	unused(element_bits);

	GENERAL_NOTICE("VMPartArch remove_elements: not implemented");
	return GR_NOT_IMPLEMENTED;
}

//--------------------------------------------------------------------------//
// IMatHookUp
//--------------------------------------------------------------------------//

/*
 * Finds the mesh of the part (once) and then the material of each of the
 * part's groups. A group whose material is not found keeps the material it
 * has; GR_DATA_NOT_FOUND tells that there was one.
 */
GENRESULT VMPartArch::hook_up(void)
{
	if (mesh.ptr == NULL)
	{
		mesh = VMeshData::find(mesh_ref->mesh_crc);
		if (mesh.ptr == NULL)
		{
			return GR_GENERIC;
		}

		mesh->get_vertex_buffer_desc(mesh_ref->start_vertex, mesh_ref->num_vertices, &vertex_buffer_desc);
	}

	if (g_materiallibrary == NULL)
	{
		return GR_GENERIC;
	}

	bool material_missing = false;

	for (U32 i = 0; i < mesh_ref->num_groups; ++i)
	{
		const U32 group_num = mesh_ref->start_group + i;
		const VMeshGroup& group = mesh->get_groups()[group_num];

		IMaterial** material = &mesh->materials[group_num];
		IMaterial* old_material = *material;

		CRCString material_name = { NULL, group.material_crc };

		if (group.material_crc != 0 && SUCCEEDED(g_materiallibrary->find_material(&material_name, material)))
		{
			if (old_material != NULL)
			{
				old_material->Release();
			}
		}
		else
		{
			GENERAL_NOTICE(TEMPSTR(" VMESH: couldnt find material %u", group.material_crc));

			*material = old_material;
			material_missing = true;
		}
	}

	return material_missing ? GR_DATA_NOT_FOUND : GR_OK;
}

//--------------------------------------------------------------------------//
// IRenderableMesh
//--------------------------------------------------------------------------//

GENRESULT VMPartArch::get_num_vertices(U32* out_num_vertices)
{
	*out_num_vertices = mesh_ref->num_vertices;
	return GR_OK;
}

GENRESULT VMPartArch::copy_vertices(void* dst, U32 vertex_format, U32 start_vertex, U32 num_vertices)
{
	COMPTR<IVertexBufferManager> vbuffermanager;
	GENRESULT result = GR_GENERIC;

	if (SUCCEEDED(g_renderpipeline->QueryInterface(IID_IVertexBufferManager, vbuffermanager)))
	{
		result = vbuffermanager->copy_vertex_data(dst, vertex_format, &vertex_buffer_desc, start_vertex, num_vertices);
	}

	return result;
}

GENRESULT VMPartArch::get_num_indices(U32* out_num_indices)
{
	*out_num_indices = mesh_ref->num_indices;
	return GR_OK;
}

/*
 * All indices of the part or nothing. As in the shipped DLL they are taken
 * from three indices per group in front of the part's first group into the
 * index list of the mesh, not from start_index.
 */
GENRESULT VMPartArch::copy_indices(U16** dst, U32 num_indices)
{
	if (num_indices != mesh_ref->num_indices)
	{
		return GR_GENERIC;
	}

	memcpy(*dst, mesh->get_indices() + mesh_ref->start_group * 3, num_indices * sizeof(U16));

	return GR_OK;
}
