#pragma once

#ifndef NOMADMATERIAL_H
#define NOMADMATERIAL_H

#include "../FLMaterials.h"

/*
 * NomadMaterial.h
 *
 * The DACOM "NomadMaterial" and "NomadMaterialNoBendy" components (one class,
 * no difference in behaviour; the type name is always "NomadMaterial"): the
 * skin of the Nomads. Unlit, alpha blended, both sides, without depth writes:
 * the diffuse texture with the vertex colour, and the "Nomad" texture added
 * over it. Every vertex is copied with a colour that fades with the value
 * IFLAppearance::set_value gave the object's root (a float, 1 when it has
 * none) and texture coordinates for the Nomad texture: u from the angle
 * between the normal and the view direction, v scrolling over
 * NOMAD_SCROLL_PERIOD seconds. When the hardware cannot do the two stages the
 * Nomad texture is left out and the vertices get a fixed tint instead.
 *
 * Options: "Dc" and the two textures ("Dt_*" the diffuse one, "nt_*" the
 * Nomad one). An aggregate DACOM component; the registration hooks are
 * emitted by DECLARE_MATERIAL in NomadMaterial.cpp.
 */

#define CLSID_NomadMaterial "NomadMaterial"
#define CLSID_NomadMaterialNoBendy "NomadMaterialNoBendy"

// The seconds the Nomad texture takes to scroll by its height.
#define NOMAD_SCROLL_PERIOD		5.0f

struct NomadMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(NomadMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	// The colour of the copied vertices and the v of the Nomad texture.
	void get_fade(MaterialContext* context, U32* out_color, float* out_scroll);

	float	time = 0.0f;				// seconds of update
	float	diffuse_color[4] = {};		// the "Dc" option (nothing reads it)
	int		num_stages = 0;				// the texture stages apply set up
	bool	nomad_texture = true;		// the Nomad texture is drawn (verify turns it off when the hardware cannot)
};

#endif // NOMADMATERIAL_H
