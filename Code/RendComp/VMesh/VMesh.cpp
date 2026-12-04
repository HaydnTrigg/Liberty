#include "RendComp.h"

#include "VMPartArch.h"
#include "VMeshBufferGroup.h"
#include "VMeshLibrary.h"
#include "VMeshWire.h"

/*
 * VMesh.cpp
 *
 * rendcomp.dll - the "VMesh" render component: it renders the model parts
 * ("VMeshPart") that draw a slice of a mesh of the VMesh library.
 *
 * Ported from the shipped rendcomp.dll, 0x6C2D710 - 0x6C2DD20 (dalibs
 * Src/RendComp/VMesh/). Register_VMesh also registers the VMeshLibrary and
 * VMeshWire components, as the original registration function does.
 */

#define CLSID_VMesh			"VMesh"

#define VMESHPART_DIRECTORY	"VMeshPart"

// A render archetype of this component is its VMPartArch.
static inline VMPartArch* get_archetype(RENDER_ARCHETYPE render_arch)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE)
	{
		return NULL;
	}
	return reinterpret_cast<VMPartArch*>(render_arch);
}

//--------------------------------------------------------------------------//
// VMesh
//--------------------------------------------------------------------------//

struct DACOM_NO_VTABLE VMesh : public IRenderComponent
{
	BEGIN_DACOM_MAP_INBOUND(VMesh)
		DACOM_INTERFACE_ENTRY2(IID_IRenderComponent, IRenderComponent)
		END_DACOM_MAP()

	DA_HEAP_DEFINE_NEW_OPERATOR(VMesh)

	VMesh(void);

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(RendCompDesc* info);

	// *** IRenderComponent methods ***

	DEFMETHOD_(RENDER_ARCHETYPE, create_archetype)(IFileSystem* filesys) override;
	DEFMETHOD_(RENDER_ARCHETYPE, duplicate_archetype)(RENDER_ARCHETYPE render_arch) override;
	DEFMETHOD_(void, destroy_archetype)(RENDER_ARCHETYPE render_arch) override;
	DEFMETHOD(query_archetype_interface)(RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif) override;

	DEFMETHOD_(BOOL32, create_instance)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) override;
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) override;
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, float dt) override;
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif) override;

	DEFMETHOD_(void, update)(float dt) override;

	DEFMETHOD_(bool, get_archetype_statistics)(RENDER_ARCHETYPE render_arch, float lod_fraction, StatType statistic, DACOM_VARIANT out_value) override;
	DEFMETHOD_(bool, get_archetype_bounding_box)(RENDER_ARCHETYPE render_arch, float lod_fraction, SINGLE out_box[6]) override;
	DEFMETHOD_(bool, get_archetype_centroid)(RENDER_ARCHETYPE render_arch, float lod_fraction, Vector& out_centroid) override;
	DEFMETHOD_(bool, split_archetype)(RENDER_ARCHETYPE render_arch, const Vector& normal, float d, RENDER_ARCHETYPE* r0, RENDER_ARCHETYPE* r1, U32 sa_flags, INSTANCE_INDEX inst_index) override;

	DEFMETHOD_(bool, render_instance)(ICamera* camera, RENDER_ARCHETYPE render_arch, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material) override;

	DEFMETHOD(set_instance_archetype)(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch) override;

protected:

	// The archetype render_instance draws: the one last given to
	// set_instance_archetype, whatever instance it was for.
	VMPartArch* current_archetype;
};

VMesh::VMesh(void) :
	current_archetype(NULL)
{
}

GENRESULT VMesh::init(RendCompDesc* info)
{
	if (info->system_services == NULL || info->engine_services == NULL)
	{
		return GR_INVALID_PARMS;	// must have a system container
	}

	return GR_OK;
}

RENDER_ARCHETYPE VMesh::create_archetype(IFileSystem* filesys)
{
	if (!filesys->SetCurrentDirectory(VMESHPART_DIRECTORY))
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	RENDER_ARCHETYPE render_arch = INVALID_RENDER_ARCHETYPE;

	VMPartArch* mesh_archetype = new VMPartArch;

	if (FAILED(mesh_archetype->load(filesys)))
	{
		delete mesh_archetype;
	}
	else
	{
		render_arch = reinterpret_cast<RENDER_ARCHETYPE>(mesh_archetype);
	}

	filesys->SetCurrentDirectory("..");

	return render_arch;
}

RENDER_ARCHETYPE VMesh::duplicate_archetype(RENDER_ARCHETYPE render_arch)
{
	VMPartArch* mesh_archetype = get_archetype(render_arch);
	VMPartArch* new_mesh_archetype = NULL;

	if (FAILED(VMPartArch::clone(mesh_archetype, &new_mesh_archetype)))
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	if (new_mesh_archetype == NULL)
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	return reinterpret_cast<RENDER_ARCHETYPE>(new_mesh_archetype);
}

void VMesh::destroy_archetype(RENDER_ARCHETYPE render_arch)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return;
	}

	delete get_archetype(render_arch);
}

GENRESULT VMesh::query_archetype_interface(RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return GR_GENERIC;
	}

	return get_archetype(render_arch)->QueryInterface(iid, reinterpret_cast<void**>(out_iif));
}

/*
 * The instances have no data: the archetype only counts them. An instance
 * that has no bounding sphere yet gets the one of the part.
 */
BOOL32 VMesh::create_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return FALSE;
	}

	VMPartArch* mesh_archetype = get_archetype(render_arch);

	mesh_archetype->instance_count++;
	mesh_archetype->AddRef();

	float radius;
	Vector center;

	g_engine->get_instance_bounding_sphere(inst_index, EN_DONT_RECURSE, &radius, &center);

	if (radius <= 0.0f)
	{
		mesh_archetype->get_bounding_sphere(&center, &radius);
		g_engine->set_instance_bounding_sphere(inst_index, EN_DONT_RECURSE, radius, center);
	}

	return TRUE;
}

/*
 * When the last instance of the archetype goes, the buffers of the group its
 * mesh is in are destroyed (for all meshes of the group); they are built
 * again when one of them is drawn.
 */
void VMesh::destroy_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	unused(inst_index);

	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return;
	}

	VMPartArch* mesh_archetype = get_archetype(render_arch);

	if (--mesh_archetype->instance_count <= 0)
	{
		VMeshData* mesh = mesh_archetype->mesh;

		if (mesh != NULL && mesh->group != NULL)
		{
			VMeshBufferGroup* group = mesh->group;

			group->destroy_vertex_buffer();
			group->destroy_index_buffer();
		}
	}

	mesh_archetype->Release();
}

void VMesh::update_instance(INSTANCE_INDEX inst_index, float dt)
{
	unused(inst_index);
	unused(dt);
}

GENRESULT VMesh::query_instance_interface(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	unused(inst_index);

	return query_archetype_interface(render_arch, iid, out_iif);
}

void VMesh::update(float dt)
{
	unused(dt);
}

bool VMesh::get_archetype_statistics(RENDER_ARCHETYPE render_arch, float lod_fraction, StatType statistic, DACOM_VARIANT out_value)
{
	unused(lod_fraction);

	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return false;
	}

	VMPartArch* mesh_archetype = get_archetype(render_arch);

	if (mesh_archetype->mesh.ptr == NULL)
	{
		return false;
	}

	switch (statistic)
	{
	case ST_NUM_PRIMITIVES:
	case ST_NUM_FACES:
		if (((U32*)out_value) != NULL)
		{
			*((U32*)out_value) = mesh_archetype->get_num_mesh_faces();
			return true;
		}
		break;

	case ST_NUM_VERTICES:
		if (((U32*)out_value) != NULL)
		{
			*((U32*)out_value) = mesh_archetype->get_num_mesh_vertices();
			return true;
		}
		break;

	default:
		break;
	}

	return false;
}

bool VMesh::get_archetype_bounding_box(RENDER_ARCHETYPE render_arch, float lod_fraction, SINGLE out_box[6])
{
	unused(lod_fraction);

	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return false;
	}

	get_archetype(render_arch)->get_bounding_box(out_box);

	return true;
}

bool VMesh::get_archetype_centroid(RENDER_ARCHETYPE render_arch, float lod_fraction, Vector& out_centroid)
{
	unused(lod_fraction);

	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return false;
	}

	get_archetype(render_arch)->get_centroid(&out_centroid);

	return true;
}

bool VMesh::split_archetype(RENDER_ARCHETYPE render_arch, const Vector& normal, float d, RENDER_ARCHETYPE* r0, RENDER_ARCHETYPE* r1, U32 sa_flags, INSTANCE_INDEX inst_index)
{
	unused(render_arch);
	unused(normal);
	unused(d);
	unused(r0);
	unused(r1);
	unused(sa_flags);
	unused(inst_index);

	return false;
}

/*
 * Draws the archetype last given to set_instance_archetype; render_arch is
 * not looked at. The flags of the RenderManager are turned into the
 * IMaterial::render flags the part passes on.
 */
bool VMesh::render_instance(ICamera* camera, RENDER_ARCHETYPE render_arch, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material)
{
	unused(render_arch);

	U32 rf_flags = 0;

	if (!(flags & 0x4000))
	{
		rf_flags = IM_RF_SORTED;
	}
	if (flags & 0x1000)
	{
		rf_flags |= 0x02;
	}
	if (flags & 0x8000)
	{
		rf_flags |= 0x80;
	}

	return current_archetype->render(camera, inst_index, rf_flags, tr, material);
}

GENRESULT VMesh::set_instance_archetype(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	unused(inst_index);

	if (render_arch == INVALID_RENDER_ARCHETYPE || render_arch == 0)
	{
		return GR_GENERIC;
	}

	current_archetype = get_archetype(render_arch);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* g_vmeshFactory = nullptr;

extern "C"
{
	/*
	 * Registers the VMesh render component, then the VMeshLibrary and the
	 * VMeshWire component.
	 */
	void Register_VMesh()
	{
		IComponentFactory* server = new DAComponentFactory<DAComponent<VMesh>, RendCompDesc>(CLSID_VMesh);

		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM != NULL)
		{
			// The manager keeps its own reference; the pointer is only kept
			// to unregister the factory with.
			if (DACOM->RegisterComponent(server, CLSID_VMesh, DACOM_NORMAL_PRIORITY) == GR_OK)
			{
				g_vmeshFactory = server;
			}
		}

		RegisterVMeshLibrary();
		RegisterVMeshWire();

		server->Release();
	}

	/*
	 * Unregisters the three component factories.
	 */
	void Shutdown_VMesh()
	{
		ShutdownVMeshWire();
		ShutdownVMeshLibrary();

		if (g_vmeshFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_vmeshFactory, CLSID_VMesh);
			g_vmeshFactory = nullptr;
		}
	}
}
