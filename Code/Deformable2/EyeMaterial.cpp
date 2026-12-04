#include <DACOM.h>

#include "Deformable2.h"
#include "EyeMaterial.h"
#include "Skeleton.h"
#include "DeformablePartArchetype.h"

#include <Shading/Material.h>		// DECLARE_MATERIAL
#include <x86math/Matrix4.h>

/*
 * EyeMaterial.cpp
 *
 * deformable2.dll - the DACOM "EyeMaterial" component.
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

// How far the UV bone of a face group moves its texture coordinates. Returns
// false when they stay where they are.
static bool get_uv_offset(const DfmUVBoneContext* uv, float* du, float* dv)
{
	// where the bone looks, seen from its parent
	const BoneInstance* bone = uv->bone;
	Vector look(bone->transform.d[0][2], bone->transform.d[1][2], bone->transform.d[2][2]);

	INSTANCE_INDEX parent = ENG->get_instance_parent(bone->index);
	if (parent != INVALID_INSTANCE_INDEX)
	{
		look = look * ENG->get_orientation(parent);
	}

	return uv->uv_bone->get_uv_offset(look, du, dv);
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

U32 EyeMaterial::get_material_options(MATERIAL_OPTION** out_options)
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
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Texture U Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
		MaterialOption_Set(&options[OPTION_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Texture V Address Mode", MATERIAL_OPTION_U32(MATERIAL_ADDRESS_CLAMP), nullptr, nullptr);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}

	return NUM_OPTIONS;
}

void* EyeMaterial::get_material_option_ptr(U32 option_index)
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

const char* EyeMaterial::get_type_name(void)
{
	return CLSID_EyeMaterial;
}

GENRESULT EyeMaterial::get_flags(U32* out_flags)
{
	*out_flags = (alpha_blend ? IMF_TRANSLUCENT : 0) | IMF_UNKNOWN_08;
	return GR_OK;
}

/*
 * The face groups of a skinned mesh that a UV bone drives hand that bone over
 * in the context (see DeformablePartArchetype::render): the texture is moved
 * by how far the bone looks away from straight ahead.
 */
GENRESULT EyeMaterial::apply(MaterialContext* context)
{
	IMaterialImpl::apply(context);

	set_stage_texture(0, textures[0]);
	set_texture_stage_states(0, g_stageModulate);
	set_texture_stage_states(1, g_stageDisable);
	set_render_states(alpha_blend ? g_renderAlphaBlend : g_renderOpaque);

	if (context != nullptr)
	{
		DfmUVBoneContext* uv = reinterpret_cast<DfmUVBoneContext*>(context->unknown20);
		if (uv != nullptr && uv->uv_bone != nullptr)
		{
			float du, dv;
			if (get_uv_offset(uv, &du, &dv))
			{
				Matrix4 offset;
				offset.set_identity();
				offset.d[0][2] = du;
				offset.d[1][2] = dv;

				render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_COUNT2);
				render_pipeline->set_texture_stage_transform(0, offset);

				uv->num_rendered++;
			}
		}
	}

	return GR_OK;
}

GENRESULT EyeMaterial::unapply(MaterialContext* context)
{
	if (context != nullptr)
	{
		render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
		set_color_vertex(context, FALSE);
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

DECLARE_MATERIAL( EyeMaterial, IS_AGGREGATE);

void RegisterEyeMaterial(IMaterialLibrary* matlib)
{
	Register_EyeMaterial();

	matlib->add_material_map(IML_MAP_NAME, EYE_MATERIAL_MAP_PATTERN, CLSID_EyeMaterial);
}
