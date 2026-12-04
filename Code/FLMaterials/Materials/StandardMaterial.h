#pragma once

#ifndef STANDARDMATERIAL_H
#define STANDARDMATERIAL_H

#include "../FLMaterials.h"

/*
 * StandardMaterial.h
 *
 * The options most of the flmaterials.dll materials share: the colours of the
 * Direct3D material, its opacity and one texture ("Dt_name" / "Dt_flags").
 * The materials of this table derive from StandardMaterial; the ones with an
 * RGBA ambient colour or more options (Cloak, Colorize) build their own table
 * with SetStandardOptions.
 */

enum StandardOption
{
	STANDARD_OPTION_AMBIENT_COLOR,
	STANDARD_OPTION_DIFFUSE_COLOR,
	STANDARD_OPTION_EMISSIVE_COLOR,
	STANDARD_OPTION_SPECULAR_COLOR,
	STANDARD_OPTION_SPECULAR_POWER,
	STANDARD_OPTION_OPACITY,
	STANDARD_OPTION_TEXTURE_NAME,
	STANDARD_OPTION_TEXTURE_WRAP_MODE,
	STANDARD_OPTION_TEXTURE_ADDRESS_U,
	STANDARD_OPTION_TEXTURE_ADDRESS_V,

	NUM_STANDARD_OPTIONS
};

// Fills the first NUM_STANDARD_OPTIONS options of a table. ambient_type is
// MOV_FLOAT3, or MOV_FLOAT4 for an ambient colour with an alpha.
void SetStandardOptions(MATERIAL_OPTION* options, U32 ambient_type);

struct StandardMaterial : public IMaterialImpl
{
	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;
};

#endif // STANDARDMATERIAL_H
