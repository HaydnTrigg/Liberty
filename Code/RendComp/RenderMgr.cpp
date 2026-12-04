#include "RenderMgr.h"

#include <vector>

#include <x86math/Tfuncs.h>		// Tmin, Tmax, Tabs

#include "View2D.h"				// ViewRect

/*
 * RenderMgr.cpp
 *
 * rendcomp.dll - the DACOM "RenderManager" component.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/RenderMgr.cpp,
 * 0x6C32090 - 0x6C34080; an older version is in the Conquest tree as
 * EngComps/RenderMgr/RenderMgr.cpp). The original's VC6 containers are
 * replaced by their std:: equivalents with the same ordering, and the math
 * engine it linked statically by the exports of x86math.dll.
 */

#define MULTI_LEVEL_DIR		"MultiLevel"	// directory holding the levels of detail
#define SWITCH_DIST_FILE	"Switch2"		// the switch distances, as floats
#define LEVEL_DIR_PREFIX	"Level"			// "Level0", "Level1", ...

// The switch distances of an archetype with a single level.
#define SIMPLE_NEAR_DISTANCE	0.0f
#define SIMPLE_FAR_DISTANCE		1000000.0f

//--------------------------------------------------------------------------//
// Services shared by the components of the DLL
//--------------------------------------------------------------------------//

IEngine*				g_engine			= nullptr;
IRenderPipeline8B*		g_renderpipeline	= nullptr;
IMaterialLibrary*		g_materiallibrary	= nullptr;
IRPVertexBuffer*		g_rpvertexbuffer	= nullptr;
IRPIndexBuffer*			g_rpindexbuffer		= nullptr;
IRPDraw*				g_rpdraw			= nullptr;
IVertexBufferManager*	g_vbuffermanager	= nullptr;

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// Releases an interface and forgets it.
template <class Type>
static void ReleaseService(Type*& service)
{
	if (service != nullptr)
	{
		service->Release();
		service = nullptr;
	}
}

// The archetype of an instance, INVALID_ARCHETYPE_INDEX if it has none. The
// engine counts a reference for the index it returns; the manager only looks
// the archetype up, so the reference goes straight back.
static ARCHETYPE_INDEX GetInstanceArchetype(INSTANCE_INDEX inst_index)
{
	const ARCHETYPE_INDEX arch_index = g_engine->get_instance_archetype(inst_index);

	if (arch_index != INVALID_ARCHETYPE_INDEX)
	{
		g_engine->release_archetype(arch_index);
	}

	return arch_index;
}

// The inverse of a transform made of a rotation and a translation: the
// transposed rotation, and the translation taken back through it.
static Transform GetInverse(const Transform& transform)
{
	return Transform(transform.Matrix::get_transpose(), -transpose_mul(transform, transform.translation));
}

// Reads a whole file of the file system as floats. Returns false, with no
// values, if the file is missing or cannot be read.
static bool ReadFloats(IFileSystem* filesys, const char* name, std::vector<float>& out_values)
{
	out_values.clear();

	DAFILEDESC desc(name);
	HANDLE file = filesys->OpenChild(&desc);

	if (file == INVALID_HANDLE_VALUE)
	{
		return false;
	}

	const DWORD size = filesys->GetFileSize(file);

	// Room for all of the file even if it does not end on a whole float; the
	// odd bytes are not part of the values.
	std::vector<float> values((size + sizeof(float) - 1) / sizeof(float));

	DWORD bytes_read;
	const BOOL was_read = filesys->ReadFile(file, values.data(), size, &bytes_read, nullptr);

	filesys->CloseHandle(file);

	if (!was_read)
	{
		return false;
	}

	values.resize(size / sizeof(float));
	out_values.swap(values);
	return true;
}

//--------------------------------------------------------------------------//
// RenderMgr
//--------------------------------------------------------------------------//

RenderMgr::RenderMgr()
{
	render_components_loaded = false;

	system = nullptr;
	g_engine = nullptr;
}

/*
 * Archetypes nobody destroyed are reported, not cleaned up: their render
 * archetypes stay with the render components. The shared services go before
 * the render components do.
 */
RenderMgr::~RenderMgr()
{
	for (APPR_ARCH_MAP::iterator arch = archetypes.begin(); arch != archetypes.end(); ++arch)
	{
		GENERAL_NOTICE(TEMPSTR("RenderMgr: dtor: Archetype %d has dangling render data\n", arch->first));
	}

	ReleaseService(system);

	ReleaseService(g_materiallibrary);
	ReleaseService(g_rpindexbuffer);
	ReleaseService(g_rpvertexbuffer);
	ReleaseService(g_rpdraw);
	ReleaseService(g_renderpipeline);
	ReleaseService(g_vbuffermanager);

	g_engine = nullptr;

	unload_render_components();
}

GENRESULT RenderMgr::init(SYSCONSUMERDESC* info)
{
	if (info == nullptr || info->system == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	system = info->system;
	system->AddRef();

	return GR_OK;
}

RenderArchetype* RenderMgr::find_archetype(ARCHETYPE_INDEX arch_index)
{
	APPR_ARCH_MAP::iterator ai = archetypes.find(arch_index);

	return (ai != archetypes.end()) ? &ai->second : nullptr;
}

//--------------------------------------------------------------------------//
// IAggregateComponent
//--------------------------------------------------------------------------//

/*
 * Acquires the services the render components of the DLL share, then creates
 * the render components. A system without a render pipeline or without a
 * material library only costs a warning; if there is a render pipeline, the
 * vertex buffer manager and the pipeline's buffer and draw interfaces have to
 * be there too.
 */
GENRESULT RenderMgr::Initialize(void)
{
	if (system == nullptr)
	{
		return GR_GENERIC;
	}

	if (system->QueryInterface(IID_IRenderPipeline8B, (void**)&g_renderpipeline) < GR_OK)
	{
		GENERAL_WARNING("RenderMgr: Failed to get IID_IRenderPipeline");
	}

	if (g_renderpipeline != nullptr)
	{
		if (system->QueryInterface(IID_IVertexBufferManager, (void**)&g_vbuffermanager) < GR_OK)
		{
			return GR_GENERIC;
		}

		if (g_renderpipeline->QueryInterface(IID_IRPVertexBuffer, (void**)&g_rpvertexbuffer) < GR_OK)
		{
			return GR_GENERIC;
		}

		if (g_renderpipeline->QueryInterface(IID_IRPIndexBuffer, (void**)&g_rpindexbuffer) < GR_OK)
		{
			return GR_GENERIC;
		}

		if (g_renderpipeline->QueryInterface(IID_IRPDraw, (void**)&g_rpdraw) < GR_OK)
		{
			return GR_GENERIC;
		}
	}

	if (system->QueryInterface(IID_IMaterialLibrary, (void**)&g_materiallibrary) < GR_OK)
	{
		GENERAL_WARNING("RenderMgr: Failed to get IID_IMaterialLibrary");
	}

	// The engine is the outer component of the aggregate. No reference is
	// kept on it: it owns the manager.
	if (static_cast<IEngineComponent*>(this)->QueryInterface(IID_IEngine, (void**)&g_engine) < GR_OK)
	{
		GENERAL_WARNING("RenderMgr: Initialize: unable to acquire IID_IEngine\n");
		return GR_GENERIC;
	}
	g_engine->Release();

	if (load_render_components() < GR_OK)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IEngineComponent
//--------------------------------------------------------------------------//

void RenderMgr::update(SINGLE dt)
{
	for (COMPONENT_LIST::iterator cmp = components.begin(); cmp != components.end(); ++cmp)
	{
		(*cmp)->update(dt);
	}
}

BOOL32 RenderMgr::create_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	if (archetypes.insert(APPR_ARCH_MAP::value_type(arch_index, RenderArchetype())).second == false)
	{
		return FALSE;
	}

	if (create_multilevel_archetype(arch_index, filesys) >= GR_OK)
	{
		return TRUE;
	}

	if (create_simple_archetype(arch_index, filesys) >= GR_OK)
	{
		return TRUE;
	}

	archetypes.erase(arch_index);

	return FALSE;
}

void RenderMgr::duplicate_archetype(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index)
{
	const RenderArchetype* old_render_arch = find_archetype(old_arch_index);

	if (old_render_arch == nullptr)
	{
		return;
	}

	if (archetypes.insert(APPR_ARCH_MAP::value_type(new_arch_index, RenderArchetype())).second == false)
	{
		return;
	}

	RenderArchetype* new_render_arch = find_archetype(new_arch_index);

	if (new_render_arch == nullptr)
	{
		return;
	}

	// The copy shares the components and the switch distances; every level
	// gets a render archetype of its own from the component of the level.
	*new_render_arch = *old_render_arch;

	const int num_lods = old_render_arch->get_num_lod_levels();

	for (int lod = 0; lod < num_lods; lod++)
	{
		const RenderArchetypeLod* old_render_lod = old_render_arch->get_lod_at_level(lod);
		const RenderArchetypeLod* new_render_lod = new_render_arch->get_lod_at_level(lod);

		new_render_arch->set_render_archetype_at_level(lod, new_render_lod->render_component->duplicate_archetype(old_render_lod->render_arch));
	}
}

void RenderMgr::destroy_archetype(ARCHETYPE_INDEX arch_index)
{
	APPR_ARCH_MAP::iterator ai = archetypes.find(arch_index);

	if (ai != archetypes.end())
	{
		const RenderArchetype* render_arch = &ai->second;

		const int num_lods = render_arch->get_num_lod_levels();

		for (int lod = 0; lod < num_lods; lod++)
		{
			const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod);
			render_lod->render_component->destroy_archetype(render_lod->render_arch);
		}

		archetypes.erase(ai);
	}
}

/*
 * The interfaces of an archetype are those of its current level.
 */
GENRESULT RenderMgr::query_archetype_interface(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	if (render_arch->current_lod == render_arch->get_num_lod_levels())
	{
		*out_iif = nullptr;
		return GR_DATA_NOT_FOUND;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(render_arch->current_lod);

	return render_lod->render_component->query_archetype_interface(render_lod->render_arch, iid, out_iif);
}

/*
 * An instance is created in every level of its archetype. If a level refuses,
 * the levels before it give the instance up again.
 */
BOOL32 RenderMgr::create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return FALSE;
	}

	const int num_lods = render_arch->get_num_lod_levels();

	for (int lod = 0; lod < num_lods; lod++)
	{
		const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod);

		if (render_lod->render_component->create_instance(inst_index, render_lod->render_arch) == FALSE)
		{
			lod--;
			while (lod >= 0)
			{
				render_lod = render_arch->get_lod_at_level(lod);
				render_lod->render_component->destroy_instance(inst_index, render_lod->render_arch);
				lod--;
			}

			return FALSE;
		}
	}

	return TRUE;
}

void RenderMgr::destroy_instance(INSTANCE_INDEX inst_index)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return;
	}

	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return;
	}

	const int num_lods = render_arch->get_num_lod_levels();

	for (int lod = 0; lod < num_lods; lod++)
	{
		const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod);
		render_lod->render_component->destroy_instance(inst_index, render_lod->render_arch);
	}
}

void RenderMgr::update_instance(INSTANCE_INDEX inst_index, SINGLE dt)
{
	// Tells each render component to update the given instance.
	for (COMPONENT_LIST::iterator cmp = components.begin(); cmp != components.end(); ++cmp)
	{
		(*cmp)->update_instance(inst_index, dt);
	}
}

/*
 * The interfaces of an instance are those of the current level of its
 * archetype.
 */
GENRESULT RenderMgr::query_instance_interface(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	if (render_arch->current_lod == render_arch->get_num_lod_levels())
	{
		*out_iif = nullptr;
		return GR_DATA_NOT_FOUND;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(render_arch->current_lod);

	return render_lod->render_component->query_instance_interface(inst_index, render_lod->render_arch, iid, out_iif);
}

//--------------------------------------------------------------------------//
// IRenderer
//--------------------------------------------------------------------------//

BOOL32 RenderMgr::get_archetype_statistics(ARCHETYPE_INDEX arch_index, float lod_fraction, StatType statistic, DACOM_VARIANT out_value)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return FALSE;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_distance(lod_fraction);

	if (render_lod == nullptr)
	{
		return FALSE;
	}

	return render_lod->render_component->get_archetype_statistics(render_lod->render_arch, lod_fraction, statistic, out_value);
}

BOOL32 RenderMgr::get_archetype_bounding_box(ARCHETYPE_INDEX arch_index, float lod_fraction, SINGLE* out_box)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return FALSE;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_distance(lod_fraction);

	if (render_lod == nullptr)
	{
		return FALSE;
	}

	return render_lod->render_component->get_archetype_bounding_box(render_lod->render_arch, lod_fraction, out_box);
}

BOOL32 RenderMgr::get_archetype_centroid(ARCHETYPE_INDEX arch_index, float lod_fraction, Vector& out_centroid)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return FALSE;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_distance(lod_fraction);

	if (render_lod == nullptr)
	{
		return FALSE;
	}

	return render_lod->render_component->get_archetype_centroid(render_lod->render_arch, lod_fraction, out_centroid);
}

BOOL32 RenderMgr::split_archetype(ARCHETYPE_INDEX arch_index, const Vector& normal, float d, ARCHETYPE_INDEX r0, ARCHETYPE_INDEX r1, U32 sa_flags, INSTANCE_INDEX inst_index)
{
	unused(arch_index);
	unused(normal);
	unused(d);
	unused(r0);
	unused(r1);
	unused(sa_flags);
	unused(inst_index);

	return FALSE;
}

vis_state RenderMgr::render_instance(ICamera* camera, INSTANCE_INDEX inst_index, float lod_fraction, U32 flags, const Transform* tr, IMaterial* material)
{
	if (lod_fraction < 0.0f)
	{
		return VS_NOT_VISIBLE;
	}

	const Transform& inst_xform = g_engine->get_transform(inst_index);
	const float max_scale = (tr == nullptr) ? 1.0f : Tmax(Tmax(tr->get_i().magnitude(), tr->get_j().magnitude()), tr->get_k().magnitude());

	const Transform* world_adjust_tr_pt = tr;
	Transform world_adjust_tr(false);

	// Calculate the modifier transform as requested. This happens once, for
	// the instance the caller names; the children get the result.
	//
	if (tr != nullptr && !(flags & RF_DONT_RECURSE_TRANSFORM))
	{
		if (flags & RF_TRANSLATE_FIRST)
		{
			world_adjust_tr = Transform(*static_cast<const Matrix*>(tr), tr->rotate(tr->translation));
			flags &= ~RF_TRANSLATE_FIRST;
		}
		else
		{
			world_adjust_tr = *tr;
		}

		if (flags & RF_TRANSFORM_LOCAL)
		{
			// convert to world space
			world_adjust_tr = inst_xform * world_adjust_tr * GetInverse(inst_xform);
			flags &= ~RF_TRANSFORM_LOCAL;
		}

		flags |= RF_DONT_RECURSE_TRANSFORM;
		world_adjust_tr_pt = &world_adjust_tr;
	}

	// Where the instance is in view space, going by its own bounding sphere:
	// the children are culled when their turn comes.
	//
	float radius;
	Vector center;
	g_engine->get_instance_bounding_sphere(inst_index, EN_DONT_RECURSE, &radius, &center);

	if (radius < 0.001)
	{
		radius = 1.0f;
	}

	const Vector world_pos(inst_xform * center);
	const Vector view_pos(camera->get_inverse_transform() * world_pos);
	const float depth = Tabs(view_pos.z);

	vis_state vs;

	if (flags & RF_DONT_CULL_FRUSTUM)
	{
		vs = VS_FULLY_VISIBLE;
	}
	else
	{
		vs = camera->object_visibility(view_pos, radius * max_scale);
	}

	// NOTE: this instance or archetype might be invalid (if it has nothing to
	// render, like a bone) but children might be valid.
	if (vs >= VS_PARTIALLY_VISIBLE)
	{
		const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);
		RenderArchetype* render_arch = (arch_index != INVALID_ARCHETYPE_INDEX) ? find_archetype(arch_index) : nullptr;

		if (render_arch != nullptr)
		{
			const int num_lods = render_arch->get_num_lod_levels();
			const RenderArchetypeLod* render_lod = nullptr;
			U32 component_flags = flags;

			if (flags & RF_SAME_LOD)
			{
				if (render_arch->current_lod < num_lods)
				{
					render_lod = render_arch->get_lod_at_level(render_arch->current_lod);
				}
			}
			else if (flags & RF_RELATIVE_LOD)
			{
				// The engine is asked for the root of the instance and the
				// camera for its field of view, but neither answer is used.
				if (render_arch->unknown0C)
				{
					g_engine->get_instance_root(inst_index);
				}

				camera->get_fovx();

				// The switch distances are compared with the depth of the
				// instance, corrected for the zoom of the camera (half the
				// width of its pane over its projection constant) and for the
				// scale of the modifier transform, times lod_fraction.
				const ViewRect* pane = camera->get_pane();
				const float half_width = (float)((pane->x1 - pane->x0 + 1) / 2);
				const float hpc = camera->get_hpc();
				const float znear = camera->get_znear();

				component_flags &= ~RF_RELATIVE_LOD;
				render_lod = render_arch->get_lod_at_distance(half_width / (znear * hpc) / max_scale * depth * lod_fraction);
			}
			else if (num_lods > 0)
			{
				render_lod = render_arch->get_lod_at_level(0);
			}

			if (render_lod != nullptr)
			{
				render_arch->current_lod = (int)(render_lod - render_arch->get_lod_at_level(0));

				render_lod->render_component->set_instance_archetype(inst_index, render_lod->render_arch);
				render_lod->render_component->render_instance(camera, render_lod->render_arch, inst_index, component_flags, world_adjust_tr_pt, material);
			}
			else
			{
				render_arch->current_lod = num_lods;
				vs = VS_NOT_VISIBLE;
			}
		}
	}

	// render children
	//
	if (!(flags & RF_DONT_RENDER_CHILDREN))
	{
		INSTANCE_INDEX child = INVALID_INSTANCE_INDEX;

		while (INVALID_INSTANCE_INDEX != (child = g_engine->get_instance_child_next(inst_index, EN_DONT_RECURSE, child)))
		{
			const vis_state child_vs = render_instance(camera, child, lod_fraction, flags, world_adjust_tr_pt, material);

			if (vs != child_vs)
			{
				vs = Tmin(Tmax(vs, child_vs), VS_PARTIALLY_VISIBLE);
			}
		}
	}

	return vs;
}

//--------------------------------------------------------------------------//
// IRenderer2
//--------------------------------------------------------------------------//

GENRESULT RenderMgr::get_instance_num_lods(INSTANCE_INDEX inst_index, S32* out_num_lods)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return get_archetype_num_lods(arch_index, out_num_lods);
}

GENRESULT RenderMgr::get_instance_lod(INSTANCE_INDEX inst_index, S32* out_lod)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return get_archetype_lod(arch_index, out_lod);
}

GENRESULT RenderMgr::set_instance_lod(INSTANCE_INDEX inst_index, S32 lod)
{
	GENRESULT result = GR_GENERIC;

	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return result;
	}

	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return result;
	}

	if (lod < render_arch->get_num_lod_levels())
	{
		const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod);

		result = render_lod->render_component->set_instance_archetype(inst_index, render_lod->render_arch);

		if (result == GR_OK)
		{
			render_arch->current_lod = lod;
		}
	}
	else if (lod == render_arch->get_num_lod_levels())
	{
		// "None" has no component to tell; the result stays a failure.
		render_arch->current_lod = lod;
	}

	return result;
}

GENRESULT RenderMgr::get_archetype_num_lods(ARCHETYPE_INDEX arch_index, S32* out_num_lods)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	*out_num_lods = render_arch->get_num_lod_levels();
	return GR_OK;
}

GENRESULT RenderMgr::get_archetype_lod(ARCHETYPE_INDEX arch_index, S32* out_lod)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	*out_lod = render_arch->current_lod;
	return GR_OK;
}

GENRESULT RenderMgr::set_archetype_lod(ARCHETYPE_INDEX arch_index, S32 lod)
{
	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr || lod > render_arch->get_num_lod_levels())
	{
		return GR_GENERIC;
	}

	render_arch->current_lod = lod;
	return GR_OK;
}

GENRESULT RenderMgr::get_archetype_lod_range(ARCHETYPE_INDEX arch_index, S32 lod, float* out_min_distance, float* out_max_distance)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr || lod >= render_arch->get_num_lod_levels())
	{
		return GR_GENERIC;
	}

	*out_min_distance = render_arch->switch_distances[lod];
	*out_max_distance = render_arch->switch_distances[lod + 1];
	return GR_OK;
}

GENRESULT RenderMgr::set_archetype_lod_range(ARCHETYPE_INDEX arch_index, S32 lod, float min_distance, float max_distance)
{
	if (!(min_distance <= max_distance))
	{
		return GR_GENERIC;
	}

	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr || lod >= render_arch->get_num_lod_levels())
	{
		return GR_GENERIC;
	}

	render_arch->switch_distances[lod] = min_distance;
	render_arch->switch_distances[lod + 1] = max_distance;
	return GR_OK;
}

GENRESULT RenderMgr::get_instance_lod_range(INSTANCE_INDEX inst_index, S32 lod, float* out_min_distance, float* out_max_distance)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return get_archetype_lod_range(arch_index, lod, out_min_distance, out_max_distance);
}

GENRESULT RenderMgr::set_instance_lod_range(INSTANCE_INDEX inst_index, S32 lod, float min_distance, float max_distance)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return set_archetype_lod_range(arch_index, lod, min_distance, max_distance);
}

BOOL32 RenderMgr::get_archetype_lod_statistics(ARCHETYPE_INDEX arch_index, S32 lod, StatType statistic, DACOM_VARIANT out_value)
{
	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr || lod >= render_arch->get_num_lod_levels())
	{
		return FALSE;
	}

	const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod);

	return render_lod->render_component->get_archetype_statistics(render_lod->render_arch, 1.0f, statistic, out_value);
}

GENRESULT RenderMgr::set_archetype_flags(ARCHETYPE_INDEX arch_index, U32 unknown, U32 flags)
{
	unused(unknown);

	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	render_arch->unknown0C = (flags & RENDER_ARCH_FLAG_UNKNOWN0) != 0;
	return GR_OK;
}

GENRESULT RenderMgr::set_instance_flags(INSTANCE_INDEX inst_index, U32 unknown, U32 flags)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return set_archetype_flags(arch_index, unknown, flags);
}

GENRESULT RenderMgr::get_archetype_flags(ARCHETYPE_INDEX arch_index, U32 unknown, U32* out_flags)
{
	unused(unknown);

	*out_flags = 0;

	const RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	if (render_arch->unknown0C)
	{
		*out_flags |= RENDER_ARCH_FLAG_UNKNOWN0;
	}

	return GR_OK;
}

GENRESULT RenderMgr::get_instance_flags(INSTANCE_INDEX inst_index, U32 unknown, U32* out_flags)
{
	const ARCHETYPE_INDEX arch_index = GetInstanceArchetype(inst_index);

	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	return get_archetype_flags(arch_index, unknown, out_flags);
}

//--------------------------------------------------------------------------//
// Render components
//--------------------------------------------------------------------------//

/*
 * Every line of the [RenderManager] section of the DACOM profile names a
 * render component. The ones DACOM cannot create are left out without a word.
 */
GENRESULT RenderMgr::load_render_components(void)
{
	if (render_components_loaded)
	{
		unload_render_components();
	}

	COMPTR<IProfileParser> IPP;

	if (DACOM_Acquire()->QueryInterface(IID_IProfileParser, IPP) < GR_OK)
	{
		GENERAL_WARNING("RenderMgr: load_engine_components: unable to acquire IID_IProfileParser\n");
		return GR_GENERIC;
	}

	HANDLE hSection = IPP->CreateSection(CLSID_RenderManager);

	if (hSection == nullptr)
	{
		GENERAL_WARNING("RenderMgr: load_engine_components: [RenderManager] section not found!");
		return GR_GENERIC;
	}

	RendCompDesc info;
	char line[1024 + 1];

	for (U32 line_num = 0; IPP->ReadProfileLine(hSection, line_num, line, 1024); line_num++)
	{
		// check for comment
		if (line[0] == ';')
		{
			continue;
		}

		// find end of clsid
		char* p = line;

		while (*p && (*p != '\t' && *p != ' ' && *p != ';'))
		{
			p++;
		}

		*p = 0;

		info.interface_name = line;
		info.system_services = system;
		info.engine_services = g_engine;

		IRenderComponent* render_comp;

		if (DACOM_Acquire()->CreateInstance(&info, (void**)&render_comp) >= GR_OK)
		{
			components.push_back(render_comp);
		}
	}

	IPP->CloseSection(hSection);

	render_components_loaded = true;

	return GR_OK;
}

GENRESULT RenderMgr::unload_render_components(void)
{
	for (COMPONENT_LIST::iterator cmp = components.begin(); cmp != components.end(); ++cmp)
	{
		(*cmp)->Release();
	}

	components.clear();

	render_components_loaded = false;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Archetype creation
//--------------------------------------------------------------------------//

GENRESULT RenderMgr::create_multilevel_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	COMPTR<IFileSystem> lodDir;
	DAFILEDESC multilevel(MULTI_LEVEL_DIR);

	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	if (filesys->CreateInstance(&multilevel, lodDir) < GR_OK)
	{
		return GR_GENERIC;
	}

	// The switch distances give the number of levels: one distance more than
	// there are levels. Without them there is one level, and nobody sets its
	// distances.
	std::vector<float> switch_distances;

	if (ReadFloats(lodDir, SWITCH_DIST_FILE, switch_distances) && !switch_distances.empty())
	{
		render_arch->set_num_lod_levels((int)switch_distances.size() - 1);

		// A single distance means no level at all (the shipped DLL crashed on
		// such a file).
		if (render_arch->get_num_lod_levels() > 0)
		{
			render_arch->switch_distances = switch_distances;
		}
	}
	else
	{
		render_arch->set_num_lod_levels(1);
	}

	// load all detail levels by entering directories named "Level0", "Level1", ...
	// and reading the contents.

	COMPTR<IFileSystem> levelDir;
	char level_name[32];

	const int num_lods = render_arch->get_num_lod_levels();

	for (int lod_level = 0; lod_level < num_lods; lod_level++)
	{
		snprintf(level_name, sizeof(level_name), LEVEL_DIR_PREFIX "%d", lod_level);

		DAFILEDESC arch_dir(level_name);

		bool succeeded = false;

		if (lodDir->CreateInstance(&arch_dir, levelDir) >= GR_OK)
		{
			// Every component is asked; the level is that of the last one
			// that made something of the directory.
			for (COMPONENT_LIST::iterator cmp = components.begin(); cmp != components.end(); ++cmp)
			{
				const RENDER_ARCHETYPE render_arch_handle = (*cmp)->create_archetype(levelDir);

				if (render_arch_handle != INVALID_RENDER_ARCHETYPE)
				{
					render_arch->set_render_archetype_at_level(lod_level, render_arch_handle);
					render_arch->set_render_component_at_level(lod_level, (*cmp));
					succeeded = true;
				}
			}
		}

		if (!succeeded)
		{
			// destroy all lods
			//
			lod_level--;
			while (lod_level >= 0)
			{
				const RenderArchetypeLod* render_lod = render_arch->get_lod_at_level(lod_level);
				render_lod->render_component->destroy_archetype(render_lod->render_arch);
				lod_level--;
			}

			render_arch->set_num_lod_levels(0);

			return GR_GENERIC;
		}
	}

	return GR_OK;
}

GENRESULT RenderMgr::create_simple_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	RenderArchetype* render_arch = find_archetype(arch_index);

	if (render_arch == nullptr)
	{
		return GR_GENERIC;
	}

	for (COMPONENT_LIST::iterator cmp = components.begin(); cmp != components.end(); ++cmp)
	{
		const RENDER_ARCHETYPE render_arch_handle = (*cmp)->create_archetype(filesys);

		if (render_arch_handle != INVALID_RENDER_ARCHETYPE)
		{
			// Note that we delay setting this stuff until here in an
			// attempt to not have to undo the state of a partially created
			// renderarchetype in the event that no render component
			// creates this archetype
			//
			render_arch->set_num_lod_levels(1);
			render_arch->switch_distances[0] = SIMPLE_NEAR_DISTANCE;
			render_arch->switch_distances[1] = SIMPLE_FAR_DISTANCE;
			render_arch->set_render_archetype_at_level(0, render_arch_handle);
			render_arch->set_render_component_at_level(0, (*cmp));

			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_renderManagerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the RenderManager component factory with the component manager.
	 */
	void Register_RenderManager()
	{
		g_renderManagerFactory = RegisterComponentFactory<DAComponentAggregate<RenderMgr>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_RenderManager, DACOM_NORMAL_PRIORITY);
	}

	/*
	 * Unregisters the RenderManager component factory.
	 */
	void Shutdown_RenderManager()
	{
		if (g_renderManagerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_renderManagerFactory, CLSID_RenderManager);
			g_renderManagerFactory = nullptr;
		}
	}
}
