#include <DACOM.h>
#include "Material.h"
#include "AtmosphereMaterial.h"

#include <MaterialLibrary.h>				// IsMaterialGlobalOptionSet
#include <x86math/3dMath.h>					// I3DMathEngine, Transform, Vector
#include <Core/TempStr.h>					// TEMPSTR

/*
 * AtmosphereMaterial.cpp
 *
 * shading.dll - the DACOM "AtmosphereMaterial" component.
 */

enum
{
	OPTION_AMBIENT_COLOR,
	OPTION_DIFFUSE_COLOR,
	OPTION_TEXTURE_NAME,
	OPTION_TEXTURE_WRAP_MODE,
	OPTION_TEXTURE_ADDRESS_U,
	OPTION_TEXTURE_ADDRESS_V,
	OPTION_FADE,
	OPTION_ALPHA,
	OPTION_SCALE,

	NUM_OPTIONS
};

// Stands in for a distance or a thickness that is not positive.
#define ATMOSPHERE_EPSILON			1.0e-7f

// Option defaults. The diffuse colour may be overbright and the three scalars
// take any value.
static const float g_alphaDefault = 0.75f;
static const float g_scaleDefault = 1.025f;

/*
 * MaterialContext::unknown20 is a component, by the look of the call the
 * engine that owns the instance being drawn, with MaterialContext::inst_index
 * that instance's index. There is no header for it, so the one method used
 * here is called through the vtable: slot 34, which in engbase.dll's IEngine
 * returns the bounding sphere of an instance. The radius and the centre are
 * left alone when the context has no such component.
 */
#define ENGINE_SLOT_GET_INSTANCE_BOUNDING_SPHERE	34

typedef void (DACOM_API* EngineGetInstanceBoundingSphere)(void* engine, intptr_t instance, U32 flags, float* out_radius, Vector* out_center);

static void GetInstanceBoundingSphere(const MaterialContext* context, float* out_radius, Vector* out_center)
{
	void* engine = reinterpret_cast<void*>(context->unknown20);
	if (engine != nullptr)
	{
		void** vtable = *static_cast<void***>(engine);
		reinterpret_cast<EngineGetInstanceBoundingSphere>(vtable[ENGINE_SLOT_GET_INSTANCE_BOUNDING_SPHERE])(engine, context->inst_index, 0, out_radius, out_center);
	}
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

GENRESULT AtmosphereMaterial::init(AGGDESC* desc)
{
	enabled = true;
	return GR_OK;
}

U32 AtmosphereMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_AMBIENT_COLOR],		MOV_FLOAT3, 0, "Ac", "Ambient Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],		MOV_FLOAT3, 0, "Dc", "Diffuse Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionColorMax);
		MaterialOption_Set(&options[OPTION_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Fade 1D Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Fade 1D Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Fade 1D Texture U Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Fade 1D Texture V Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_FADE],				MOV_FLOAT, 0, "Fade", "Fade Off",	g_materialOptionOne, g_materialOptionFloatMin, g_materialOptionFloatMax);
		MaterialOption_Set(&options[OPTION_ALPHA],				MOV_FLOAT, 0, "Alpha", "Alpha",		&g_alphaDefault, g_materialOptionFloatMin, g_materialOptionFloatMax);
		MaterialOption_Set(&options[OPTION_SCALE],				MOV_FLOAT, 0, "Scale", "Scale",		&g_scaleDefault, g_materialOptionFloatMin, g_materialOptionFloatMax);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* AtmosphereMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_AMBIENT_COLOR:		return &d3d_material.Ambient;
	case OPTION_DIFFUSE_COLOR:		return &d3d_material.Diffuse;
	case OPTION_TEXTURE_NAME:		return &textures[0].name;
	case OPTION_TEXTURE_WRAP_MODE:	return &textures[0].wrap_mode;
	case OPTION_TEXTURE_ADDRESS_U:	return &textures[0].address_u;
	case OPTION_TEXTURE_ADDRESS_V:	return &textures[0].address_v;
	case OPTION_FADE:				return &fade;
	case OPTION_ALPHA:				return &alpha;
	case OPTION_SCALE:				return &scale;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* AtmosphereMaterial::get_type_name(void)
{
	return CLSID_AtmosphereMaterial;
}

// Always translucent, whatever the alpha of the fade texture.
GENRESULT AtmosphereMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_UNKNOWN_80 | IMF_APPLY_PER_PRIMITIVE | IMF_TRANSLUCENT;
	return GR_OK;
}

/*
 * The render state is verified as if the material were turned on, whatever
 * the global option says at the moment.
 */
GENRESULT AtmosphereMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	verify_textures();

	const bool was_enabled = enabled;
	enabled = true;
	apply(nullptr);
	enabled = was_enabled;

	const GENRESULT result = render_pipeline->verify_state();
	if (result != GR_OK)
	{
		GENERAL_NOTICE(TEMPSTR("failed to verify %s", name));
	}

	unapply(nullptr);
	return result;
}

GENRESULT AtmosphereMaterial::update(float dt)
{
	IMaterialImpl::update(dt);

	enabled = IsMaterialGlobalOptionSet(GLOBAL_OPTION_ATMOSPHERE);
	return GR_OK;
}

/*
 * Per-vertex colour is not turned on here, although unapply and render turn
 * it off.
 */
GENRESULT AtmosphereMaterial::apply(MaterialContext* context)
{
	if (enabled)
	{
		render_pipeline->set_material(&d3d_material);

		set_stage_texture(0, textures[0]);
		set_texture_stage_states(0, g_stageModulate);
		set_texture_stage_states(1, g_stageDisable);

		set_render_states(g_renderAlphaBlend);
	}

	return GR_OK;
}

/*
 * The vertices are copied into an acquired vertex buffer and their first
 * texture coordinate set is replaced with coordinates into the fade texture.
 * With E the unit direction from the object's origin to the eye and N a
 * vertex normal (both in object space):
 *
 *   u = (N.E - limb) / (1 - limb) * Fade * distance_fade, zero where N.E < limb
 *   v = 1 - Alpha, scaled by 2 * distance_fade once that drops below a half
 *
 * limb is radius / distance, the value of N.E on the silhouette of a sphere of
 * the instance's bounding radius, and distance_fade falls from one to zero as
 * the eye comes down to that sphere.
 *
 * The copy is drawn with the object transform scaled by Scale, depth tested
 * but not depth written. The scaled transform is left set in the pipeline.
 */
GENRESULT AtmosphereMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (!enabled)
	{
		return GR_OK;
	}

	VertexBufferAcquire acquire;
	const GENRESULT result = vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(context->vertices->vertex_format), num_vertices, &acquire);
	if (result < GR_OK)
	{
		return result;
	}

	// The copy is addressed by absolute vertex number, hence the bias.
	const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
	vbuffer_manager->copy_vertex_data(static_cast<U8*>(acquire.lockptr) - start_vertex * vertex_size, acquire.vertex_format, context->vertices, start_vertex, num_vertices);

	// The texture coordinates follow the position, normal and colours.
	U8* texcoords = static_cast<U8*>(acquire.lockptr) + (vertex_size - MaterialFVF_SizeOfTexCoords(acquire.vertex_format));

	I3DMathEngine* math = GetMathEngine();

	// The object transform with a uniform scale applied first.
	Transform scale_transform;
	scale_transform.d[0][0] = scale;
	scale_transform.d[1][1] = scale;
	scale_transform.d[2][2] = scale;

	Transform scaled_object_to_world(false);
	math->mul(scaled_object_to_world, *context->object_to_world, scale_transform);

	U32 viewspace_lights = TRUE;
	render_pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace_lights);
	if (viewspace_lights != 0)
	{
		Transform scaled_object_to_view(false);
		math->mul(scaled_object_to_view, *context->world_to_view, scaled_object_to_world);
		render_pipeline->set_modelview(scaled_object_to_view);
	}
	else
	{
		render_pipeline->set_world(scaled_object_to_world);
	}

	// The centre of the bounding sphere is fetched but not used.
	Vector center(0.0f, 0.0f, 0.0f);
	float radius = 1.0f;
	GetInstanceBoundingSphere(context, &radius, &center);

	const float inner_radius = radius / scale;

	// The eye in object space: the view-space origin taken back through the
	// unscaled object transform.
	Transform object_to_view(false);
	math->mul(object_to_view, *context->world_to_view, *context->object_to_world);

	Vector eye;
	math->inverse_transform(eye, object_to_view, Vector(0.0f, 0.0f, 0.0f));

	float distance = eye.magnitude();
	if (distance <= 0.0f)
	{
		distance = ATMOSPHERE_EPSILON;
	}

	const float inv_distance = 1.0f / distance;
	eye *= inv_distance;	// from here on the unit direction to the eye

	const float limb = inv_distance * radius;

	// Thickness of the shell: radius - inner_radius.
	float thickness = (scale - 1.0f) * inner_radius;
	if (thickness <= 0.0f)
	{
		thickness = ATMOSPHERE_EPSILON;
	}

	// One far away, zero with the eye on the bounding sphere.
	const float altitude = distance - radius;
	const float ratio = altitude / (thickness + altitude);
	const float distance_fade = ratio * ratio * ratio;

	float v = 1.0f - alpha;
	if (distance_fade < 0.5f)
	{
		v *= 2.0f * distance_fade;
	}

	// As shipped: indexed vertex descriptions keep the coordinates they were
	// copied with, and the normals are read as a packed array of Vectors
	// (Ns.stride is not used).
	const VertexBufferDesc* vertices = context->vertices;
	if ((vertices->flags & VBD_F_INDEXED) == 0)
	{
		const Vector* normals = static_cast<const Vector*>(vertices->Ns.data) + start_vertex;

		for (U32 i = 0; i < num_vertices; i++, texcoords += vertex_size)
		{
			float* uv = reinterpret_cast<float*>(texcoords);
			const Vector& normal = normals[i];

			uv[1] = v;

			const float facing = eye.z * normal.z + eye.y * normal.y + eye.x * normal.x;
			if (facing < limb)
			{
				uv[0] = 0.0f;
			}
			else
			{
				uv[0] = (facing - limb) / (1.0f - limb) * fade * distance_fade;
			}
		}
	}

	vbuffer_manager->release_vertex_buffer(&acquire);

	{
		ScopedRenderState z_func(render_pipeline, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		ScopedRenderState z_write(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);

		// As shipped: the result of the draw is not returned.
		render_pipeline->draw_indexed_primitive_vb(type, acquire.vertex_buffer, acquire.lock_offset, num_vertices, context->indices + start_index, num_indices, 0);
	}

	set_render_states(g_renderNoColorVertex);
	return GR_OK;
}

DECLARE_MATERIAL( AtmosphereMaterial, IS_AGGREGATE );
