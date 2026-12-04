#include <DACOM.h>
#include "Material.h"
#include "SinglePassMaterial.h"

/*
 * SinglePassMaterial.cpp
 *
 * shading.dll - the DACOM "SinglePassMaterial" component.
 */

enum
{
	OPTION_AMBIENT_COLOR,
	OPTION_DIFFUSE_COLOR,
	OPTION_EMISSIVE_COLOR,
	OPTION_SPECULAR_COLOR,
	OPTION_SPECULAR_POWER,
	OPTION_OPACITY,
	OPTION_TEXTURE_NAME,
	OPTION_TEXTURE_WRAP_MODE,
	OPTION_TEXTURE_ADDRESS_U,
	OPTION_TEXTURE_ADDRESS_V,

	NUM_OPTIONS
};

SinglePassMaterial::SinglePassMaterial() :
	animation(nullptr)
{
}

SinglePassMaterial::~SinglePassMaterial()
{
	if (animation != nullptr)
	{
		animation->Release();
		animation = nullptr;
	}
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 SinglePassMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_OPTIONS> table;

	if (!table.initialized())
	{
		MATERIAL_OPTION* options = table.options;

		MaterialOption_Set(&options[OPTION_AMBIENT_COLOR],		MOV_FLOAT3, 0, "Ac", "Ambient Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_DIFFUSE_COLOR],		MOV_FLOAT3, 0, "Dc", "Diffuse Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_EMISSIVE_COLOR],		MOV_FLOAT3, 0, "Ec", "Emissive Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_SPECULAR_COLOR],		MOV_FLOAT3, 0, "Sc", "Specular Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_SPECULAR_POWER],		MOV_FLOAT, 0, "Sp", "Specular Power",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_OPACITY],			MOV_FLOAT, 0, "Oc", "Opacity ",		g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
		MaterialOption_Set(&options[OPTION_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Texture U Address Mode", nullptr, nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Texture V Address Mode", nullptr, nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_OPTIONS;
}

void* SinglePassMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case OPTION_AMBIENT_COLOR:		return &d3d_material.Ambient;
	case OPTION_DIFFUSE_COLOR:		return &d3d_material.Diffuse;
	case OPTION_EMISSIVE_COLOR:		return &d3d_material.Emissive;
	case OPTION_SPECULAR_COLOR:		return &d3d_material.Specular;
	case OPTION_SPECULAR_POWER:		return &d3d_material.Power;
	case OPTION_OPACITY:			return &d3d_material.Diffuse.a;
	case OPTION_TEXTURE_NAME:		return &textures[0].name;
	case OPTION_TEXTURE_WRAP_MODE:	return &textures[0].wrap_mode;
	case OPTION_TEXTURE_ADDRESS_U:	return &textures[0].address_u;
	case OPTION_TEXTURE_ADDRESS_V:	return &textures[0].address_v;
	}

	return nullptr;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

const char* SinglePassMaterial::get_type_name(void)
{
	return CLSID_SinglePassMaterial;
}

GENRESULT SinglePassMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * Besides the usual texture / state check this (re)starts the material
 * animation named after the material, if the animation library has one.
 */
GENRESULT SinglePassMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	IMatAnimLibrary* animation_library = nullptr;
	if (render_pipeline->QueryInterface(IID_IMatAnimLibrary, (void**)&animation_library) >= GR_OK)
	{
		CRCString crc_name = { name, DACOM_CRC::GetCRC32(name) };

		if (animation != nullptr)
		{
			animation->Release();
			animation = nullptr;
		}

		animation_library->create_instance(MAT_ANIM_ALL_LIBRARIES, &crc_name, &animation);
	}

	verify_textures();

	apply(nullptr);
	const GENRESULT result = render_pipeline->verify_state();
	unapply(nullptr);

	if (animation_library != nullptr)
	{
		animation_library->Release();
	}

	return result;
}

GENRESULT SinglePassMaterial::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);

	set_render_states(alpha_blend ? g_renderAlphaBlend : g_renderOpaque);

	float transform[16];
	if (animation != nullptr && animation->get_transform(transform))
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_COUNT2);
		render_pipeline->set_texture_stage_transform(0, *reinterpret_cast<const Matrix4*>(transform));
	}

	return GR_OK;
}

GENRESULT SinglePassMaterial::unapply(MaterialContext* context)
{
	if (animation != nullptr)
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	}

	set_color_vertex(context, FALSE);
	return GR_OK;
}

GENRESULT SinglePassMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return draw_alpha_tested(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

DECLARE_MATERIAL( SinglePassMaterial, IS_AGGREGATE);

#define CLSID_DcDtMaterial "DcDt"
DECLARE_MATERIAL_WITH_IMPL( DcDtMaterial, SinglePassMaterial, IS_AGGREGATE);

#define CLSID_DcDtEcMaterial "DcDtEc"
DECLARE_MATERIAL_WITH_IMPL( DcDtEcMaterial, SinglePassMaterial, IS_AGGREGATE);

#define CLSID_DcDtOcOtMaterial "DcDtOcOt"
DECLARE_MATERIAL_WITH_IMPL( DcDtOcOtMaterial, SinglePassMaterial, IS_AGGREGATE);

#define CLSID_DcDtEcOcOtMaterial "DcDtEcOcOt"
DECLARE_MATERIAL_WITH_IMPL( DcDtEcOcOtMaterial, SinglePassMaterial, IS_AGGREGATE);
