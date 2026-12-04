#include <DACOM.h>

#include "StandardMaterial.h"

/*
 * StandardMaterial.cpp
 *
 * flmaterials.dll - the option table most of the materials share.
 */

void SetStandardOptions(MATERIAL_OPTION* options, U32 ambient_type)
{
	MaterialOption_Set(&options[STANDARD_OPTION_AMBIENT_COLOR],		ambient_type, 0, "Ac", "Ambient Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_DIFFUSE_COLOR],		MOV_FLOAT3, 0, "Dc", "Diffuse Color",	g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_EMISSIVE_COLOR],		MOV_FLOAT3, 0, "Ec", "Emissive Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_SPECULAR_COLOR],		MOV_FLOAT3, 0, "Sc", "Specular Color",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_SPECULAR_POWER],		MOV_FLOAT, 0, "Sp", "Specular Power",	g_materialOptionZero, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_OPACITY],			MOV_FLOAT, 0, "Oc", "Opacity ",		g_materialOptionOne, g_materialOptionZero, g_materialOptionOne);
	MaterialOption_Set(&options[STANDARD_OPTION_TEXTURE_NAME],		MOV_TEXTURE_NAME, 0, "Dt_name", "Texture Name", MATERIAL_TEXTURE_NONE, nullptr, nullptr);
	MaterialOption_Set(&options[STANDARD_OPTION_TEXTURE_WRAP_MODE],	MOV_WRAP_MODE, 0, "Dt_flags", "Texture Wrap Mode", MATERIAL_OPTION_U32(MATERIAL_WRAP_MODE_DEFAULT), nullptr, nullptr);
	MaterialOption_Set(&options[STANDARD_OPTION_TEXTURE_ADDRESS_U],	MOV_ADDRESS_MODE, MOF_ADDRESS_U, "Dt_flags", "Texture U Address Mode", nullptr, nullptr, nullptr);
	MaterialOption_Set(&options[STANDARD_OPTION_TEXTURE_ADDRESS_V],	MOV_ADDRESS_MODE, MOF_ADDRESS_V, "Dt_flags", "Texture V Address Mode", nullptr, nullptr, nullptr);
}

U32 StandardMaterial::get_material_options(MATERIAL_OPTION** out_options)
{
	static MaterialOptionTable<NUM_STANDARD_OPTIONS> table;

	if (!table.initialized())
	{
		SetStandardOptions(table.options, MOV_FLOAT3);
	}

	if (out_options != nullptr)
	{
		*out_options = table.options;
	}
	return NUM_STANDARD_OPTIONS;
}

void* StandardMaterial::get_material_option_ptr(U32 option_index)
{
	switch (option_index)
	{
	case STANDARD_OPTION_AMBIENT_COLOR:		return &d3d_material.Ambient;
	case STANDARD_OPTION_DIFFUSE_COLOR:		return &d3d_material.Diffuse;
	case STANDARD_OPTION_EMISSIVE_COLOR:		return &d3d_material.Emissive;
	case STANDARD_OPTION_SPECULAR_COLOR:		return &d3d_material.Specular;
	case STANDARD_OPTION_SPECULAR_POWER:		return &d3d_material.Power;
	case STANDARD_OPTION_OPACITY:			return &d3d_material.Diffuse.a;
	case STANDARD_OPTION_TEXTURE_NAME:		return &textures[0].name;
	case STANDARD_OPTION_TEXTURE_WRAP_MODE:	return &textures[0].wrap_mode;
	case STANDARD_OPTION_TEXTURE_ADDRESS_U:	return &textures[0].address_u;
	case STANDARD_OPTION_TEXTURE_ADDRESS_V:	return &textures[0].address_v;
	}

	return nullptr;
}
