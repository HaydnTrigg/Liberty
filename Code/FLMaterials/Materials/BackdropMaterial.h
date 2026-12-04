#pragma once

#ifndef BACKDROPMATERIAL_H
#define BACKDROPMATERIAL_H

#include "../FLMaterials.h"

/*
 * BackdropMaterial.h
 *
 * The DACOM "BackdropMaterial" and "StarsphereMaterial" components (one
 * class): override materials (IFLAppearance::render_backdrop /
 * render_starsphere) that draw a face group with its own material
 * (MaterialContext::material) with the depth buffer off. The class only
 * differs in its type name.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL in BackdropMaterial.cpp.
 */

#define CLSID_BackdropMaterial "BackdropMaterial"
#define CLSID_StarsphereMaterial "StarsphereMaterial"

struct BackdropMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(BackdropMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	GENRESULT init(AGGDESC* desc) override;

protected:

	bool is_backdrop = false;	// made as "BackdropMaterial" (else "StarsphereMaterial")
};

#endif // BACKDROPMATERIAL_H
