#pragma once

#ifndef ENVMAPMATERIAL_H
#define ENVMAPMATERIAL_H

#include "../FLMaterials.h"

/*
 * EnvMapMaterial.h
 *
 * The DACOM "EnvMapMaterial" component: the override material of the
 * environment maps (IFLAppearance::get_material APPEARANCE_ENVMAP). It draws a
 * face group with its own material (MaterialContext::material) and lays an
 * environment map over it on the first free texture stage (camera space
 * reflection vectors). The map is the texture named by the value
 * IFLAppearance::set_value gave the object's root, or "envmapglass" for a
 * face group of GlassMaterial, which is drawn in two passes as the glass
 * draws itself, the map on the front faces.
 *
 * No options. An aggregate DACOM component; the registration hooks are
 * emitted by DECLARE_MATERIAL in EnvMapMaterial.cpp.
 */

#define CLSID_EnvMapMaterial "EnvMapMaterial"

struct EnvMapMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(EnvMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	~EnvMapMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

protected:

	// Gives the map's texture back to the texture library.
	void release_texture(void);

	// Sets the map on the first disabled texture stage of the first two (on
	// none when both are in use).
	void set_envmap(void);

	ITL_TEXTURE_ID	texture_id = 0;		// the map's texture (0: none)
	U32				texture_crc = 0;	// the CRC of its name
	uintptr_t		rp_texture_id = 0;	// the render pipeline texture of its first frame (0: none)
	bool			is_glass = false;	// the face group's material is a GlassMaterial
};

#endif // ENVMAPMATERIAL_H
