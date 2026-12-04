#include <DACOM.h>
#include <math.h>

#include <initializer_list>
#include <unordered_map>

#include <Core/Immortal.h>
#include <Core/TempStr.h>
#include <Shading/IMaterialLibrary.h>
#include <x86math/3dMath.h>

#include "FLAppearance.h"
#include "FLMaterials.h"
#include "ShadowTexture.h"
#include "Materials/BackdropMaterial.h"
#include "Materials/CloakMaterial.h"
#include "Materials/ColorizeMaterial.h"
#include "Materials/EnvMapMaterial.h"
#include "Materials/ShadowMaterial.h"
#include "Materials/VisibleCounterMaterial.h"
#include "Materials/WireMaterial.h"
#include "Materials/WireMaterial2.h"

/*
 * FLAppearance.cpp
 *
 * flmaterials.dll - the DACOM "FLAppearance" component, the values of the
 * instances and the shadow draw.
 */

// The names the override materials are made with, by AppearanceMaterial.
static const char* const g_materialNames[APPEARANCE_MATERIAL_COUNT] =
{
	CLSID_ColorizeMaterial,
	CLSID_WireMaterial,
	CLSID_WireMaterial2,
	CLSID_CloakMaterial,
	CLSID_EnvMapMaterial,
	CLSID_BackdropMaterial,
	CLSID_StarsphereMaterial,
	CLSID_ShadowMaterial,
	CLSID_VisibleCounterMaterial,
};

// The shadow draw. The size, height and opacity of a shadow.
#define SHADOW_MAX_HEIGHT		50.0f	// no shadow for an object higher above the floor
#define SHADOW_ALPHA			0.6f	// the opacity of a shadow that does not fade
#define SHADOW_FADE_START		0.8f	// the opacity of a fading shadow on the floor
#define SHADOW_GROW_FACTOR		4.0f	// how much a growing shadow grows up to SHADOW_MAX_HEIGHT
#define SHADOW_GROW_BASE		0.8		// the scale of a growing shadow on the floor
#define SHADOW_DEFAULT_OFFSET	-0.1f	// a default box is moved along the object's z axis by this
#define SHADOW_DEFAULT_X		0.28f	// the default box: x and z extents round the object, its bottom
#define SHADOW_DEFAULT_Z		0.24f
#define SHADOW_DEFAULT_BOTTOM	0.05f

//--------------------------------------------------------------------------//
// The engine and the instance values (FLMaterials.h)
//--------------------------------------------------------------------------//

static IEngine* g_engine;

// The values set_value gave the instances.
static std::unordered_map<INSTANCE_INDEX, uintptr_t>& InstanceValues(void)
{
	static Immortal<std::unordered_map<INSTANCE_INDEX, uintptr_t>> values;
	return values.get();
}

IEngine* GetAppearanceEngine(void)
{
	return g_engine;
}

static bool GetInstanceValue(INSTANCE_INDEX instance, uintptr_t* value)
{
	if (instance == INVALID_INSTANCE_INDEX)
	{
		return false;
	}

	const auto it = InstanceValues().find(instance);
	if (it == InstanceValues().end())
	{
		return false;
	}

	*value = it->second;
	return true;
}

bool GetRootInstanceValue(INSTANCE_INDEX instance, uintptr_t* value)
{
	if (g_engine != nullptr)
	{
		instance = g_engine->get_instance_root(instance);
	}
	return GetInstanceValue(instance, value);
}

//--------------------------------------------------------------------------//
// FLAppearance
//--------------------------------------------------------------------------//

FLAppearance::~FLAppearance(void)
{
	for (IMaterial*& material : materials)
	{
		if (material != nullptr)
		{
			material->Release();
			material = nullptr;
		}
	}

	if (camera_proxy != nullptr)
	{
		camera_proxy->Release();
		camera_proxy = nullptr;
	}
}

/*
 * The engine is the component this one is aggregated into.
 */
GENRESULT FLAppearance::init(SYSCONSUMERDESC* desc)
{
	if (static_cast<IFLAppearance*>(this)->QueryInterface(IID_IEngine, (void**)&engine) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_IEngine, unable to continue.");
		return GR_GENERIC;
	}
	engine->Release();

	if ((system = desc->system) == nullptr)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_ISystem, unable to continue.");
		return GR_GENERIC;
	}

	return GR_OK;
}

/*
 * The override materials are made by the material library but not kept in
 * it: each is taken out of its global set again, so this component holds the
 * only reference.
 */
void FLAppearance::create_materials(IMaterialLibrary* material_library)
{
	for (int type = 0; type < APPEARANCE_MATERIAL_COUNT; type++)
	{
		const char* material_name = g_materialNames[type];

		materials[type] = nullptr;
		if (material_library->create_material(material_name, material_name, nullptr, &materials[type]) != GR_OK)
		{
			GENERAL_ERROR(TEMPSTR("FLMaterials: couldnt create override material %s", material_name));
		}
		else
		{
			CRCString crc_name = { material_name, DACOM_CRC::GetCRC32(material_name) };
			material_library->remove_material(0, &crc_name);
		}
	}

	// The HUD animations are on to begin with.
	const DWORD on = 1;
	material_library->define_global_option(GLOBAL_OPTION_HUD_ANIMATION, &on);
}

GENRESULT FLAppearance::Initialize(void)
{
	if (system == nullptr)
	{
		return GR_GENERIC;
	}

	COMPTR<IMaterialLibrary> material_library;
	if (system->QueryInterface(IID_IMaterialLibrary, material_library) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_IMaterialLibrary, unable to continue.");
		return GR_GENERIC;
	}

	if (system->QueryInterface(IID_IRenderPipeline8B, (void**)&render_pipeline) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_IRenderPipeline, unable to continue.");
		return GR_GENERIC;
	}
	render_pipeline->Release();

	if (system->QueryInterface(IID_IVertexBufferManager, (void**)&vbuffer_manager) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_IVertexBufferManager, unable to continue.");
		return GR_GENERIC;
	}
	vbuffer_manager->Release();

	if (system->QueryInterface(IID_ITextureLibraryA, (void**)&texture_library) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_ITextureLibrary, unable to continue.");
		return GR_GENERIC;
	}
	texture_library->Release();

	if (engine->QueryInterface(IID_IRenderer, (void**)&renderer) < GR_OK)
	{
		GENERAL_ERROR("FLAppearance: Initialize: Unable to acquire IID_IRenderer, unable to continue.");
		return GR_GENERIC;
	}
	renderer->Release();

	g_engine = engine;
	create_materials(material_library);

	camera_proxy = new DAComponent<FLCameraProxy>;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IEngineComponent
//--------------------------------------------------------------------------//

BOOL32 FLAppearance::create_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	return FALSE;
}

void FLAppearance::duplicate_archetype(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index)
{
}

void FLAppearance::destroy_archetype(ARCHETYPE_INDEX arch_index)
{
}

GENRESULT FLAppearance::query_archetype_interface(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif)
{
	return GR_GENERIC;
}

BOOL32 FLAppearance::create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index)
{
	return FALSE;
}

void FLAppearance::destroy_instance(INSTANCE_INDEX inst_index)
{
	restore(inst_index);
}

void FLAppearance::update_instance(INSTANCE_INDEX inst_index, SINGLE dt)
{
}

GENRESULT FLAppearance::query_instance_interface(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif)
{
	return GR_GENERIC;
}

void FLAppearance::update(SINGLE dt)
{
}

//--------------------------------------------------------------------------//
// IFLAppearance
//--------------------------------------------------------------------------//

GENRESULT FLAppearance::set_value(INSTANCE_INDEX instance, uintptr_t value)
{
	if (instance == INVALID_INSTANCE_INDEX)
	{
		return GR_GENERIC;
	}

	InstanceValues()[instance] = value;
	return GR_OK;
}

GENRESULT FLAppearance::get_value(INSTANCE_INDEX instance, uintptr_t* value)
{
	return GetInstanceValue(instance, value) ? GR_OK : GR_GENERIC;
}

GENRESULT FLAppearance::restore(INSTANCE_INDEX instance)
{
	if (instance == INVALID_INSTANCE_INDEX)
	{
		return GR_GENERIC;
	}

	InstanceValues().erase(instance);
	return GR_OK;
}

// Nothing draws the glare.
GENRESULT FLAppearance::set_glare_direction(const Vector& direction, const Vector& color)
{
	return GR_OK;
}

GENRESULT FLAppearance::set_glare(bool enable)
{
	return GR_OK;
}

GENRESULT FLAppearance::get_material(int type, IMaterial** material)
{
	if (type < 0 || type >= APPEARANCE_MATERIAL_COUNT)
	{
		*material = nullptr;
		return GR_GENERIC;
	}

	*material = materials[type];
	return (*material != nullptr) ? GR_OK : GR_GENERIC;
}

GENRESULT FLAppearance::render_backdrop(ICamera* camera, INSTANCE_INDEX instance)
{
	if (renderer != nullptr)
	{
		camera_proxy->begin(camera, true, false, render_pipeline);
		renderer->render_instance(camera_proxy, instance, 1.0f, 0, nullptr, materials[APPEARANCE_BACKDROP]);
		camera_proxy->end(render_pipeline);
	}
	return GR_OK;
}

GENRESULT FLAppearance::render_starsphere(ICamera* camera, INSTANCE_INDEX instance)
{
	if (renderer != nullptr)
	{
		ScopedRenderState ambient(render_pipeline, D3DRS_AMBIENT, 0xFFFFFFFF);

		camera_proxy->begin(camera, false, true, render_pipeline);
		renderer->render_instance(camera_proxy, instance, 1.0f, RF_SAME_LOD, nullptr, materials[APPEARANCE_STARSPHERE]);
		camera_proxy->end(render_pipeline);
	}
	return GR_OK;
}

GENRESULT FLAppearance::render_object_shadows(ICamera* camera, const AppearanceInstance* instances, int count, int unused)
{
	draw_shadows(camera, instances, count, true, false, true, true);
	return GR_OK;
}

GENRESULT FLAppearance::render_character_shadows(ICamera* camera, const AppearanceInstance* instances, int count, int unused)
{
	draw_shadows(camera, instances, count, false, true, false, false);
	return GR_OK;
}

GENRESULT FLAppearance::count_visible(ICamera* camera, INSTANCE_INDEX instance, U32* counts)
{
	IMaterial* material;
	if (get_material(APPEARANCE_VISIBLE_COUNTER, &material) >= GR_OK)
	{
		ResetVisibleCounts();
		renderer->render_instance(camera, instance, 1.0f, RF_SAME_LOD, nullptr, material);
		GetVisibleCounts(counts);
	}
	return GR_OK;
}

//--------------------------------------------------------------------------//
// The shadow draw
//--------------------------------------------------------------------------//

/*
 * A shadow is a quad of the shadow texture on the floor under the object (at
 * the floor's height, raised by the bottom of the box when lifted), turned
 * with the object's heading, twice the box's width and length times the
 * scale. An object more than SHADOW_MAX_HEIGHT above the floor has none. The
 * quads go into one triangle list. GR_GENERIC when the hardware has no depth
 * bias or the shadow texture is missing.
 */
GENRESULT FLAppearance::draw_shadows(ICamera* camera, const AppearanceInstance* instances, int count, bool use_bounds, bool lift, bool grow, bool fade)
{
	U32 supported = 0;
	render_pipeline->query_device_ability(RP_A_DEPTH_BIAS, &supported);
	if (!supported)
	{
		return GR_GENERIC;
	}

	if (count == 0)
	{
		return GR_OK;
	}

	ShadowTexture shadow;
	shadow.init(texture_library);
	if (shadow.texture == 0)
	{
		return GR_GENERIC;
	}

	MaterialState_SetRenderStates(render_pipeline, g_renderUnlitAlphaBlend);
	render_pipeline->set_modelview(camera->get_inverse_transform());

	ScopedRenderState zfunc(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
	ScopedRenderState cullmode(render_pipeline, D3DRS_CULLMODE, D3DCULL_NONE);
	ScopedRenderState zbias(render_pipeline, D3DRS_ZBIAS, 4);
	ScopedRenderState zwriteenable(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);

	render_pipeline->set_texture_stage_state(0, D3DTSS_TEXCOORDINDEX, 0);
	render_pipeline->set_texture_stage_texture(0, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(shadow.texture)));
	MaterialState_SetTextureStageStates(render_pipeline, 0, g_stageModulateCurrent);
	MaterialState_SetTextureStageStates(render_pipeline, 1, g_stageDisable);

	// Six vertices (two triangles) per quad.
	VertexBufferAcquire acquire;
	if (vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(D3DFVF_XYZ | D3DFVF_DIFFUSE | D3DFVF_TEX1), count * 6, &acquire) != GR_OK)
	{
		return GR_OK;
	}

	const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
	U8* position = static_cast<U8*>(acquire.lockptr);
	U8* diffuse = position + MaterialFVF_ColorOffset(acquire.vertex_format);
	U8* texcoord = position + MaterialFVF_TexCoordOffset(acquire.vertex_format);
	U32 num_written = 0;

	auto write = [&](float x, float y, float z, U32 color, float u, float v)
	{
		*reinterpret_cast<Vector*>(position) = Vector(x, y, z);
		*reinterpret_cast<U32*>(diffuse) = color;
		reinterpret_cast<float*>(texcoord)[0] = u;
		reinterpret_cast<float*>(texcoord)[1] = v;
		position += vertex_size;
		diffuse += vertex_size;
		texcoord += vertex_size;
		num_written++;
	};

	for (int i = 0; i < count; i++)
	{
		const Transform& transform = engine->get_transform(instances[i].instance);
		Vector center = transform.translation;

		// The box: max x, min x, max y, min y, max z, min z.
		float box[6];
		const ARCHETYPE_INDEX archetype = engine->get_instance_archetype(instances[i].instance);
		engine->release_archetype(archetype);
		if (!use_bounds || archetype == INVALID_ARCHETYPE_INDEX || !renderer->get_archetype_bounding_box(archetype, 1.0f, box))
		{
			box[0] = SHADOW_DEFAULT_X;
			box[1] = -SHADOW_DEFAULT_X;
			box[2] = 0.0f;
			box[3] = SHADOW_DEFAULT_BOTTOM;
			box[4] = SHADOW_DEFAULT_Z;
			box[5] = -SHADOW_DEFAULT_Z;
			center += transform.get_k() * SHADOW_DEFAULT_OFFSET;
		}

		float height = instances[i].floor_height;
		if (lift)
		{
			height += box[3];
		}

		float depth = center.y - height;
		if (depth < 0.0f)
		{
			depth = 0.0f;
		}
		if (depth > SHADOW_MAX_HEIGHT)
		{
			continue;
		}

		const float t = depth / SHADOW_MAX_HEIGHT;
		const float scale = grow ? static_cast<float>(t * t * SHADOW_GROW_FACTOR + SHADOW_GROW_BASE) : 1.0f;

		float alpha = SHADOW_ALPHA;
		if (fade)
		{
			alpha = SHADOW_FADE_START - t;
			if (alpha < 0.0f)
			{
				continue;
			}
			if (alpha > 1.0f)
			{
				alpha = 1.0f;
			}
		}
		if (!(alpha > 0.0f))
		{
			continue;
		}

		const U32 color = D3DCOLOR_ARGB(static_cast<int>(alpha * alpha * 255.0f), 255, 255, 255);

		const Vector k = transform.get_k();
		const double angle = atan2(k.x, k.z);
		const float s = static_cast<float>(sin(angle) * scale);
		const float c = static_cast<float>(cos(angle) * scale);

		const float width = box[0] - box[1];
		const float length = box[4] - box[5];
		const float cx = center.x + static_cast<float>(0.5 * width + box[1]);
		const float cz = center.z + static_cast<float>(length * 0.5 + box[5]);
		const float wc = width * c;
		const float ws = width * s;
		const float lc = length * c;
		const float ls = length * s;

		// The corners, and the first and the third again to close the quad.
		const Vector corners[4] =
		{
			Vector(cx - wc + ls, height, cz + (ws + lc)),
			Vector(cx - wc - ls, height, (cz + ws) - lc),
			Vector(cx + wc - ls, height, (cz - ws) - lc),
			Vector(cx + wc + ls, height, (cz - ws) + lc),
		};
		static const float corner_uv[4][2] = { { 0.0f, 0.0f }, { 0.0f, 1.0f }, { 1.0f, 1.0f }, { 1.0f, 0.0f } };

		for (int corner : { 0, 1, 2, 3, 0, 2 })
		{
			write(corners[corner].x, corners[corner].y, corners[corner].z, color, corner_uv[corner][0], corner_uv[corner][1]);
		}
	}

	vbuffer_manager->release_vertex_buffer(&acquire);

	if (num_written > 0)
	{
		render_pipeline->draw_primitive_vb(D3DPT_TRIANGLELIST, acquire.vertex_buffer, acquire.lock_offset, num_written, 0);
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* g_appearanceFactory = nullptr;

extern "C"
{
	/*
	 * Registers the FLAppearance component factory with the component manager.
	 */
	void Register_FLAppearance()
	{
		g_appearanceFactory = RegisterComponentFactory<DAComponentAggregate<FLAppearance>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_FLAppearance, DACOM_NORMAL_PRIORITY);
	}

	/*
	 * Unregisters the FLAppearance component factory.
	 */
	void Shutdown_FLAppearance()
	{
		if (g_appearanceFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_appearanceFactory, CLSID_FLAppearance);
			g_appearanceFactory = nullptr;
		}
	}
}
