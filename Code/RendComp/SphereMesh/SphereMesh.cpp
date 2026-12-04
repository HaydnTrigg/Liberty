#include "RendComp.h"

#include <map>

#include "SphereMeshArchetype.h"
#include "SphereMeshInstance.h"

/*
 * SphereMesh.cpp
 *
 * rendcomp.dll - the DACOM "SphereMesh" component: the render component for
 * spheres (planets), created by the RenderManager like TriMesh and VMesh.
 *
 * Ported from the shipped rendcomp.dll (0x6C29AE0 - 0x6C2A950, dalibs
 * Src/RendComp/SphereMesh/SphereMesh.cpp). A render archetype of this
 * component is the address of its SphereMeshArchetype; the instances are kept
 * by engine instance index. The original's handlemap (a std::map with a
 * one-entry lookup cache) is a plain std::map here.
 */

#define CLSID_SphereMesh "SphereMesh"

//--------------------------------------------------------------------------//
// Archetype handles
//--------------------------------------------------------------------------//

static inline SphereMeshArchetype* get_archetype(RENDER_ARCHETYPE render_arch)
{
	if (render_arch == INVALID_RENDER_ARCHETYPE)
	{
		return NULL;
	}
	return reinterpret_cast<SphereMeshArchetype*>(static_cast<UINT_PTR>(render_arch));
}

static inline RENDER_ARCHETYPE get_render_archetype(SphereMeshArchetype* archetype)
{
	if (archetype == NULL)
	{
		return INVALID_RENDER_ARCHETYPE;
	}
	return static_cast<RENDER_ARCHETYPE>(reinterpret_cast<UINT_PTR>(archetype));
}

//--------------------------------------------------------------------------//
// SphereMesh
//--------------------------------------------------------------------------//

struct SphereMesh : public IRenderComponent
{
	BEGIN_DACOM_MAP_INBOUND(SphereMesh)
	DACOM_INTERFACE_ENTRY2(IID_IRenderComponent, IRenderComponent)
	END_DACOM_MAP()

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

	typedef std::map<INSTANCE_INDEX, SphereMeshInstance*> INSTANCE_MAP;

	INSTANCE_MAP instances;
};

GENRESULT SphereMesh::init(RendCompDesc* info)
{
	if (info->system_services == NULL || info->engine_services == NULL)
	{
		return GR_INVALID_PARMS;		// must have a system container
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Archetypes
//--------------------------------------------------------------------------//

RENDER_ARCHETYPE SphereMesh::create_archetype(IFileSystem* filesys)
{
	SphereMeshArchetype* archetype = new SphereMeshArchetype();

	if (archetype->initialize() < GR_OK)
	{
		delete archetype;
		return INVALID_RENDER_ARCHETYPE;
	}

	if (archetype->load(filesys, g_renderpipeline, g_vbuffermanager, g_materiallibrary) < GR_OK)
	{
		delete archetype;
		return INVALID_RENDER_ARCHETYPE;
	}

	return get_render_archetype(archetype);
}

/*
 * A sphere archetype cannot be duplicated: clone() is not implemented, so
 * this always answers INVALID_RENDER_ARCHETYPE. (The original tests the result
 * of clone as a boolean, so it would take a success for a failure.)
 */
RENDER_ARCHETYPE SphereMesh::duplicate_archetype(RENDER_ARCHETYPE render_arch)
{
	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	SphereMeshArchetype* new_archetype = NULL;
	if (archetype->clone(&new_archetype) == GR_OK)
	{
		return INVALID_RENDER_ARCHETYPE;
	}

	return get_render_archetype(new_archetype);
}

void SphereMesh::destroy_archetype(RENDER_ARCHETYPE render_arch)
{
	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return;
	}

	delete archetype;
}

GENRESULT SphereMesh::query_archetype_interface(RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return GR_GENERIC;
	}

	return archetype->QueryInterface(iid, reinterpret_cast<void**>(out_iif));
}

bool SphereMesh::split_archetype(RENDER_ARCHETYPE render_arch, const Vector& normal, float d, RENDER_ARCHETYPE* r0, RENDER_ARCHETYPE* r1, U32 sa_flags, INSTANCE_INDEX inst_index)
{
	unused(inst_index);

	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return false;
	}

	SphereMeshArchetype* out_archetype_0;
	SphereMeshArchetype* out_archetype_1;

	if (archetype->split(normal, d, sa_flags, &out_archetype_0, &out_archetype_1) < GR_OK)
	{
		return false;
	}

	*r0 = get_render_archetype(out_archetype_0);
	*r1 = get_render_archetype(out_archetype_1);

	return true;
}

bool SphereMesh::get_archetype_statistics(RENDER_ARCHETYPE render_arch, float lod_fraction, StatType statistic, DACOM_VARIANT out_value)
{
	unused(lod_fraction);

	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return false;
	}

	// The count goes out through a variant that refers to a U32.
	U32* out_count;

	switch (statistic)
	{
	case ST_NUM_PRIMITIVES:
	case ST_NUM_FACES:
		if ((out_count = static_cast<U32*>(out_value)) != NULL)
		{
			*out_count = archetype->get_num_mesh_faces();
			return true;
		}
		break;

	case ST_NUM_VERTICES:
		if ((out_count = static_cast<U32*>(out_value)) != NULL)
		{
			*out_count = archetype->get_num_mesh_vertices();
			return true;
		}
		break;

	default:
		break;
	}

	return false;
}

bool SphereMesh::get_archetype_bounding_box(RENDER_ARCHETYPE render_arch, float lod_fraction, SINGLE out_box[6])
{
	unused(lod_fraction);

	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return false;
	}

	archetype->get_bounding_box(out_box);

	return true;
}

bool SphereMesh::get_archetype_centroid(RENDER_ARCHETYPE render_arch, float lod_fraction, Vector& out_centroid)
{
	unused(lod_fraction);

	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return false;
	}

	archetype->get_centroid(&out_centroid);

	return true;
}

//--------------------------------------------------------------------------//
// Instances
//--------------------------------------------------------------------------//

BOOL32 SphereMesh::create_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	SphereMeshArchetype* archetype = get_archetype(render_arch);
	if (archetype == NULL)
	{
		return FALSE;
	}

	SphereMeshInstance* instance;
	if (archetype->create_instance(inst_index, &instance) < GR_OK)
	{
		return FALSE;
	}

	Vector center;
	float radius;
	archetype->get_bounding_sphere(&center, &radius);

	g_engine->set_instance_bounding_sphere(inst_index, EN_DONT_RECURSE, radius, center);

	// (An index that already has an instance keeps it and the new one is left
	// behind, as in the original; the engine never asks for that.)
	instances.insert(INSTANCE_MAP::value_type(inst_index, instance));

	return TRUE;
}

void SphereMesh::destroy_instance(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	unused(render_arch);

	INSTANCE_MAP::iterator inst = instances.find(inst_index);
	if (inst == instances.end())
	{
		return;
	}

	inst->second->cleanup();
	delete inst->second;

	instances.erase(inst);
}

void SphereMesh::update_instance(INSTANCE_INDEX inst_index, float dt)
{
	unused(inst_index);
	unused(dt);
}

GENRESULT SphereMesh::query_instance_interface(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch, const char* iid, IDAComponent** out_iif)
{
	unused(render_arch);

	INSTANCE_MAP::iterator inst = instances.find(inst_index);
	if (inst == instances.end())
	{
		return GR_GENERIC;
	}

	if (inst->second->QueryInterface(iid, reinterpret_cast<void**>(out_iif)) < GR_OK)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

void SphereMesh::update(float dt)
{
	unused(dt);
}

bool SphereMesh::render_instance(ICamera* camera, RENDER_ARCHETYPE render_arch, INSTANCE_INDEX inst_index, U32 flags, const Transform* tr, IMaterial* material)
{
	unused(render_arch);
	unused(flags);

	INSTANCE_MAP::iterator inst = instances.find(inst_index);
	if (inst == instances.end())
	{
		return false;
	}

	return inst->second->render(camera, tr, material);
}

GENRESULT SphereMesh::set_instance_archetype(INSTANCE_INDEX inst_index, RENDER_ARCHETYPE render_arch)
{
	unused(inst_index);
	unused(render_arch);
	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* g_sphereMeshFactory = nullptr;

extern "C"
{
	/*
	 * Registers the SphereMesh component factory with DACOM. Called once from
	 * DllMain (DLL_PROCESS_ATTACH).
	 */
	void Register_SphereMesh()
	{
		IComponentFactory* factory = new DAComponentFactory<DAComponent<SphereMesh>, RendCompDesc>(CLSID_SphereMesh);

		ICOManager* DACOM = DACOM_Acquire();
		if (DACOM != NULL)
		{
			if (DACOM->RegisterComponent(factory, CLSID_SphereMesh, DACOM_NORMAL_PRIORITY) == GR_OK)
			{
				g_sphereMeshFactory = factory;
			}
		}

		// The manager keeps its own reference.
		factory->Release();
	}

	/*
	 * Unregisters the SphereMesh component factory.
	 */
	void Shutdown_SphereMesh()
	{
		if (g_sphereMeshFactory != nullptr)
		{
			ICOManager* DACOM = DACOM_Acquire();
			if (DACOM != NULL)
			{
				DACOM->UnregisterComponent(g_sphereMeshFactory, CLSID_SphereMesh);
			}
			g_sphereMeshFactory = nullptr;
		}
	}
}
