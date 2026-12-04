#include <DACOM.h>
#include <bit>
#include <math.h>

#include <Shading/Material.h>		// DECLARE_MATERIAL
#include <x86math/3dMath.h>

#include "NomadMaterial.h"

/*
 * NomadMaterial.cpp
 *
 * flmaterials.dll - the DACOM "NomadMaterial" and "NomadMaterialNoBendy"
 * components.
 */

enum
{
	OPTION_DIFFUSE_COLOR,
	OPTION_DIFFUSE_NAME,
	OPTION_DIFFUSE_WRAP_MODE,
	OPTION_DIFFUSE_ADDRESS_U,
	OPTION_DIFFUSE_ADDRESS_V,
	OPTION_NOMAD_NAME,
	OPTION_NOMAD_WRAP_MODE,
	OPTION_NOMAD_ADDRESS_U,
	OPTION_NOMAD_ADDRESS_V,

	NUM_OPTIONS
};

// The default Nomad texture.
#define NOMAD_TEXTURE_DEFAULT	"NomadRGB1_NomadAlpha1"

// The RGB of the vertices when the Nomad texture is left out, with and
// without the diffuse texture.
#define NOMAD_TINT_TEXTURED		0x0AFFE6
#define NOMAD_TINT_UNTEXTURED	0x0AEAF5

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 NomadMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],		MOV_FLOAT3, 0, "Dc", "Diffuse Color", g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_DIFFUSE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Diffuse Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Diffuse Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Diffuse U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_DIFFUSE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Diffuse V Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_NOMAD_NAME],			MOV_TEXTURE_NAME, 0, "nt_name", "NomadTexture Name", NOMAD_TEXTURE_DEFAULT, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_NOMAD_WRAP_MODE],	MOV_WRAP_MODE, 0, "nt_flags", "NomadTexture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT + 1), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_NOMAD_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "nt_flags", "NomadTexture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_NOMAD_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "nt_flags", "NomadTexture V Address Mode", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* NomadMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_DIFFUSE_COLOR:		return diffuse_color;
	case OPTION_DIFFUSE_NAME:		return &textures[0].name;
	case OPTION_DIFFUSE_WRAP_MODE:	return &textures[0].wrap_mode;
	case OPTION_DIFFUSE_ADDRESS_U:	return &textures[0].address_u;
	case OPTION_DIFFUSE_ADDRESS_V:	return &textures[0].address_v;
	case OPTION_NOMAD_NAME:			return &textures[1].name;
	case OPTION_NOMAD_WRAP_MODE:	return &textures[1].wrap_mode;
	case OPTION_NOMAD_ADDRESS_U:	return &textures[1].address_u;
	case OPTION_NOMAD_ADDRESS_V:	return &textures[1].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* NomadMaterial::get_type_name(void)
{
	return CLSID_NomadMaterial;
}

GENRESULT NomadMaterial::get_flags(U32* out_flags)
{
	*out_flags = IMF_TRANSLUCENT | IMF_APPLY_PER_PRIMITIVE | IMF_UNKNOWN_80;
	return GR_OK;
}

GENRESULT NomadMaterial::update(float dt)
{
	time += dt;
	return IMaterialImpl::update(dt);
}

// The Nomad texture is kept when the render pipeline accepts the states with
// it.
GENRESULT NomadMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	verify_textures();

	nomad_texture = true;
	GENRESULT result = apply(nullptr);
	if (result >= GR_OK)
	{
		result = render_pipeline->verify_state();
	}
	nomad_texture = (result >= GR_OK);

	if (!nomad_texture)
	{
		apply(nullptr);
		result = render_pipeline->verify_state();
	}

	unapply(nullptr);
	return result;
}

GENRESULT NomadMaterial::apply(MaterialContext* context)
{
	set_render_states(g_renderUnlitAlphaBlend);
	render_pipeline->set_render_state(D3DRS_COLORVERTEX, TRUE);

	num_stages = 0;

	set_stage_texture(num_stages, textures[0]);
	set_texture_stage_states(num_stages, g_stageModulate);
	num_stages++;

	if (nomad_texture)
	{
		// Added to the diffuse texture; the alphas multiplied.
		set_stage_texture(num_stages, textures[1]);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_COLOROP, D3DTOP_ADD);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_COLORARG1, D3DTA_TEXTURE);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_COLORARG2, D3DTA_CURRENT);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_ALPHAOP, D3DTOP_MODULATE);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
		render_pipeline->set_texture_stage_state(num_stages, D3DTSS_ALPHAARG2, D3DTA_CURRENT);
		num_stages++;
	}

	set_texture_stage_states(num_stages, g_stageDisable);

	return GR_OK;
}

GENRESULT NomadMaterial::unapply(MaterialContext* context)
{
	render_pipeline->set_render_state(D3DRS_COLORVERTEX, FALSE);
	return GR_OK;
}

/*
 * The fade value runs from 1 (seen) to 0 (gone) and is eased (smoothstep) into
 * the alpha of the vertex colour. Without the Nomad texture the alpha is
 * halved and v stays at 1.
 */
void NomadMaterial::get_fade(MaterialContext* context, U32* out_color, float* out_scroll)
{
	float fade = 1.0f;

	uintptr_t value;
	if (context != nullptr && GetRootInstanceValue(context->inst_index, &value))
	{
		fade = std::bit_cast<float>(static_cast<U32>(value));
	}

	const float t = 1.0f - fade;
	float eased;
	if (t < 0.0f)
	{
		eased = 0.0f;
	}
	else if (t >= 1.0f)
	{
		eased = 1.0f;
	}
	else
	{
		eased = (3.0f - (t + t)) * t * t;
	}

	float alpha = 1.0f - eased;

	if (nomad_texture)
	{
		*out_color = (static_cast<U32>(static_cast<int>(alpha * 255.0f)) << 24) | 0xFFFFFF;
		*out_scroll = 1.0f - static_cast<float>(fmod(time, NOMAD_SCROLL_PERIOD)) / NOMAD_SCROLL_PERIOD;
	}
	else
	{
		alpha *= 0.5f;
		*out_color = (static_cast<U32>(static_cast<int>(alpha * 255.0f)) << 24) | (num_stages > 0 ? NOMAD_TINT_TEXTURED : NOMAD_TINT_UNTEXTURED);
		*out_scroll = 1.0f;
	}
}

/*
 * The vertices are copied into an acquired vertex buffer: the positions, the
 * colour of the fade and one texture coordinate set per stage - the diffuse
 * texture's own (only with the Nomad texture) and the generated one for the
 * last stage.
 */
GENRESULT NomadMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	U32 color;
	float scroll;
	get_fade(context, &color, &scroll);

	U32 fvf = D3DFVF_XYZ | D3DFVF_DIFFUSE;
	if (num_stages > 1)
	{
		fvf |= D3DFVF_TEX2;
	}
	else if (num_stages > 0)
	{
		fvf |= D3DFVF_TEX1;
	}

	VertexBufferAcquire acquire;
	if (vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(fvf), num_vertices, &acquire) < GR_OK)
	{
		return GR_GENERIC;
	}

	const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
	U8* const dst = static_cast<U8*>(acquire.lockptr);
	U8* const dst_colors = dst + MaterialFVF_ColorOffset(acquire.vertex_format);
	U8* const dst_texcoords = dst + MaterialFVF_TexCoordOffset(acquire.vertex_format);

	// The view direction in the object's frame.
	const Transform modelview = *context->world_to_view * *context->object_to_world;
	const Vector direction = modelview.inverse_rotate(Vector(0.0f, 0.0f, -1.0f));

	const VertexBufferDesc* vertices = context->vertices;
	const bool indexed = (vertices->flags & VBD_F_INDEXED) != 0;
	const U32 source_size = MaterialFVF_SizeOf(vertices->vertex_format);

	// Where an item of a source vertex is: through its index, or interleaved
	// (every item steps by the source vertex).
	auto source_item = [&](const VertexBufferItemDesc& item, U32 i) -> const U8*
	{
		const U32 vertex = start_vertex + i;
		if (indexed)
		{
			return static_cast<const U8*>(item.data) + item.stride * item.indices[vertex];
		}
		return static_cast<const U8*>(item.data) + vertex * source_size;
	};

	for (U32 i = 0; i < num_vertices; i++)
	{
		const Vector& normal = *reinterpret_cast<const Vector*>(source_item(vertices->Ns, i));

		*reinterpret_cast<Vector*>(dst + i * vertex_size) = *reinterpret_cast<const Vector*>(source_item(vertices->Ps, i));
		*reinterpret_cast<U32*>(dst_colors + i * vertex_size) = color;

		const float u = (normal.x * direction.x + normal.y * direction.y + normal.z * direction.z + 1.0f) * 0.5f;

		float* texcoords = reinterpret_cast<float*>(dst_texcoords + i * vertex_size);
		if (num_stages > 1)
		{
			const float* texcoord = reinterpret_cast<const float*>(source_item(vertices->MCs[0], i));
			texcoords[0] = texcoord[0];
			texcoords[1] = texcoord[1];
		}
		if (num_stages > 0)
		{
			// The last stage's set.
			texcoords[2 * (num_stages - 1)] = u;
			texcoords[2 * (num_stages - 1) + 1] = scroll;
		}
	}

	vbuffer_manager->release_vertex_buffer(&acquire);

	ScopedRenderState zwriteenable(render_pipeline, D3DRS_ZWRITEENABLE, FALSE);
	ScopedRenderState cullmode(render_pipeline, D3DRS_CULLMODE, D3DCULL_NONE);

	render_pipeline->draw_indexed_primitive_vb(type, acquire.vertex_buffer, acquire.lock_offset, num_vertices, context->indices + start_index, num_indices, 0);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( NomadMaterial, IS_AGGREGATE );
DECLARE_MATERIAL_WITH_IMPL( NomadMaterialNoBendy, NomadMaterial, IS_AGGREGATE );
