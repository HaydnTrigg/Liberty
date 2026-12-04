#pragma once

#ifndef COLORIZEMATERIAL_H
#define COLORIZEMATERIAL_H

#include "StandardMaterial.h"

/*
 * ColorizeMaterial.h
 *
 * The DACOM "ColorizeMaterial" component: an override material
 * (IFLAppearance::get_material APPEARANCE_COLORIZE: the game's instances
 * drawn in one colour) that draws a face group with its own material
 * (MaterialContext::material) tinted: its Direct3D material is replaced by
 * this one, whose opacity is the alpha of the "Ac" option times the face
 * group material's own opacity. With COLORIZE_OWN_TEXTURE set in the
 * "Colorize Options" option it draws its own texture instead.
 *
 * The standard options with an RGBA ambient colour, plus "Colorize Options".
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL in ColorizeMaterial.cpp.
 */

#define CLSID_ColorizeMaterial "ColorizeMaterial"

// "Colorize Options" bits.
#define COLORIZE_OWN_TEXTURE	0x01	// draw the material's own texture, not the face group's material

struct ColorizeMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(ColorizeMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value) override;
	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	float	alpha = 0.0f;			// the alpha of the "Ac" option (the ambient colour keeps 1)
	U32		colorize_options = 0;	// COLORIZE_*
};

#endif // COLORIZEMATERIAL_H
