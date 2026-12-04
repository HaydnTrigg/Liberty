#include "RendComp.h"

#include <map>

#include <DACOM/IProfileParser_Utility.h>	// opt_get_u32

#include "TriMeshArchetype.h"
#include "TriMeshInstance.h"

/*
 * TriMesh.cpp
 *
 * rendcomp.dll - the DACOM "TriMesh" render component: draws the triangle
 * meshes with shared vertex data that model files keep in a "Mesh" directory.
 *
 * Ported from the shipped rendcomp.dll, 0x6C21000 - 0x6C2240F (dalibs
 * Src/RendComp/TriMesh/TriMesh.cpp; an older version is in the Conquest
 * tree). The instances are kept in a std::map where the shipped component has
 * its handlemap<> (a map with a one-entry lookup cache).
 */

#define CLSID_TriMesh "TriMesh"

// [TriMesh] option of the DACOM profile: whether face groups stored as
// triangle strips are drawn as strips (the default) or as triangle lists.
#define TRISTRIPS_OPTION "Tristrips"

// Flags of IRenderComponent::render_instance the component looks at besides
// RF_DONT_CLIP. IEngine.h has no names for them; these say what they do here.
#define TM_RENDER_DONT_SORT		0x4000	// the materials are not told to sort the instance by depth
#define TM_RENDER_NO_VB			0x8000	// the vertices are not put in a vertex buffer first

//--------------------------------------------------------------------------//
// Render archetype handles
//--------------------------------------------------------------------------//

static inline TriMeshArchetype* get_archetype(RENDER_ARCHETYPE render_arch)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE)
	{
		return NULL;
	}

	return reinterpret_cast<TriMeshArchetype*>(render_arch);
}

static inline RENDER_ARCHETYPE get_render_archetype(TriMeshArchetype* mesh_archetype)
{
	if (mesh_archetype == NULL)
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	return reinterpret_cast<RENDER_ARCHETYPE>(mesh_archetype);
}

//--------------------------------------------------------------------------//
// TriMesh
//--------------------------------------------------------------------------//

struct TriMesh : public IRenderComponent
{
	BEGIN_DACOM_MAP_INBOUND(TriMesh)
	DACOM_INTERFACE_ENTRY2(IID_IRenderComponent, IRenderComponent)
	END_DACOM_MAP()

	DA_HEAP_DEFINE_NEW_OPERATOR(TriMesh)

	TriMesh(void);
	~TriMesh(void);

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

	typedef std::map<INSTANCE_INDEX, TriMeshInstance*> INSTANCE_MAP;

	INSTANCE_MAP	instances;
	U32				tristrips;		// TRISTRIPS_OPTION
};

TriMesh::TriMesh(void)
{
	tristrips = 1;
}

// The instances that are still there are reported, not destroyed.
TriMesh::~TriMesh(void)
{
	for (INSTANCE_MAP::const_iterator inst = instances.begin(); inst != instances.end(); ++inst)
	{
		GENERAL_NOTICE(TEMPSTR("TriMesh: dtor: instance %d dangling\n", inst->first));
	}
}

GENRESULT TriMesh::init(RendCompDesc* info)
{
	if (info->system_services == NULL || info->engine_services == NULL)
	{
		return GR_INVALID_PARMS;	// must have a system container
	}

	ICOManager* DACOM = DACOM_Acquire();
	COMPTR<IProfileParser> parser;

	if (SUCCEEDED(DACOM->QueryInterface(IID_IProfileParser, parser)))
	{
		opt_get_u32(DACOM, parser, CLSID_TriMesh, TRISTRIPS_OPTION, 1, &tristrips);
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Archetypes
//--------------------------------------------------------------------------//

RENDER_ARCHETYPE TriMesh::create_archetype(IFileSystem* filesys)
{
	TriMeshArchetype* mesh_archetype = new TriMeshArchetype();

	if (FAILED(mesh_archetype->initialize()))
	{
		delete mesh_archetype;
		return INVALID_RENDER_ARCHETYPE;
	}

	if (FAILED(mesh_archetype->load(filesys, g_renderpipeline, g_vbuffermanager, g_materiallibrary, tristrips)))
	{
		delete mesh_archetype;
		return INVALID_RENDER_ARCHETYPE;
	}

	return get_render_archetype(mesh_archetype);
}

RENDER_ARCHETYPE TriMesh::duplicate_archetype(RENDER_ARCHETYPE render_arch)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	TriMeshArchetype* new_mesh_archetype = NULL;

	if (FAILED(mesh_archetype->clone(&new_mesh_archetype)))
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	return get_render_archetype(new_mesh_archetype);
}

void TriMesh::destroy_archetype(RENDER_ARCHETYPE render_arch)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return;
	}

	delete mesh_archetype;
}

GENRESULT TriMesh::query_archetype_interface(RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return GR_GENERIC;
	}

	return mesh_archetype->QueryInterface(iid, reinterpret_cast<void**>(out_iif));
}

bool TriMesh::split_archetype(RENDER_ARCHETYPE render_arch, const Vector& normal, float d, RENDER_ARCHETYPE* r0, RENDER_ARCHETYPE* r1, U32 sa_flags, INSTANCE_INDEX inst_index)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return false;
	}

	TriMeshArchetype* o0;
	TriMeshArchetype* o1;

	if (FAILED(mesh_archetype->split(normal, d, sa_flags, &o0, &o1)))
	{
		return false;
	}

	*r0 = get_render_archetype(o0);
	*r1 = get_render_archetype(o1);

	return true;
}

// out_value has to be a pointer to a U32 (DAVT_PU32).
bool TriMesh::get_archetype_statistics(RENDER_ARCHETYPE render_arch, float lod_fraction, StatType statistic, DACOM_VARIANT out_value)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return false;
	}

	U32* out_count = static_cast<U32*>(out_value);

	switch (statistic)
	{
	case ST_NUM_PRIMITIVES:
	case ST_NUM_FACES:
		if (out_count != NULL)
		{
			*out_count = mesh_archetype->get_num_mesh_faces();
			return true;
		}
		break;

	case ST_NUM_VERTICES:
		if (out_count != NULL)
		{
			*out_count = mesh_archetype->get_num_mesh_vertices();
			return true;
		}
		break;

	default:
		break;
	}

	return false;
}

bool TriMesh::get_archetype_bounding_box(RENDER_ARCHETYPE render_arch, float lod_fraction, SINGLE out_box[6])
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return false;
	}

	mesh_archetype->get_bounding_box(out_box);

	return true;
}

bool TriMesh::get_archetype_centroid(RENDER_ARCHETYPE render_arch, float lod_fraction, Vector& out_centroid)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return false;
	}

	mesh_archetype->get_centroid(&out_centroid);

	return true;
}

//--------------------------------------------------------------------------//
// Instances
//--------------------------------------------------------------------------//

BOOL32 TriMesh::create_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return FALSE;
	}

	if (instances.find(inst_index) != instances.end())
	{
		return TRUE;
	}

	TriMeshInstance* mesh_instance;

	if (FAILED(mesh_archetype->create_instance(inst_index, &mesh_instance)))
	{
		return FALSE;
	}

	instances[inst_index] = mesh_instance;

	// (the shipped code hands the engine whatever is in these when the
	// archetype is not valid and has no bounding sphere to give)
	float radius = 0.0f;
	Vector center(0.0f, 0.0f, 0.0f);

	mesh_archetype->get_bounding_sphere(&center, &radius);
	g_engine->set_instance_bounding_sphere(inst_index, EN_DONT_RECURSE, radius, center);

	return TRUE;
}

void TriMesh::destroy_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	INSTANCE_MAP::iterator inst = instances.find(inst_index);

	if (inst != instances.end())
	{
		inst->second->cleanup();
		delete inst->second;
		instances.erase(inst);
	}
}

void TriMesh::update_instance(INSTANCE_INDEX inst_index, float dt)
{
	INSTANCE_MAP::iterator inst = instances.find(inst_index);

	if (inst != instances.end())
	{
		inst->second->update(dt);
	}
}

GENRESULT TriMesh::query_instance_interface(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	INSTANCE_MAP::iterator inst = instances.find(inst_index);

	if (inst == instances.end())
	{
		return GR_GENERIC;
	}

	if (FAILED(inst->second->QueryInterface(iid, reinterpret_cast<void**>(out_iif))))
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

void TriMesh::update(float dt)
{
	for (INSTANCE_MAP::iterator inst = instances.begin(); inst != instances.end(); ++inst)
	{
		if (inst->second)
		{
			inst->second->update(dt);
		}
	}
}

bool TriMesh::render_instance(ICamera* camera, RENDER_ARCHETYPE render_arch, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material)
{
	INSTANCE_MAP::iterator inst = instances.find(inst_index);

	if (inst == instances.end())
	{
		return false;
	}

	U32 rf_flags = 0;

	if (!(flags & TM_RENDER_DONT_SORT))
	{
		rf_flags = IM_RF_SORTED;
	}
	if (flags & RF_DONT_CLIP)
	{
		rf_flags |= TM_RF_DONT_CLIP;
	}
	if (flags & TM_RENDER_NO_VB)
	{
		rf_flags |= TM_RF_NO_VB;
	}

	return inst->second->render(camera, rf_flags, tr, material);
}

// Only an instance that still draws the archetype it was created with is
// given another one.
GENRESULT TriMesh::set_instance_archetype(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	TriMeshArchetype* mesh_archetype = get_archetype(render_arch);
	if (mesh_archetype == NULL)
	{
		return GR_GENERIC;
	}

	INSTANCE_MAP::iterator inst = instances.find(inst_index);

	if (inst == instances.end())
	{
		return GR_GENERIC;
	}

	TriMeshInstance* mesh_instance = inst->second;

	if (mesh_instance->current_archetype != mesh_instance->loaded_archetype)
	{
		return GR_GENERIC;
	}

	mesh_instance->loaded_archetype = mesh_archetype;
	mesh_instance->current_archetype = mesh_archetype;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (RendComp/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_triMeshFactory = nullptr;

extern "C"
{
	/*
	 * Registers the TriMesh component factory with the component manager.
	 */
	void Register_TriMesh()
	{
		IComponentFactory* factory = new DAComponentFactory<DAComponent<TriMesh>, RendCompDesc>(CLSID_TriMesh);

		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM != nullptr)
		{
			if (DACOM->RegisterComponent(factory, CLSID_TriMesh, DACOM_NORMAL_PRIORITY) == GR_OK)
			{
				g_triMeshFactory = factory;
			}
		}

		// The manager keeps its own reference.
		factory->Release();
	}

	/*
	 * Unregisters the TriMesh component factory.
	 */
	void Shutdown_TriMesh()
	{
		if (g_triMeshFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_triMeshFactory, CLSID_TriMesh);
			g_triMeshFactory = nullptr;
		}
	}
}
